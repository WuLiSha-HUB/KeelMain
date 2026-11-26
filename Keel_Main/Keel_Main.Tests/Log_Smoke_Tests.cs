using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 日志模块冒烟——队列与三游标、增量拉取、落盘格式与错误速查、目录保留。
    /// 全程用内存 IO 替身，不碰真实磁盘。
    /// </summary>
    public class Log_Smoke_Tests
    {
        /// <summary>
        /// 队列长度随写入自增，三个游标各自推进互不干涉。
        /// </summary>
        [Fact]
        public void Queue_Should_Grow_And_Cursors_Advance_Independently()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Log log = new K_Log(io, true);
            Assert.Equal(0, log.Queue_Length);
            Assert.Equal(0, log.Drain_Cursor);
            Assert.Equal(0, log.Pull_Cursor);

            log.Log_Write(Log_Levels.Log_Level_Info, "M", "a");
            log.Log_Write(Log_Levels.Log_Level_Warn, "M", "b");
            Assert.Equal(2, log.Queue_Length);
            Assert.Equal(0, log.Pull_Cursor);

            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Equal(2, count);
            Assert.Contains(":INFO|", pulled);
            Assert.Contains(":WARN|", pulled);
            Assert.Contains("|M|a", pulled);
            Assert.Equal(2, log.Pull_Cursor);

            log.Dispose();
        }

        /// <summary>
        /// 非 1/2/3 的级别一律按 INFO 落形。
        /// </summary>
        [Fact]
        public void Unknown_Level_Should_Fall_Back_To_Info()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Log log = new K_Log(io, true);
            log.Log_Write(99, "M", "x");
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Equal(1, count);
            Assert.Contains(":INFO|", pulled);
            log.Dispose();
        }

        /// <summary>
        /// 无新增时拉取返回固定串。
        /// </summary>
        [Fact]
        public void Pull_Should_Report_No_New_When_Nothing_Added()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Log log = new K_Log(io, true);
            int count;
            string none = log.Pull_Logs(out count);
            Assert.Equal(0, count);
            Assert.Equal(string.Empty, none);
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "a");
            log.Pull_Logs(out count);
            none = log.Pull_Logs(out count);
            Assert.Equal(0, count);
            Assert.Equal(string.Empty, none);
            log.Dispose();
        }

        /// <summary>
        /// 单次拉取上限 100 条，超出部分留待下次。
        /// </summary>
        [Fact]
        public void Pull_Should_Cap_At_One_Hundred_Per_Call()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Log log = new K_Log(io, true);
            for (int i = 0; i < 150; i = i + 1)
            {
                log.Log_Write(Log_Levels.Log_Level_Info, "M", "#" + i.ToString());
            }
            int count;
            string first = log.Pull_Logs(out count);
            Assert.Equal(100, count);
            Assert.Equal(100, Count_Lines(first));
            Assert.Equal(100, log.Pull_Cursor);

            string second = log.Pull_Logs(out count);
            Assert.Equal(50, count);
            Assert.Equal(50, Count_Lines(second));
            Assert.Equal(150, log.Pull_Cursor);

            log.Pull_Logs(out count);
            Assert.Equal(0, count);
            log.Dispose();
        }

        /// <summary>
        /// 落盘——全量日志含全部条目，错误速查只含 ERR。
        /// </summary>
        [Fact]
        public void Flush_Should_Write_All_Logs_And_Errors_Only()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Log log = new K_Log(io, true);
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "hello");
            log.Log_Write(Log_Levels.Log_Level_Err, "M", "boom");
            log.Dispose();

            string log_path = System.IO.Path.Combine(log.Log_Dir_Path, "logs.txt");
            string err_path = System.IO.Path.Combine(log.Log_Dir_Path, "err.txt");
            Assert.True(io.Exists(log_path));
            Assert.True(io.Exists(err_path));

            string all = io.Read_Text(log_path);
            Assert.Contains("|M|hello", all);
            Assert.Contains(":ERR|", all);

            string errs = io.Read_Text(err_path);
            Assert.Contains("|M|boom", errs);
            Assert.DoesNotContain("hello", errs);
        }

        /// <summary>
        /// 目录保留——预置 20 个旧目录，构造后磁盘上只留 10 个。
        /// </summary>
        [Fact]
        public void Cleanup_Should_Keep_At_Most_Ten_Directories()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = System.IO.Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, Keel_Dirs.Runtime_Log_Dir);
            for (int i = 1; i <= 20; i = i + 1)
            {
                io.Create_Directory(System.IO.Path.Combine(root, "20260101_0000" + i.ToString()));
            }
            K_Log log = new K_Log(io, true);
            Assert.Equal(10, io.List_Directories(root).Length);
            log.Dispose();
        }

        /// <summary>
        /// 数一段文本的行数——忽略末尾空行。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <returns>行数。</returns>
        private static int Count_Lines(string text)
        {
            if (text.Length == 0)
            {
                return 0;
            }
            int count = 0;
            for (int i = 0; i < text.Length; i = i + 1)
            {
                if (text[i] == '\n')
                {
                    count = count + 1;
                }
            }
            return count;
        }
    }
}
