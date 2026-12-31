using System.Globalization;
using Keel_Godot;

namespace TG_View
{
    /// <summary>
    /// 地图只读视图（TG 侧适配器）——把画面帧 `#act.map` 段解析成 <see cref="KGV_Map_View"/>。
    /// 坡度按中心差分现算（与 `KRT_Map` 同式 · 边界单侧差分 · 千分比）；通行等级由墙行映射（墙 1 → 3 不可存在 · 0 → 0 自由）。
    /// </summary>
    public sealed class TG_Map_View : KGV_Map_View
    {
        /// <summary>
        /// 地图横向格数。
        /// </summary>
        private readonly int _size_x;

        /// <summary>
        /// 地图纵向格数。
        /// </summary>
        private readonly int _size_y;

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        private readonly int _cell_size;

        /// <summary>
        /// 顶点高度——行主序 (Size_X + 1) × (Size_Y + 1)，千分位定点。
        /// </summary>
        private readonly int[] _heights;

        /// <summary>
        /// 每格地形号——行主序 Size_X × Size_Y。
        /// </summary>
        private readonly int[] _terrain;

        /// <summary>
        /// 每格墙标志——行主序 Size_X × Size_Y（1 = 不可步行）。
        /// </summary>
        private readonly int[] _walls;

        /// <summary>
        /// 地形键表——下标 = 地形号（0 项留空）。
        /// </summary>
        private readonly string[] _terrain_keys;

        /// <summary>
        /// 地形图集索引表——下标 = 地形号。
        /// </summary>
        private readonly int[] _terrain_atlas;

        /// <summary>
        /// 地形种类数。
        /// </summary>
        private readonly int _terrain_count;

        /// <summary>
        /// 地图横向格数。
        /// </summary>
        public int Size_X
        {
            get
            {
                return _size_x;
            }
        }

        /// <summary>
        /// 地图纵向格数。
        /// </summary>
        public int Size_Y
        {
            get
            {
                return _size_y;
            }
        }

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        public int Cell_Size
        {
            get
            {
                return _cell_size;
            }
        }

        /// <summary>
        /// 地形种类数。
        /// </summary>
        public int Terrain_Count
        {
            get
            {
                return _terrain_count;
            }
        }

        /// <summary>
        /// 私有构造——实例只经 <see cref="Parse"/> 产出。
        /// </summary>
        /// <param name="size_x">横向格数。</param>
        /// <param name="size_y">纵向格数。</param>
        /// <param name="cell_size">格距。</param>
        /// <param name="heights">顶点高度表。</param>
        /// <param name="terrain">每格地形号表。</param>
        /// <param name="walls">每格墙标志表。</param>
        /// <param name="terrain_keys">地形键表。</param>
        /// <param name="terrain_atlas">地形图集索引表。</param>
        /// <param name="terrain_count">地形种类数。</param>
        private TG_Map_View(int size_x, int size_y, int cell_size, int[] heights, int[] terrain, int[] walls,
            string[] terrain_keys, int[] terrain_atlas, int terrain_count)
        {
            _size_x = size_x;
            _size_y = size_y;
            _cell_size = cell_size;
            _heights = heights;
            _terrain = terrain;
            _walls = walls;
            _terrain_keys = terrain_keys;
            _terrain_atlas = terrain_atlas;
            _terrain_count = terrain_count;
        }

        /// <summary>
        /// 解析画面帧 `#act.map` 段——缺段 / 尺寸不合形 / 行数或列数不符即返回 null（不猜）。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        /// <param name="section">段名（`act.map`）。</param>
        /// <returns>地图视图；不合形返回 null。</returns>
        public static TG_Map_View? Parse(TG_View_Frame_Reader reader, string section)
        {
            if (reader.Has_Section(section) == false)
            {
                return null;
            }
            int size_x = reader.Get_Int(section, "尺寸X");
            int size_y = reader.Get_Int(section, "尺寸Y");
            int cell = reader.Get_Int(section, "格距");
            string[] height_rows = reader.Get_Rows(section, "高度");
            string[] wall_rows = reader.Get_Rows(section, "墙");
            string[] terrain_rows = reader.Get_Rows(section, "地形");
            string[] table_rows = reader.Get_Rows(section, "地形表");
            if (size_x <= 0 || size_y <= 0 || cell <= 0)
            {
                return null;
            }
            if (height_rows.Length != size_y + 1 || wall_rows.Length != size_y || terrain_rows.Length != size_y)
            {
                return null;
            }
            int[] heights = new int[(size_x + 1) * (size_y + 1)];
            for (int row = 0; row < height_rows.Length; row = row + 1)
            {
                string[] fields = height_rows[row].Split('|');
                if (fields.Length != size_x + 1)
                {
                    return null;
                }
                for (int col = 0; col < fields.Length; col = col + 1)
                {
                    int value = 0;
                    if (int.TryParse(fields[col], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) == false)
                    {
                        return null;
                    }
                    heights[row * (size_x + 1) + col] = value;
                }
            }
            int[] terrain = new int[size_x * size_y];
            for (int row = 0; row < terrain_rows.Length; row = row + 1)
            {
                string[] fields = terrain_rows[row].Split('|');
                if (fields.Length != size_x)
                {
                    return null;
                }
                for (int col = 0; col < fields.Length; col = col + 1)
                {
                    int value = 0;
                    if (int.TryParse(fields[col], NumberStyles.Integer, CultureInfo.InvariantCulture, out value) == false)
                    {
                        return null;
                    }
                    terrain[row * size_x + col] = value;
                }
            }
            int[] walls = new int[size_x * size_y];
            for (int row = 0; row < wall_rows.Length; row = row + 1)
            {
                string[] fields = wall_rows[row].Split('|');
                if (fields.Length != size_x)
                {
                    return null;
                }
                for (int col = 0; col < fields.Length; col = col + 1)
                {
                    walls[row * size_x + col] = fields[col] == "1" ? 1 : 0;
                }
            }
            int terrain_count = 0;
            for (int i = 0; i < table_rows.Length; i = i + 1)
            {
                string[] fields = table_rows[i].Split('|');
                if (fields.Length < 3)
                {
                    return null;
                }
                int id = 0;
                if (int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) == false)
                {
                    return null;
                }
                if (id > terrain_count)
                {
                    terrain_count = id;
                }
            }
            string[] keys = new string[terrain_count + 1];
            int[] atlas = new int[terrain_count + 1];
            for (int i = 0; i < keys.Length; i = i + 1)
            {
                keys[i] = string.Empty;
            }
            for (int i = 0; i < table_rows.Length; i = i + 1)
            {
                string[] fields = table_rows[i].Split('|');
                int id = 0;
                int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
                int value = 0;
                int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
                if (id >= 1 && id <= terrain_count)
                {
                    keys[id] = fields[1];
                    atlas[id] = value;
                }
            }
            return new TG_Map_View(size_x, size_y, cell, heights, terrain, walls, keys, atlas, terrain_count);
        }

        /// <summary>
        /// 取格子的地形编号——越界返回 0（无地形）。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号（1 起）；越界返回 0。</returns>
        public int Get_Terrain(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= _size_x || gy >= _size_y)
            {
                return 0;
            }
            return _terrain[gy * _size_x + gx];
        }

        /// <summary>
        /// 取地形键。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>地形键；编号无效返回空串。</returns>
        public string Get_Terrain_Key(int terrain_id)
        {
            if (terrain_id < 1 || terrain_id > _terrain_count)
            {
                return string.Empty;
            }
            return _terrain_keys[terrain_id];
        }

        /// <summary>
        /// 取地形图集索引。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        public int Get_Terrain_Atlas(int terrain_id)
        {
            if (terrain_id < 1 || terrain_id > _terrain_count)
            {
                return 0;
            }
            return _terrain_atlas[terrain_id];
        }

        /// <summary>
        /// 取格点高度（千分位定点）——越界返回 0。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>格点高度（千分位定点）；越界返回 0。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                return 0;
            }
            return _heights[vy * (_size_x + 1) + vx];
        }

        /// <summary>
        /// 取格点坡度（千分比 · 1000 = 1:1）——内部格点中心差分、边界单侧差分；越界写出 0。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        public void Get_Vertex_Slope(int vx, int vy, out long slope_x, out long slope_y)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                slope_x = 0;
                slope_y = 0;
                return;
            }
            if (vx == 0)
            {
                slope_x = ((long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx, vy)) * 1000 / _cell_size;
            }
            else if (vx == _size_x)
            {
                slope_x = ((long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx - 1, vy)) * 1000 / _cell_size;
            }
            else
            {
                slope_x = ((long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx - 1, vy)) * 1000 / (2L * _cell_size);
            }
            if (vy == 0)
            {
                slope_y = ((long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy)) * 1000 / _cell_size;
            }
            else if (vy == _size_y)
            {
                slope_y = ((long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx, vy - 1)) * 1000 / _cell_size;
            }
            else
            {
                slope_y = ((long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy - 1)) * 1000 / (2L * _cell_size);
            }
        }

        /// <summary>
        /// 取子格通行等级——墙行映射（墙 1 → 3 不可存在 · 0 → 0 自由）；越界返回 3。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级（int 0..3）。</returns>
        public int Get_Pass_Level(int sx, int sy)
        {
            int gx = sx / KGV_Map_View.Sub_Per_Cell;
            int gy = sy / KGV_Map_View.Sub_Per_Cell;
            if (gx < 0 || gy < 0 || gx >= _size_x || gy >= _size_y)
            {
                return 3;
            }
            return _walls[gy * _size_x + gx] == 1 ? 3 : 0;
        }
    }
}
