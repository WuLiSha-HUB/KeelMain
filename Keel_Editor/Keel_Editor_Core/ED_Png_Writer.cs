/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// PNG 编码与写盘（Core 纯 C# · 零 Godot）——8 bit RGBA · 无隔行 · 过滤 0 · zlib 走 BCL `ZLibStream`。
    /// 消费方 = CLI `map-render`（K99）与测试；解码侧归 <see cref="ED_Png_Reader"/>。
    /// </summary>
    public static class ED_Png_Writer
    {
        /// <summary>
        /// PNG 文件签名——8 字节固定头。
        /// </summary>
        private static readonly byte[] Signature = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        /// <summary>
        /// CRC32 查表——IEEE 多项式 0xEDB88320（PNG 块校验用）。
        /// </summary>
        private static readonly uint[] Crc_Table = Build_Crc_Table();

        /// <summary>
        /// 编码 PNG——RGBA8 像素缓冲 → PNG 字节（IHDR + IDAT + IEND）。
        /// </summary>
        /// <param name="width">图像宽（像素）。</param>
        /// <param name="height">图像高（像素）。</param>
        /// <param name="rgba">像素缓冲（行主序 · 每像素 4 字节 RGBA）。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>PNG 文件字节；失败返回空数组。</returns>
        public static byte[] Encode(int width, int height, byte[] rgba, out string error)
        {
            error = string.Empty;
            if (width <= 0 || height <= 0)
            {
                error = "编码失败 ｜ 尺寸非法 ｜ " + width + "×" + height;
                return new byte[0];
            }
            if (rgba == null)
            {
                error = "编码失败 ｜ 像素缓冲为空";
                return new byte[0];
            }
            long expected = (long)width * height * 4;
            if (rgba.LongLength != expected)
            {
                error = "编码失败 ｜ 像素缓冲长度不符 ｜ 期望 " + expected.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " ｜ 实得 " + rgba.LongLength.ToString(System.Globalization.CultureInfo.InvariantCulture);
                return new byte[0];
            }
            // [段1] 行数据：每行前置 1 字节过滤类型（0 = None）
            int row_bytes = width * 4;
            byte[] raw = new byte[(row_bytes + 1) * height];
            for (int y = 0; y < height; y = y + 1)
            {
                int dst = y * (row_bytes + 1);
                raw[dst] = 0;
                Array.Copy(rgba, y * row_bytes, raw, dst + 1, row_bytes);
            }
            // [段2] zlib 压缩（BCL ZLibStream · 不手写 deflate）
            byte[] compressed = new byte[0];
            using (MemoryStream compressed_stream = new MemoryStream())
            {
                using (ZLibStream zlib = new ZLibStream(compressed_stream, CompressionLevel.Optimal, true))
                {
                    zlib.Write(raw, 0, raw.Length);
                }
                compressed = compressed_stream.ToArray();
            }
            // [段3] 组装块：签名 + IHDR + IDAT + IEND
            List<byte> data = new List<byte>();
            data.AddRange(Signature);
            byte[] ihdr = new byte[13];
            Write_Big_Endian(ihdr, 0, width);
            Write_Big_Endian(ihdr, 4, height);
            ihdr[8] = 8;
            ihdr[9] = 6;
            ihdr[10] = 0;
            ihdr[11] = 0;
            ihdr[12] = 0;
            Append_Chunk(data, "IHDR", ihdr);
            Append_Chunk(data, "IDAT", compressed);
            Append_Chunk(data, "IEND", new byte[0]);
            return data.ToArray();
        }

        /// <summary>
        /// 编码并原子写盘——临时文件写入后替换正式文件（目标已存在即覆盖）。
        /// </summary>
        /// <param name="path">目标路径。</param>
        /// <param name="width">图像宽（像素）。</param>
        /// <param name="height">图像高（像素）。</param>
        /// <param name="rgba">像素缓冲。</param>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>成功返回 true。</returns>
        public static bool Write(string path, int width, int height, byte[] rgba, I_File_IO io, out string error)
        {
            error = string.Empty;
            if (string.IsNullOrEmpty(path) == true)
            {
                error = "写盘失败 ｜ 目标路径为空";
                return false;
            }
            if (io == null)
            {
                error = "写盘失败 ｜ 文件 IO 为空";
                return false;
            }
            byte[] bytes = Encode(width, height, rgba, out error);
            if (bytes.Length == 0)
            {
                return false;
            }
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                io.Write_Durable(temporary, bytes);
                io.Move_Replace(temporary, path);
            }
            catch (Exception ex)
            {
                error = "写盘失败 ｜ 写盘异常 ｜ " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                if (io.Exists(temporary) == true)
                {
                    io.Delete(temporary);
                }
            }
            return true;
        }

        /// <summary>
        /// 追加一个 PNG 块——4 字节长度 + 4 字节类型 + 数据 + 4 字节 CRC（类型 + 数据）。
        /// </summary>
        /// <param name="data">输出缓冲。</param>
        /// <param name="type">块类型（4 个大写 ASCII）。</param>
        /// <param name="payload">块数据。</param>
        private static void Append_Chunk(List<byte> data, string type, byte[] payload)
        {
            byte[] type_bytes = Encoding.ASCII.GetBytes(type);
            byte[] length_bytes = new byte[4];
            Write_Big_Endian(length_bytes, 0, payload.Length);
            data.AddRange(length_bytes);
            data.AddRange(type_bytes);
            data.AddRange(payload);
            byte[] body = new byte[type_bytes.Length + payload.Length];
            Array.Copy(type_bytes, 0, body, 0, type_bytes.Length);
            Array.Copy(payload, 0, body, type_bytes.Length, payload.Length);
            uint crc = Crc32(body, 0, body.Length);
            byte[] crc_bytes = new byte[4];
            Write_Big_Endian(crc_bytes, 0, crc);
            data.AddRange(crc_bytes);
        }

        /// <summary>
        /// 大端写 4 字节整数。
        /// </summary>
        /// <param name="buffer">目标缓冲。</param>
        /// <param name="offset">写入起点。</param>
        /// <param name="value">整数值。</param>
        private static void Write_Big_Endian(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)((value >> 24) & 0xFF);
            buffer[offset + 1] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 3] = (byte)(value & 0xFF);
        }

        /// <summary>
        /// 大端写 4 字节无符号整数。
        /// </summary>
        /// <param name="buffer">目标缓冲。</param>
        /// <param name="offset">写入起点。</param>
        /// <param name="value">无符号整数值。</param>
        private static void Write_Big_Endian(byte[] buffer, int offset, uint value)
        {
            buffer[offset] = (byte)((value >> 24) & 0xFF);
            buffer[offset + 1] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 3] = (byte)(value & 0xFF);
        }

        /// <summary>
        /// 建 CRC32 查表——IEEE 多项式 0xEDB88320。
        /// </summary>
        /// <returns>256 项查表。</returns>
        private static uint[] Build_Crc_Table()
        {
            uint[] table = new uint[256];
            for (uint i = 0; i < 256; i = i + 1)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit = bit + 1)
                {
                    if ((value & 1u) != 0u)
                    {
                        value = 0xEDB88320u ^ (value >> 1);
                    }
                    else
                    {
                        value = value >> 1;
                    }
                }
                table[i] = value;
            }
            return table;
        }

        /// <summary>
        /// 计算 CRC32（初始 0xFFFFFFFF · 末尾取反）。
        /// </summary>
        /// <param name="data">数据缓冲。</param>
        /// <param name="offset">起点。</param>
        /// <param name="count">字节数。</param>
        /// <returns>CRC32 值。</returns>
        private static uint Crc32(byte[] data, int offset, int count)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < count; i = i + 1)
            {
                crc = Crc_Table[(crc ^ data[offset + i]) & 0xFF] ^ (crc >> 8);
            }
            return crc ^ 0xFFFFFFFFu;
        }
    }
}

*/
