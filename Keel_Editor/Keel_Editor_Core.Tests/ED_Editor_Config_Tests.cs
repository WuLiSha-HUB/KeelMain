using System;
using System.IO;
using Keel_Main;
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 编辑器配置冒烟——窗口位置尺寸往返一致、损坏出声重建、越界钳制。
    /// 走真实 `KRT_File_IO`，不替身。
    /// </summary>
    public sealed class ED_Editor_Config_Tests
    {
        /// <summary>
        /// 建一个临时目录——测试基础设施，结束后由用例删除。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private static string New_Dir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keel_editor_config_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>
        /// 往返一致——写入两条窗口记录后重新读入，逐字段相等、条数一致、Kind 头齐全。
        /// </summary>
        [Fact]
        public void Save_Should_Roundtrip_Window_Rects()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "config.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Editor_Config config = new ED_Editor_Config();
                ED_Window_Rect first = new ED_Window_Rect();
                first.X = 120;
                first.Y = 160;
                first.Width = 320;
                first.Height = 420;
                ED_Window_Rect second = new ED_Window_Rect();
                second.X = 700;
                second.Y = 80;
                second.Width = 300;
                second.Height = 500;
                config.Set_Window_Rect("breakable", first);
                config.Set_Window_Rect("deco", second);
                config.Save(io, path);
                Assert.Equal(string.Empty, config.Last_Error);
                string text = io.Read_Text(path);
                Assert.Contains("Kind:Editor_Config", text);

                ED_Editor_Config loaded = new ED_Editor_Config();
                loaded.Load(io, path);
                Assert.Equal(string.Empty, loaded.Last_Error);
                Assert.Equal(2, loaded.Window_Rect_Count);
                ED_Window_Rect got_first;
                Assert.True(loaded.Try_Get_Window_Rect("breakable", out got_first));
                Assert.Equal(first.X, got_first.X);
                Assert.Equal(first.Y, got_first.Y);
                Assert.Equal(first.Width, got_first.Width);
                Assert.Equal(first.Height, got_first.Height);
                ED_Window_Rect got_second;
                Assert.True(loaded.Try_Get_Window_Rect("deco", out got_second));
                Assert.Equal(second.X, got_second.X);
                Assert.Equal(second.Y, got_second.Y);
                Assert.Equal(second.Width, got_second.Width);
                Assert.Equal(second.Height, got_second.Height);
                ED_Window_Rect missing;
                Assert.False(loaded.Try_Get_Window_Rect("setting", out missing));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 文件不存在——空配置且不算损坏（不出声）。
        /// </summary>
        [Fact]
        public void Load_Should_Return_Empty_Config_When_File_Missing()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "config.txt");
                KRT_File_IO io = new KRT_File_IO();
                ED_Editor_Config config = new ED_Editor_Config();
                config.Load(io, path);
                Assert.Equal(string.Empty, config.Last_Error);
                Assert.Equal(0, config.Window_Rect_Count);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 内容损坏——出声（Last_Error 非空）并整份判损，不静默回落到零坐标。
        /// </summary>
        [Fact]
        public void Load_Should_Report_Corrupt_Content()
        {
            string dir = New_Dir();
            try
            {
                string path = Path.Combine(dir, "config.txt");
                KRT_File_IO io = new KRT_File_IO();
                io.Write_Text(path, "#Keel\nProtocol:0.36\nKind:Editor_Config\n#Window\nKey:breakable\nX:abc\nY:120\nWidth:320\nHeight:420\n");
                ED_Editor_Config config = new ED_Editor_Config();
                config.Load(io, path);
                Assert.True(config.Last_Error.Length > 0);
                Assert.Equal(0, config.Window_Rect_Count);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        /// <summary>
        /// 越界钳制——屏内不变（返回 false）；越界钳回屏内（返回 true 且四参落在屏内）；屏尺寸未知跳过。
        /// </summary>
        [Fact]
        public void Clamp_Rect_Should_Keep_Window_Inside_Screen()
        {
            ED_Window_Rect inside = new ED_Window_Rect();
            inside.X = 100;
            inside.Y = 100;
            inside.Width = 320;
            inside.Height = 420;
            Assert.False(ED_Editor_Config.Clamp_Rect(ref inside, 1280, 720));
            Assert.Equal(100, inside.X);

            ED_Window_Rect outside = new ED_Window_Rect();
            outside.X = 1500;
            outside.Y = 900;
            outside.Width = 320;
            outside.Height = 420;
            Assert.True(ED_Editor_Config.Clamp_Rect(ref outside, 1280, 720));
            Assert.Equal(960, outside.X);
            Assert.Equal(300, outside.Y);

            ED_Window_Rect negative = new ED_Window_Rect();
            negative.X = -50;
            negative.Y = -30;
            negative.Width = 320;
            negative.Height = 420;
            Assert.True(ED_Editor_Config.Clamp_Rect(ref negative, 1280, 720));
            Assert.Equal(0, negative.X);
            Assert.Equal(0, negative.Y);

            ED_Window_Rect unknown = new ED_Window_Rect();
            unknown.X = 1500;
            unknown.Y = 900;
            unknown.Width = 320;
            unknown.Height = 420;
            Assert.False(ED_Editor_Config.Clamp_Rect(ref unknown, 0, 0));
            Assert.Equal(1500, unknown.X);
        }
    }
}
