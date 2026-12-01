using System.Collections.Generic;
using System.IO;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 运行目录管理冒烟——索引 ID 分配、目录名形态、阈值清理、索引缺失重建、接入关不出目录。
    /// 全程用内存 IO 替身，不碰真实磁盘。
    /// </summary>
    public class Run_Dir_Smoke_Tests
    {
        /// <summary>
        /// 连续三次运行——ID 递增、目录名带零填充前缀、索引登记齐全。
        /// </summary>
        [Fact]
        public void Index_Should_Assign_Incrementing_Ids()
        {
            File_IO_Fake io = new File_IO_Fake();
            KRT_Run_Dir first = new KRT_Run_Dir(io, true);
            KRT_Run_Dir second = new KRT_Run_Dir(io, true);
            KRT_Run_Dir third = new KRT_Run_Dir(io, true);

            Assert.StartsWith("0001_", Path.GetFileName(first.Run_Dir_Path));
            Assert.StartsWith("0002_", Path.GetFileName(second.Run_Dir_Path));
            Assert.StartsWith("0003_", Path.GetFileName(third.Run_Dir_Path));

            string index = io.Read_Text(Root_Index_Path(io));
            Assert.Contains("Next_Id:4", index);
            Assert.Contains("Dir:1|", index);
            Assert.Contains("Dir:3|", index);
            Assert.Equal(string.Empty, first.Error);
        }

        /// <summary>
        /// 条目数超上限——删最旧 10 个，剩 101（110 旧 + 1 新 − 10）。
        /// </summary>
        [Fact]
        public void Cleanup_Should_Remove_Ten_When_Over_Limit()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = Root_Path(io);
            io.Create_Directory(root);
            Seed_Index(io, 110, true);
            KRT_Run_Dir run = new KRT_Run_Dir(io, true);

            Assert.Equal(10, run.Clean_Deleted_Count);
            Assert.Equal(0, run.Clean_Skipped_Count);
            Assert.Equal(101, io.List_Directories(root).Length);
            Assert.False(io.Directory_Exists(Path.Combine(root, "0001_20261127_120000")));
            Assert.True(io.Directory_Exists(run.Run_Dir_Path));
        }

        /// <summary>
        /// 目录已被删——清理跳过并计数，不抛异常（原 K18 两条 ERR 的来源）。
        /// </summary>
        [Fact]
        public void Cleanup_Should_Skip_Missing_Directory_Without_Error()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = Root_Path(io);
            io.Create_Directory(root);
            Seed_Index(io, 110, false);
            KRT_Run_Dir run = new KRT_Run_Dir(io, true);

            Assert.Equal(0, run.Clean_Deleted_Count);
            Assert.Equal(10, run.Clean_Skipped_Count);
            Assert.Equal(string.Empty, run.Error);
        }

        /// <summary>
        /// 索引缺失——从磁盘目录名重建 ID 水位（max + 1）。
        /// </summary>
        [Fact]
        public void Missing_Index_Should_Rebuild_From_Disk()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = Root_Path(io);
            io.Create_Directory(root);
            io.Create_Directory(Path.Combine(root, "0005_20261127_120000"));
            io.Create_Directory(Path.Combine(root, "0007_20261127_120000"));
            KRT_Run_Dir run = new KRT_Run_Dir(io, true);

            Assert.StartsWith("0008_", Path.GetFileName(run.Run_Dir_Path));
            string index = io.Read_Text(Root_Index_Path(io));
            Assert.Contains("Next_Id:9", index);
            Assert.Contains("Dir:5|0005_20261127_120000", index);
            Assert.Contains("Dir:8|", index);
        }
        /// <summary>
        /// 旧格式目录（纯时间戳，无 ID 前缀）不入索引——否则首段数字会被误认作 ID 抬高水位。
        /// </summary>
        [Fact]
        public void Legacy_Timestamp_Directory_Should_Not_Be_Indexed()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = Root_Path(io);
            io.Create_Directory(root);
            io.Create_Directory(Path.Combine(root, "20261127_142117"));
            io.Create_Directory(Path.Combine(root, "20261127_142117_2"));
            KRT_Run_Dir run = new KRT_Run_Dir(io, true);

            Assert.StartsWith("0001_", Path.GetFileName(run.Run_Dir_Path));
            string index = io.Read_Text(Root_Index_Path(io));
            Assert.Contains("Next_Id:2", index);
            Assert.DoesNotContain("20261127_142117", index);
        }
        /// <summary>
        /// 脏索引——目录名不合「ID_时间戳」全形态的条目在读取侧一并丢弃，不再进入新索引。
        /// </summary>
        [Fact]
        public void Dirty_Index_Entry_Should_Be_Dropped_On_Read()
        {
            File_IO_Fake io = new File_IO_Fake();
            string root = Root_Path(io);
            io.Create_Directory(root);
            List<string> lines = new List<string>();
            lines.Add("#Keel");
            lines.Add("Protocol:0.13");
            lines.Add("Kind:Run_Index");
            lines.Add("#Index");
            lines.Add("Next_Id:9");
            lines.Add("Dir:20261127|20261127_142117");
            lines.Add("Dir:3|0003_20261127_120000");
            io.Write_Text(Root_Index_Path(io), string.Join("\n", lines) + "\n");
            io.Create_Directory(Path.Combine(root, "0003_20261127_120000"));

            KRT_Run_Dir run = new KRT_Run_Dir(io, true);

            Assert.StartsWith("0009_", Path.GetFileName(run.Run_Dir_Path));
            string index = io.Read_Text(Root_Index_Path(io));
            Assert.DoesNotContain("20261127_142117", index);
            Assert.Contains("Dir:3|0003_20261127_120000", index);
            Assert.Contains("Dir:9|", index);
        }

        /// <summary>
        /// 接入关——不出目录、不写索引、路径为空串。
        /// </summary>
        [Fact]
        public void Disabled_Should_Not_Create_Directory()
        {
            File_IO_Fake io = new File_IO_Fake();
            KRT_Run_Dir run = new KRT_Run_Dir(io, false);

            Assert.Equal(string.Empty, run.Run_Dir_Path);
            Assert.False(io.Directory_Exists(Root_Path(io)));
        }

        /// <summary>
        /// 运行目录根路径。
        /// </summary>
        /// <param name="io">文件 IO 替身。</param>
        /// <returns>根路径。</returns>
        private static string Root_Path(File_IO_Fake io)
        {
            return Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, Keel_Dirs.Runtime_Log_Dir);
        }

        /// <summary>
        /// 索引文件路径。
        /// </summary>
        /// <param name="io">文件 IO 替身。</param>
        /// <returns>索引路径。</returns>
        private static string Root_Index_Path(File_IO_Fake io)
        {
            return Path.Combine(Root_Path(io), "index.txt");
        }

        /// <summary>
        /// 预置索引与目录——生成 count 条旧条目。
        /// </summary>
        /// <param name="io">文件 IO 替身。</param>
        /// <param name="count">条目数。</param>
        /// <param name="make_dirs">是否同时建出目录。</param>
        private static void Seed_Index(File_IO_Fake io, int count, bool make_dirs)
        {
            string root = Root_Path(io);
            List<string> lines = new List<string>();
            lines.Add("#Keel");
            lines.Add("Protocol:0.13");
            lines.Add("Kind:Run_Index");
            lines.Add("#Index");
            lines.Add("Next_Id:" + (count + 1).ToString());
            for (int i = 1; i <= count; i = i + 1)
            {
                string name = i.ToString("D4") + "_20261127_120000";
                lines.Add("Dir:" + i.ToString() + "|" + name);
                if (make_dirs == true)
                {
                    io.Create_Directory(Path.Combine(root, name));
                }
            }
            io.Write_Text(Root_Index_Path(io), string.Join("\n", lines) + "\n");
        }
    }
}
