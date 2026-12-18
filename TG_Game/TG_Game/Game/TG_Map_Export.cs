using System.Globalization;
using System.Text;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 地图导出器——把内存地图序列化成 `Kind:Map` 文件，并写一份伴生摘要文本。
    /// 文件形态与 <c>KRT_Map</c> 的解析一一对应：ASCII 头（版本头 / 头段 / 地形段）+ `#Binary` 行 + 格点数据体。
    /// 二进制的是数据体：通行等级图（子格 2 bit）· 地形半字节 · 顶点高度 int16（存储单位 250 千分位定点 = 四分之一格）。
    /// 摘要只作人读与 diff，解析侧不读它——两份文件不构成双真相，摘要缺了不影响装载。
    /// </summary>
    public static class TG_Map_Export
    {
        /// <summary>
        /// 导出地图——写二进制本体与摘要。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <param name="io">文件 IO（写入一律经它，IO 单点）。</param>
        /// <param name="path">地图文件路径。</param>
        /// <param name="summary_path">摘要文件路径。</param>
        public static void Write(I_Map map, I_File_IO io, string path, string summary_path)
        {
            byte[] bytes = Serialize(map);
            io.Write_Durable(path, bytes);
            io.Write_Text(summary_path, Build_Summary(map, bytes));
        }

        /// <summary>
        /// 序列化为完整文件字节——头文本 + 数据体。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <returns>文件全部字节。</returns>
        private static byte[] Serialize(I_Map map)
        {
            byte[] header = Encoding.UTF8.GetBytes(Build_Header(map));
            int pass_stride = map.Size_X;
            int terrain_stride = (map.Size_X + 1) / 2;
            long pass_length = (long)pass_stride * map.Size_Y * I_Map.Sub_Per_Cell;
            long terrain_length = (long)terrain_stride * map.Size_Y;
            long vertex_count = (long)(map.Size_X + 1) * (map.Size_Y + 1);
            long total = header.LongLength + pass_length + terrain_length + vertex_count * 2;
            byte[] data = new byte[total];
            System.Array.Copy(header, 0, data, 0, header.Length);
            long body = header.LongLength;
            int pass_size_x = map.Size_X * I_Map.Sub_Per_Cell;
            int pass_size_y = map.Size_Y * I_Map.Sub_Per_Cell;
            for (int sy = 0; sy < pass_size_y; sy = sy + 1)
            {
                for (int sx = 0; sx < pass_size_x; sx = sx + 1)
                {
                    int level = (int)map.Get_Pass_Level(sx, sy);
                    if (level == 0)
                    {
                        continue;
                    }
                    long offset = body + (long)sy * pass_stride + (sx >> 2);
                    int shift = (sx & 3) * 2;
                    data[offset] = (byte)(data[offset] | (level << shift));
                }
            }
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    int terrain_id = map.Get_Terrain(gx, gy);
                    long offset = body + pass_length + (long)gy * terrain_stride + (gx >> 1);
                    if ((gx & 1) == 0)
                    {
                        data[offset] = (byte)((data[offset] & 0xF0) | (terrain_id & 0x0F));
                    }
                    else
                    {
                        data[offset] = (byte)((data[offset] & 0x0F) | ((terrain_id & 0x0F) << 4));
                    }
                }
            }
            long height_base = body + pass_length + terrain_length;
            for (int vy = 0; vy < map.Size_Y + 1; vy = vy + 1)
            {
                for (int vx = 0; vx < map.Size_X + 1; vx = vx + 1)
                {
                    int height = map.Get_Vertex_Height(vx, vy);
                    int raw = height / Format_Keys.Height_Store_Unit;
                    long offset = height_base + ((long)vy * (map.Size_X + 1) + vx) * 2;
                    data[offset] = (byte)(raw & 0xFF);
                    data[offset + 1] = (byte)((raw >> 8) & 0xFF);
                }
            }
            return data;
        }

        /// <summary>
        /// 拼装文件头文本——以 `#Binary` 行收尾（其后即二进制体）。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <returns>头文本（UTF-8 编码前）。</returns>
        private static string Build_Header(I_Map map)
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
            builder.Append(Format_Keys.Kind_Map);
            builder.Append("\n");
            builder.Append("#");
            builder.Append(Format_Keys.Title_Map);
            builder.Append("\n");
            builder.Append(Format_Keys.Name_Key);
            builder.Append(":");
            builder.Append(map.Name);
            builder.Append("\n");
            builder.Append(Format_Keys.Size_X_Key);
            builder.Append(":");
            builder.Append(map.Size_X.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append(Format_Keys.Size_Y_Key);
            builder.Append(":");
            builder.Append(map.Size_Y.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append(Format_Keys.Cell_Size_Key);
            builder.Append(":");
            builder.Append(map.Cell_Size.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("#");
            builder.Append(Format_Keys.Title_Terrain);
            builder.Append("\n");
            for (int id = 1; id <= map.Terrain_Count; id = id + 1)
            {
                builder.Append(id.ToString(CultureInfo.InvariantCulture));
                builder.Append(":");
                builder.Append(map.Get_Terrain_Key(id));
                builder.Append("|");
                builder.Append(map.Get_Terrain_Atlas(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(map.Get_Terrain_Cost(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                if (map.Get_Terrain_Buildable(id) == true)
                {
                    builder.Append("true");
                }
                else
                {
                    builder.Append("false");
                }
                builder.Append("\n");
            }
            builder.Append("#");
            builder.Append(Format_Keys.Title_Binary);
            builder.Append("\n");
            return builder.ToString();
        }

        /// <summary>
        /// 拼装伴生摘要——尺寸 / 几何 / 统计，供人读与 diff；解析侧不消费。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <param name="bytes">已序列化的文件字节（取长度与指纹口径）。</param>
        /// <returns>摘要文本。</returns>
        private static string Build_Summary(I_Map map, byte[] bytes)
        {
            long blocked_sub_count = 0;
            long[] terrain_count = new long[map.Terrain_Count + 1];
            int pass_size_x = map.Size_X * I_Map.Sub_Per_Cell;
            int pass_size_y = map.Size_Y * I_Map.Sub_Per_Cell;
            for (int sy = 0; sy < pass_size_y; sy = sy + 1)
            {
                for (int sx = 0; sx < pass_size_x; sx = sx + 1)
                {
                    if (map.Get_Pass_Level(sx, sy) != Pass_Level.Pass_Free)
                    {
                        blocked_sub_count = blocked_sub_count + 1;
                    }
                }
            }
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    int terrain_id = map.Get_Terrain(gx, gy);
                    if (terrain_id >= 0 && terrain_id < terrain_count.Length)
                    {
                        terrain_count[terrain_id] = terrain_count[terrain_id] + 1;
                    }
                }
            }
            int height_min = 0;
            int height_max = 0;
            bool first = true;
            for (int vy = 0; vy < map.Size_Y + 1; vy = vy + 1)
            {
                for (int vx = 0; vx < map.Size_X + 1; vx = vx + 1)
                {
                    int height = map.Get_Vertex_Height(vx, vy);
                    if (first == true)
                    {
                        height_min = height;
                        height_max = height;
                        first = false;
                        continue;
                    }
                    if (height < height_min)
                    {
                        height_min = height;
                    }
                    if (height > height_max)
                    {
                        height_max = height;
                    }
                }
            }
            StringBuilder builder = new StringBuilder();
            builder.Append("#");
            builder.Append(Format_Keys.Version_Head);
            builder.Append("\n");
            builder.Append(Format_Keys.Protocol_Key);
            builder.Append(":");
            builder.Append(KRT_Text.Protocol_Text);
            builder.Append("\n");
            builder.Append(Format_Keys.Kind_Key);
            builder.Append(":Map_Summary\n");
            builder.Append("#Summary\n");
            builder.Append(Format_Keys.Name_Key);
            builder.Append(":");
            builder.Append(map.Name);
            builder.Append("\n");
            builder.Append(Format_Keys.Size_X_Key);
            builder.Append(":");
            builder.Append(map.Size_X.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append(Format_Keys.Size_Y_Key);
            builder.Append(":");
            builder.Append(map.Size_Y.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append(Format_Keys.Cell_Size_Key);
            builder.Append(":");
            builder.Append(map.Cell_Size.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("File_Bytes:");
            builder.Append(bytes.LongLength.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Blocked_Sub_Cells:");
            builder.Append(blocked_sub_count.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Height_Min:");
            builder.Append(height_min.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Height_Max:");
            builder.Append(height_max.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            for (int id = 1; id <= map.Terrain_Count; id = id + 1)
            {
                builder.Append("Terrain_");
                builder.Append(id.ToString(CultureInfo.InvariantCulture));
                builder.Append(":");
                builder.Append(map.Get_Terrain_Key(id));
                builder.Append("|");
                builder.Append(map.Get_Terrain_Atlas(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(map.Get_Terrain_Cost(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(terrain_count[id].ToString(CultureInfo.InvariantCulture));
                builder.Append("\n");
            }
            return builder.ToString();
        }
    }
}
