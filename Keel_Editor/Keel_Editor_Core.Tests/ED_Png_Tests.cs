/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// PNG 编解码往返——写入器产物经读取器还原后像素逐字节一致；非法尺寸即拒（不静默）。
    /// </summary>
    public sealed class ED_Png_Tests
    {
        /// <summary>
        /// 往返——2 × 2 像素编码 → 解码，宽高与 RGBA 逐字节一致。
        /// </summary>
        [Fact]
        public void Encode_Reader_Round_Trip_Should_Match_Pixels()
        {
            byte[] rgba = new byte[2 * 2 * 4];
            rgba[0] = 10;
            rgba[1] = 20;
            rgba[2] = 30;
            rgba[3] = 255;
            rgba[4] = 40;
            rgba[5] = 50;
            rgba[6] = 60;
            rgba[7] = 128;
            rgba[8] = 70;
            rgba[9] = 80;
            rgba[10] = 90;
            rgba[11] = 0;
            rgba[12] = 200;
            rgba[13] = 210;
            rgba[14] = 220;
            rgba[15] = 255;
            string encode_error = string.Empty;
            byte[] png = ED_Png_Writer.Encode(2, 2, rgba, out encode_error);
            Assert.True(png.Length > 0, encode_error);
            int width = 0;
            int height = 0;
            byte[] decoded = new byte[0];
            string read_error = string.Empty;
            bool ok = ED_Png_Reader.Read(png, out width, out height, out decoded, out read_error);
            Assert.True(ok, read_error);
            Assert.Equal(2, width);
            Assert.Equal(2, height);
            Assert.Equal(rgba, decoded);
        }

        /// <summary>
        /// 非法尺寸——宽 0 即拒并提及原因；不产出半截字节。
        /// </summary>
        [Fact]
        public void Encode_Should_Reject_Invalid_Size()
        {
            byte[] rgba = new byte[4];
            string error = string.Empty;
            byte[] png = ED_Png_Writer.Encode(0, 1, rgba, out error);
            Assert.True(png.Length == 0);
            Assert.True(error.Length > 0);
        }
    }
}

*/
