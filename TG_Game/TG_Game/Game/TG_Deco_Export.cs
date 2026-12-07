using System.Globalization;
using System.Text;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 装饰物导出器——把内存装饰物集合序列化成 `Kind:Deco_Set` 文件（ASCII 头 + 二进制实例体），
    /// 并写一份伴生摘要文本。文件形态与外观层解析器一一对应。
    /// 实例体定长 18 字节：类型 u16 · X i32 · Y i32 · Z i32 · 朝向 u16 · 缩放 u16（小端）。
    /// </summary>
    public static class TG_Deco_Export
    {
        /// <summary>
        /// 单条实例的字节数——文件体长度必须被它整除。
        /// </summary>
        public const int Instance_Bytes = 18;

        /// <summary>
        /// 导出装饰物集合——写二进制本体与摘要。
        /// </summary>
        /// <param name="set">装饰物集合。</param>
        /// <param name="io">文件 IO（写入一律经它，IO 单点）。</param>
        /// <param name="path">装饰物文件路径。</param>
        /// <param name="summary_path">摘要文件路径。</param>
        public static void Write(TG_Deco_Set set, I_File_IO io, string path, string summary_path)
        {
            byte[] bytes = Serialize(set);
            io.Write_Durable(path, bytes);
            io.Write_Text(summary_path, Build_Summary(set, bytes));
        }

        /// <summary>
        /// 序列化为完整文件字节——头文本 + 实例数据体。
        /// </summary>
        /// <param name="set">装饰物集合。</param>
        /// <returns>文件全部字节。</returns>
        private static byte[] Serialize(TG_Deco_Set set)
        {
            byte[] header = Encoding.UTF8.GetBytes(Build_Header(set));
            long body = (long)set.Instances.Count * Instance_Bytes;
            byte[] data = new byte[header.LongLength + body];
            System.Array.Copy(header, 0, data, 0, header.Length);
            long offset = header.LongLength;
            for (int i = 0; i < set.Instances.Count; i = i + 1)
            {
                TG_Deco_Instance instance = set.Instances[i];
                offset = Write_U16(data, offset, instance.Type_Id);
                offset = Write_I32(data, offset, instance.X);
                offset = Write_I32(data, offset, instance.Y);
                offset = Write_I32(data, offset, instance.Z);
                offset = Write_U16(data, offset, instance.Yaw);
                offset = Write_U16(data, offset, instance.Scale);
            }
            return data;
        }

        /// <summary>
        /// 拼装文件头文本——以 `#Binary` 行收尾（其后即二进制体）。
        /// </summary>
        /// <param name="set">装饰物集合。</param>
        /// <returns>头文本（UTF-8 编码前）。</returns>
        private static string Build_Header(TG_Deco_Set set)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#");
            builder.Append(Format_Keys.Version_Head);
            builder.Append("\n");
            builder.Append(Format_Keys.Protocol_Key);
            builder.Append(":");
            builder.Append(KRT_Text.Protocol_Text);
            builder.Append("\n");
            builder.Append(Format_Keys.Kind_Key);
            builder.Append(":");
            builder.Append(Format_Keys.Kind_Deco_Set);
            builder.Append("\n");
            builder.Append("#");
            builder.Append(Format_Keys.Title_Deco);
            builder.Append("\n");
            builder.Append(Format_Keys.Name_Key);
            builder.Append(":");
            builder.Append(set.Name);
            builder.Append("\n");
            builder.Append("#");
            builder.Append(Format_Keys.Title_Deco_Types);
            builder.Append("\n");
            for (int i = 0; i < set.Types.Count; i = i + 1)
            {
                TG_Deco_Type type = set.Types[i];
                builder.Append(type.Type_Id.ToString(CultureInfo.InvariantCulture));
                builder.Append(":");
                builder.Append(type.Key);
                builder.Append("|");
                builder.Append(type.Asset_Key);
                builder.Append("|");
                builder.Append(type.Radius.ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(type.Height.ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(type.Color_Id.ToString(CultureInfo.InvariantCulture));
                builder.Append("\n");
            }
            builder.Append("#");
            builder.Append(Format_Keys.Title_Binary);
            builder.Append("\n");
            return builder.ToString();
        }

        /// <summary>
        /// 拼装伴生摘要——数量与统计，供人读与 diff；解析侧不消费。
        /// </summary>
        /// <param name="set">装饰物集合。</param>
        /// <param name="bytes">已序列化的文件字节（取长度口径）。</param>
        /// <returns>摘要文本。</returns>
        private static string Build_Summary(TG_Deco_Set set, byte[] bytes)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#");
            builder.Append(Format_Keys.Version_Head);
            builder.Append("\n");
            builder.Append(Format_Keys.Protocol_Key);
            builder.Append(":");
            builder.Append(KRT_Text.Protocol_Text);
            builder.Append("\n");
            builder.Append(Format_Keys.Kind_Key);
            builder.Append(":Deco_Summary\n");
            builder.Append("#Summary\n");
            builder.Append(Format_Keys.Name_Key);
            builder.Append(":");
            builder.Append(set.Name);
            builder.Append("\n");
            builder.Append("File_Bytes:");
            builder.Append(bytes.LongLength.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Type_Count:");
            builder.Append(set.Types.Count.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Instance_Count:");
            builder.Append(set.Instances.Count.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            for (int i = 0; i < set.Types.Count; i = i + 1)
            {
                TG_Deco_Type type = set.Types[i];
                int count = 0;
                for (int j = 0; j < set.Instances.Count; j = j + 1)
                {
                    if (set.Instances[j].Type_Id == type.Type_Id)
                    {
                        count = count + 1;
                    }
                }
                builder.Append(type.Key);
                builder.Append(":");
                builder.Append(count.ToString(CultureInfo.InvariantCulture));
                builder.Append("\n");
            }
            return builder.ToString();
        }

        /// <summary>
        /// 写一个 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="data">目标缓冲。</param>
        /// <param name="offset">写入位置。</param>
        /// <param name="value">值。</param>
        /// <returns>写后的新位置。</returns>
        private static long Write_U16(byte[] data, long offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
            return offset + 2;
        }

        /// <summary>
        /// 写一个 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="data">目标缓冲。</param>
        /// <param name="offset">写入位置。</param>
        /// <param name="value">值。</param>
        /// <returns>写后的新位置。</returns>
        private static long Write_I32(byte[] data, long offset, int value)
        {
            data[offset] = (byte)(value & 0xFF);
            data[offset + 1] = (byte)((value >> 8) & 0xFF);
            data[offset + 2] = (byte)((value >> 16) & 0xFF);
            data[offset + 3] = (byte)((value >> 24) & 0xFF);
            return offset + 4;
        }
    }
}
