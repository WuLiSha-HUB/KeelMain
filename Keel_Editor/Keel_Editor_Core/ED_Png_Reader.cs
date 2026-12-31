/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using System;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Keel_Editor_Core
{
    /// <summary>
    /// PNG 解码（Core 纯 C# · 零 Godot）——8 bit · 颜色类型 6（RGBA）/ 2（RGB）· 非隔行 · 过滤 0–4。
    /// 消费方 = 地形基色取样（<see cref="ED_Terrain_Color"/>）与测试；编码侧归 <see cref="ED_Png_Writer"/>。
    /// </summary>
    public static class ED_Png_Reader
    {
        /// <summary>
        /// PNG 文件签名——8 字节固定头。
        /// </summary>
        private static readonly byte[] Signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>
        /// 读 PNG 字节 → 宽 / 高 / RGBA8 像素缓冲。
        /// </summary>
        /// <param name="data">PNG 文件字节。</param>
        /// <param name="width">输出：宽（像素）。</param>
        /// <param name="height">输出：高（像素）。</param>
        /// <param name="rgba">输出：RGBA8 像素缓冲（行主序）。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>成功返回 true。</returns>
        public static bool Read(byte[] data, out int width, out int height, out byte[] rgba, out string error)
        {
            width = 0;
            height = 0;
            rgba = new byte[0];
            error = string.Empty;
            if (data == null || data.Length < 8)
            {
                error = "解码失败 ｜ 数据为空或过短";
                return false;
            }
            for (int i = 0; i < 8; i = i + 1)
            {
                if (data[i] != Signature[i])
                {
                    error = "解码失败 ｜ 签名不符";
                    return false;
                }
            }
            // [段1] 块解析：IHDR（宽高与格式）+ IDAT 拼接 + IEND
            int image_width = 0;
            int image_height = 0;
            int bit_depth = 0;
            int color_type = 0;
            int interlace = 0;
            bool header_seen = false;
            MemoryStream idat = new MemoryStream();
            int cursor = 8;
            while (cursor + 8 <= data.Length)
            {
                int length = Read_Int32(data, cursor);
                if (length < 0 || cursor + 12 + length > data.Length)
                {
                    error = "解码失败 ｜ 块长度越界";
                    return false;
                }
                string type = Encoding.ASCII.GetString(data, cursor + 4, 4);
                int payload = cursor + 8;
                if (string.Equals(type, "IHDR", StringComparison.Ordinal) == true)
                {
                    if (length < 13)
                    {
                        error = "解码失败 ｜ IHDR 过短";
                        return false;
                    }
                    image_width = Read_Int32(data, payload);
                    image_height = Read_Int32(data, payload + 4);
                    bit_depth = data[payload + 8];
                    color_type = data[payload + 9];
                    int compression = data[payload + 10];
                    int filter_method = data[payload + 11];
                    interlace = data[payload + 12];
                    header_seen = true;
                    if (image_width <= 0 || image_height <= 0)
                    {
                        error = "解码失败 ｜ IHDR 尺寸非法 ｜ " + image_width + "×" + image_height;
                        return false;
                    }
                    if (bit_depth != 8)
                    {
                        error = "解码失败 ｜ 仅支持位深 8 ｜ 实得 " + bit_depth;
                        return false;
                    }
                    if (color_type != 6 && color_type != 2)
                    {
                        error = "解码失败 ｜ 仅支持颜色类型 6 / 2 ｜ 实得 " + color_type;
                        return false;
                    }
                    if (compression != 0 || filter_method != 0)
                    {
                        error = "解码失败 ｜ 仅支持压缩 0 与过滤方法 0";
                        return false;
                    }
                    if (interlace != 0)
                    {
                        error = "解码失败 ｜ 不支持隔行";
                        return false;
                    }
                }
                else if (string.Equals(type, "IDAT", StringComparison.Ordinal) == true)
                {
                    idat.Write(data, payload, length);
                }
                else if (string.Equals(type, "IEND", StringComparison.Ordinal) == true)
                {
                    break;
                }
                cursor = cursor + 12 + length;
            }
            if (header_seen == false)
            {
                error = "解码失败 ｜ 缺 IHDR";
                return false;
            }
            // [段2] zlib 解压 → 扫描线（每行前置 1 字节过滤类型）
            int channels = 4;
            if (color_type == 2)
            {
                channels = 3;
            }
            int stride = image_width * channels;
            byte[] raw = new byte[(stride + 1) * image_height];
            byte[] compressed = idat.ToArray();
            using (MemoryStream source = new MemoryStream(compressed))
            {
                using (ZLibStream zlib = new ZLibStream(source, CompressionMode.Decompress))
                {
                    int filled = 0;
                    while (filled < raw.Length)
                    {
                        int got = zlib.Read(raw, filled, raw.Length - filled);
                        if (got <= 0)
                        {
                            break;
                        }
                        filled = filled + got;
                    }
                    if (filled != raw.Length)
                    {
                        error = "解码失败 ｜ 像素数据不足 ｜ 期望 " + raw.Length + " ｜ 实得 " + filled;
                        return false;
                    }
                }
            }
            // [段3] 反过滤（0–4）
            string filter_error = string.Empty;
            if (Unfilter(raw, image_height, stride, channels, out filter_error) == false)
            {
                error = filter_error;
                return false;
            }
            // [段4] 转 RGBA8（RGB 补不透明 alpha）
            rgba = new byte[image_width * image_height * 4];
            for (int y = 0; y < image_height; y = y + 1)
            {
                int src = y * (stride + 1) + 1;
                int dst = y * image_width * 4;
                for (int x = 0; x < image_width; x = x + 1)
                {
                    int src_offset = src + x * channels;
                    int dst_offset = dst + x * 4;
                    rgba[dst_offset] = raw[src_offset];
                    rgba[dst_offset + 1] = raw[src_offset + 1];
                    rgba[dst_offset + 2] = raw[src_offset + 2];
                    if (channels == 4)
                    {
                        rgba[dst_offset + 3] = raw[src_offset + 3];
                    }
                    else
                    {
                        rgba[dst_offset + 3] = 255;
                    }
                }
            }
            width = image_width;
            height = image_height;
            return true;
        }

        /// <summary>
        /// 反过滤——逐行按过滤类型还原扫描线（就地改写 raw）。
        /// </summary>
        /// <param name="raw">扫描线缓冲（每行 = 1 字节过滤类型 + 行数据）。</param>
        /// <param name="height">图像高。</param>
        /// <param name="stride">一行数据的字节数。</param>
        /// <param name="channels">每像素通道数。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>成功返回 true。</returns>
        private static bool Unfilter(byte[] raw, int height, int stride, int channels, out string error)
        {
            error = string.Empty;
            for (int y = 0; y < height; y = y + 1)
            {
                int row = y * (stride + 1);
                int filter = raw[row];
                int cur = row + 1;
                int prev = cur - (stride + 1);
                if (filter < 0 || filter > 4)
                {
                    error = "解码失败 ｜ 未知过滤类型 ｜ " + filter;
                    return false;
                }
                for (int i = 0; i < stride; i = i + 1)
                {
                    int left = 0;
                    int up = 0;
                    int upper_left = 0;
                    if (i >= channels)
                    {
                        left = raw[cur + i - channels];
                    }
                    if (y > 0)
                    {
                        up = raw[prev + i];
                        if (i >= channels)
                        {
                            upper_left = raw[prev + i - channels];
                        }
                    }
                    int value = raw[cur + i];
                    if (filter == 1)
                    {
                        value = value + left;
                    }
                    else if (filter == 2)
                    {
                        value = value + up;
                    }
                    else if (filter == 3)
                    {
                        value = value + ((left + up) / 2);
                    }
                    else if (filter == 4)
                    {
                        value = value + Paeth(left, up, upper_left);
                    }
                    raw[cur + i] = (byte)(value & 0xFF);
                }
            }
            return true;
        }

        /// <summary>
        /// Paeth 预测值——左 / 上 / 左上三者中与估计值最近的一个。
        /// </summary>
        /// <param name="left">左像素值。</param>
        /// <param name="up">上像素值。</param>
        /// <param name="upper_left">左上像素值。</param>
        /// <returns>预测值。</returns>
        private static int Paeth(int left, int up, int upper_left)
        {
            int estimate = left + up - upper_left;
            int pa = Math.Abs(estimate - left);
            int pb = Math.Abs(estimate - up);
            int pc = Math.Abs(estimate - upper_left);
            if (pa <= pb && pa <= pc)
            {
                return left;
            }
            if (pb <= pc)
            {
                return up;
            }
            return upper_left;
        }

        /// <summary>
        /// 大端读 4 字节整数。
        /// </summary>
        /// <param name="data">数据缓冲。</param>
        /// <param name="offset">起点。</param>
        /// <returns>整数值。</returns>
        private static int Read_Int32(byte[] data, int offset)
        {
            return (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
        }
    }
}

*/
