using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 日志模块冒烟——队列与三游标、增量拉取、落盘格式与错误速查。
    /// 全程用内存 IO 替身，不碰真实磁盘；目录由运行目录管理分配，本类用例直接指定路径。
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
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);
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
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);
            log.Log_Write(99, "M", "x");
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Equal(1, count);
            Assert.Contains(":INFO|", pulled);
            log.Dispose();
        }

        /// <summary>
        /// 无新增时拉取返回空串。
        /// </summary>
        [Fact]
        public void Pull_Should_Report_No_New_When_Nothing_Added()
        {
            File_IO_Fake io = new File_IO_Fake();
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);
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
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);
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
            string dir = Make_Dir(io);
            KRT_Log log = new KRT_Log(io, true, dir, null);
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "hello");
            log.Log_Write(Log_Levels.Log_Level_Err, "M", "boom");
            log.Dispose();

            string log_path = System.IO.Path.Combine(dir, "logs.txt");
            string err_path = System.IO.Path.Combine(dir, "err.txt");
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
        /// 替换计数汇总按上升沿出声——持续告警期间静默，复位后再次出现才重新出声。
        /// </summary>
        [Fact]
        public void Flush_Should_Report_Replacement_On_Rising_Edge_Only()
        {
            File_IO_Fake io = new File_IO_Fake();
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);

            log.Log_Write(Log_Levels.Log_Level_Info, "M", "a|b");
            log.Flush_Once();
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "c|d");
            log.Flush_Once();
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "plain");
            log.Flush_Once();
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "e|f");
            log.Flush_Once();

            Assert.Equal(2, Count_Occurrences(Pull_All(log), "落盘异常汇总"));
            log.Dispose();
        }

        /// <summary>
        /// 无替换、无失败时落盘全程不出汇总声——无新增即不出声。
        /// </summary>
        [Fact]
        public void Flush_Should_Stay_Silent_When_Nothing_Replaced()
        {
            File_IO_Fake io = new File_IO_Fake();
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), null);

            log.Log_Write(Log_Levels.Log_Level_Info, "M", "a");
            log.Flush_Once();
            log.Log_Write(Log_Levels.Log_Level_Warn, "M", "b");
            log.Flush_Once();

            Assert.Equal(0, Count_Occurrences(Pull_All(log), "落盘异常汇总"));
            log.Dispose();
        }

        /// <summary>
        /// 帧号槽位——帧内写入带帧号，帧外写入该段留空。
        /// </summary>
        [Fact]
        public void Entry_Line_Should_Carry_Frame_Index()
        {
            File_IO_Fake io = new File_IO_Fake();
            Frame_Provider provider = new Frame_Provider();
            KRT_Log log = new KRT_Log(io, true, Make_Dir(io), provider.Get);

            provider.Value = 7;
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "in_frame");
            provider.Value = null;
            log.Log_Write(Log_Levels.Log_Level_Info, "M", "out_of_frame");

            int count;
            string text = log.Pull_Logs(out count);
            Assert.Contains(":INFO|7|", text);
            Assert.Contains(":INFO||", text);
            log.Dispose();
        }

        /// <summary>
        /// 帧号提供器替身——可变的当前帧号。
        /// </summary>
        private sealed class Frame_Provider
        {
            /// <summary>
            /// 当前帧号；null 表示帧外。
            /// </summary>
            public int? Value;

            /// <summary>
            /// 取当前帧号。
            /// </summary>
            /// <returns>帧号；帧外为 null。</returns>
            public int? Get()
            {
                return Value;
            }
        }

        /// <summary>
        /// 取全部条目行文本——循环拉取至无新增。
        /// </summary>
        /// <param name="log">日志模块。</param>
        /// <returns>条目行文本。</returns>
        private static string Pull_All(KRT_Log log)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            int count;
            string part = log.Pull_Logs(out count);
            while (count > 0)
            {
                builder.Append(part);
                part = log.Pull_Logs(out count);
            }
            return builder.ToString();
        }

        /// <summary>
        /// 数一段文本里子串出现的次数。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="needle">子串。</param>
        /// <returns>出现次数。</returns>
        private static int Count_Occurrences(string text, string needle)
        {
            int count = 0;
            int start = 0;
            int hit = text.IndexOf(needle, start, System.StringComparison.Ordinal);
            while (hit >= 0)
            {
                count = count + 1;
                start = hit + needle.Length;
                hit = text.IndexOf(needle, start, System.StringComparison.Ordinal);
            }
            return count;
        }

        /// <summary>
        /// 构造用例目录——替身内存路径，形态与运行目录一致。
        /// </summary>
        /// <param name="io">文件 IO 替身。</param>
        /// <returns>目录路径。</returns>
        private static string Make_Dir(File_IO_Fake io)
        {
            return System.IO.Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, Keel_Dirs.Runtime_Log_Dir, "0001_test");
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
