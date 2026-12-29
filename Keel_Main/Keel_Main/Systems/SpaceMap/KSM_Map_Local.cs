using System;
using System.Collections.Generic;

namespace Keel_Main
{
    /// <summary>
    /// 内存地图——<see cref="I_Map"/> 的可写实现，供测试与地图生成器使用。
    /// 与文件装载实现（<c>KRT_Map</c>）查询面完全一致，区别只在数据来源：本类逐格可写，不读文件。
    /// 内存形态按「一格一字节」存碰撞与地形，不做位压缩——可写实现追求可改，不追求体积。
    /// </summary>
    public sealed class KSM_Map_Local : I_Map
    {
        /// <summary>
        /// 地图名。
        /// </summary>
        private string _name;

        /// <summary>
        /// 横向格数。
        /// </summary>
        private readonly int _size_x;

        /// <summary>
        /// 纵向格数。
        /// </summary>
        private readonly int _size_y;

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        private readonly int _cell_size;

        /// <summary>
        /// 通行等级表——子格分辨率（Size_X × 4 列 × Size_Y × 4 行），一子格一字节存通行等级。
        /// </summary>
        private readonly byte[] _pass;

        /// <summary>
        /// 地形表——一格一字节，存地形编号（0 = 未铺设）。
        /// </summary>
        private readonly byte[] _terrain;

        /// <summary>
        /// 顶点高度（千分位定点）——尺寸 (Size_X + 1) × (Size_Y + 1)。
        /// </summary>
        private readonly int[] _height;

        /// <summary>
        /// 地形属性表——下标 = 地形编号 − 1。
        /// </summary>
        private readonly List<Terrain_Row> _terrains;

        /// <summary>
        /// 地形属性行。
        /// </summary>
        private sealed class Terrain_Row
        {
            /// <summary>
            /// 地形键。
            /// </summary>
            public string Terrain_Key = string.Empty;

            /// <summary>
            /// 图集索引。
            /// </summary>
            public int Atlas_Index;

            /// <summary>
            /// 通行代价（千分位定点）。
            /// </summary>
            public int Move_Cost = 1000;

            /// <summary>
            /// 是否可建造。
            /// </summary>
            public bool Buildable = true;
        }

        /// <summary>
        /// 建一张空地图——全可通行、无地形、高度全零。
        /// </summary>
        /// <param name="size_x">横向格数（必须为正）。</param>
        /// <param name="size_y">纵向格数（必须为正）。</param>
        /// <param name="cell_size">格距（千分位定点，必须为正）。</param>
        public KSM_Map_Local(int size_x, int size_y, int cell_size)
        {
            if (size_x <= 0)
            {
                throw new ArgumentException("横向格数必须为正 ｜ size_x=" + size_x, "size_x");
            }
            if (size_y <= 0)
            {
                throw new ArgumentException("纵向格数必须为正 ｜ size_y=" + size_y, "size_y");
            }
            if (cell_size <= 0)
            {
                throw new ArgumentException("格距必须为正 ｜ cell_size=" + cell_size, "cell_size");
            }
            _name = "local";
            _size_x = size_x;
            _size_y = size_y;
            _cell_size = cell_size;
            _pass = new byte[size_x * size_y * I_Map.Sub_Per_Cell * I_Map.Sub_Per_Cell];
            _terrain = new byte[size_x * size_y];
            _height = new int[(size_x + 1) * (size_y + 1)];
            _terrains = new List<Terrain_Row>();
        }

        /// <summary>
        /// 地图名。
        /// </summary>
        public string Name
        {
            get
            {
                return _name;
            }
        }

        /// <summary>
        /// 横向格数。
        /// </summary>
        public int Size_X
        {
            get
            {
                return _size_x;
            }
        }

        /// <summary>
        /// 纵向格数。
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
        /// 世界宽度（千分位定点）。
        /// </summary>
        public long World_Extent_X
        {
            get
            {
                return (long)_cell_size * _size_x;
            }
        }

        /// <summary>
        /// 世界高度（千分位定点）。
        /// </summary>
        public long World_Extent_Y
        {
            get
            {
                return (long)_cell_size * _size_y;
            }
        }

        /// <summary>
        /// 指纹——内存地图不落盘，指纹固定为零串。
        /// </summary>
        public string Hash
        {
            get
            {
                return "0000000000000000";
            }
        }

        /// <summary>
        /// 地形种类数。
        /// </summary>
        public int Terrain_Count
        {
            get
            {
                return _terrains.Count;
            }
        }

        /// <summary>
        /// 设定地图名。
        /// </summary>
        /// <param name="name">地图名。</param>
        public void Set_Name(string name)
        {
            _name = name;
        }

        /// <summary>
        /// 追加一种地形——编号按追加顺序自 1 起。
        /// </summary>
        /// <param name="terrain_key">地形键。</param>
        /// <param name="atlas_index">图集索引。</param>
        /// <param name="move_cost">通行代价（千分位定点）。</param>
        /// <param name="buildable">是否可建造。</param>
        /// <returns>该地形的编号（1 起）。</returns>
        public int Add_Terrain(string terrain_key, int atlas_index, int move_cost, bool buildable)
        {
            Terrain_Row row = new Terrain_Row();
            row.Terrain_Key = terrain_key;
            row.Atlas_Index = atlas_index;
            row.Move_Cost = move_cost;
            row.Buildable = buildable;
            _terrains.Add(row);
            return _terrains.Count;
        }

        /// <summary>
        /// 设定一个子格的通行等级——越界即抛异常（写面不做静默丢弃）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <param name="level">通行等级。</param>
        public void Set_Pass_Level(int sx, int sy, Pass_Level level)
        {
            if (sx < 0 || sy < 0 || sx >= _size_x * I_Map.Sub_Per_Cell || sy >= _size_y * I_Map.Sub_Per_Cell)
            {
                throw new ArgumentException("子格坐标越界 ｜ sx=" + sx + " sy=" + sy);
            }
            _pass[sy * (_size_x * I_Map.Sub_Per_Cell) + sx] = (byte)level;
        }

        /// <summary>
        /// 设定一格的地形编号——越界或编号超出现有地形即抛异常。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        public void Set_Terrain(int gx, int gy, int terrain_id)
        {
            Require_Cell(gx, gy);
            if (terrain_id < 0 || terrain_id > _terrains.Count)
            {
                throw new ArgumentException("地形编号越界 ｜ terrain_id=" + terrain_id, "terrain_id");
            }
            _terrain[gy * _size_x + gx] = (byte)terrain_id;
        }

        /// <summary>
        /// 设定一个格点的高度——越界即抛异常。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="height">地面高度（千分位定点）。</param>
        public void Set_Vertex_Height(int vx, int vy, int height)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                throw new ArgumentException("格点坐标越界 ｜ vx=" + vx + " vy=" + vy);
            }
            _height[vy * (_size_x + 1) + vx] = height;
        }

        /// <summary>
        /// 格子是否落在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Grid(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= _size_x || gy >= _size_y)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 取子格通行等级——越界返回 Block_Exist（等价地图外）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        public Pass_Level Get_Pass_Level(int sx, int sy)
        {
            if (sx < 0 || sy < 0 || sx >= _size_x * I_Map.Sub_Per_Cell || sy >= _size_y * I_Map.Sub_Per_Cell)
            {
                return Pass_Level.Block_Exist;
            }
            return (Pass_Level)_pass[sy * (_size_x * I_Map.Sub_Per_Cell) + sx];
        }

        /// <summary>
        /// 取地形编号——越界返回 0。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号；越界或未铺设返回 0。</returns>
        public int Get_Terrain(int gx, int gy)
        {
            if (Is_In_Grid(gx, gy) == false)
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
            Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Terrain_Key;
        }

        /// <summary>
        /// 取地形图集索引。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        public int Get_Terrain_Atlas(int terrain_id)
        {
            Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return 0;
            }
            return row.Atlas_Index;
        }

        /// <summary>
        /// 取地形通行代价（千分位定点）。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>通行代价；编号无效返回 0。</returns>
        public int Get_Terrain_Cost(int terrain_id)
        {
            Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return 0;
            }
            return row.Move_Cost;
        }

        /// <summary>
        /// 地形是否可建造。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>可建造返回 true；编号无效返回 false。</returns>
        public bool Get_Terrain_Buildable(int terrain_id)
        {
            Terrain_Row? row = Find_Terrain(terrain_id);
            if (row == null)
            {
                return false;
            }
            return row.Buildable;
        }

        /// <summary>
        /// 取格点高度（千分位定点）。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度；越界返回 0。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            if (vx < 0 || vy < 0 || vx > _size_x || vy > _size_y)
            {
                return 0;
            }
            return _height[vy * (_size_x + 1) + vx];
        }

        /// <summary>
        /// 取地面高度（千分位定点）——世界坐标 (x, y) 处四顶点双线性插值；越界返回 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        public long Get_Ground_Z(long x, long y)
        {
            if (x < 0 || y < 0 || x >= World_Extent_X || y >= World_Extent_Y)
            {
                return 0;
            }
            int gx = (int)(x / _cell_size);
            int gy = (int)(y / _cell_size);
            long wx = (x % _cell_size) * 1000 / _cell_size;
            long wy = (y % _cell_size) * 1000 / _cell_size;
            long h00 = Get_Vertex_Height(gx, gy);
            long h10 = Get_Vertex_Height(gx + 1, gy);
            long h01 = Get_Vertex_Height(gx, gy + 1);
            long h11 = Get_Vertex_Height(gx + 1, gy + 1);
            Int128 top = (Int128)h00 * (1000 - wx) + (Int128)h10 * wx;
            Int128 bottom = (Int128)h01 * (1000 - wx) + (Int128)h11 * wx;
            Int128 value = top * (1000 - wy) + bottom * wy;
            return (long)(value / 1000000);
        }

        /// <summary>
        /// 取地面坡度（千分比 · 1000 = 1:1）——世界坐标 (x, y) 处双线性插值；越界写出 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        public void Get_Ground_Slope(long x, long y, out long slope_x, out long slope_y)
        {
            if (x < 0 || y < 0 || x >= World_Extent_X || y >= World_Extent_Y)
            {
                slope_x = 0;
                slope_y = 0;
                return;
            }
            int gx = (int)(x / _cell_size);
            int gy = (int)(y / _cell_size);
            long wx = (x % _cell_size) * 1000 / _cell_size;
            long wy = (y % _cell_size) * 1000 / _cell_size;
            slope_x = Bilinear_Slope(true, gx, gy, wx, wy);
            slope_y = Bilinear_Slope(false, gx, gy, wx, wy);
        }

        /// <summary>
        /// 取格点坡度（千分比 · 1000 = 1:1）——现场从顶点高度差分（内部中心差分、边界单侧差分）；越界写出 0。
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
            slope_x = Vertex_Slope_X(vx, vy);
            slope_y = Vertex_Slope_Y(vx, vy);
        }

        /// <summary>
        /// 算一个格点的 X 向坡度（千分比）——内部中心差分，边界单侧差分。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>X 向坡度（千分比）。</returns>
        private long Vertex_Slope_X(int vx, int vy)
        {
            if (_size_x == 0)
            {
                return 0;
            }
            if (vx == 0)
            {
                long d = (long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx, vy);
                return d * 1000 / _cell_size;
            }
            if (vx == _size_x)
            {
                long d = (long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx - 1, vy);
                return d * 1000 / _cell_size;
            }
            long dc = (long)Get_Vertex_Height(vx + 1, vy) - Get_Vertex_Height(vx - 1, vy);
            return dc * 1000 / (2L * _cell_size);
        }

        /// <summary>
        /// 算一个格点的 Y 向坡度（千分比）——内部中心差分，边界单侧差分。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>Y 向坡度（千分比）。</returns>
        private long Vertex_Slope_Y(int vx, int vy)
        {
            if (_size_y == 0)
            {
                return 0;
            }
            if (vy == 0)
            {
                long d = (long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy);
                return d * 1000 / _cell_size;
            }
            if (vy == _size_y)
            {
                long d = (long)Get_Vertex_Height(vx, vy) - Get_Vertex_Height(vx, vy - 1);
                return d * 1000 / _cell_size;
            }
            long dc = (long)Get_Vertex_Height(vx, vy + 1) - Get_Vertex_Height(vx, vy - 1);
            return dc * 1000 / (2L * _cell_size);
        }

        /// <summary>
        /// 对坡度场做四顶点双线性插值（现场从顶点高度差分）。
        /// </summary>
        /// <param name="is_x">true = X 向坡度 · false = Y 向坡度。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="wx">X 内插权重（千分比）。</param>
        /// <param name="wy">Y 内插权重（千分比）。</param>
        /// <returns>插值结果。</returns>
        private long Bilinear_Slope(bool is_x, int gx, int gy, long wx, long wy)
        {
            long v00 = is_x ? Vertex_Slope_X(gx, gy) : Vertex_Slope_Y(gx, gy);
            long v10 = is_x ? Vertex_Slope_X(gx + 1, gy) : Vertex_Slope_Y(gx + 1, gy);
            long v01 = is_x ? Vertex_Slope_X(gx, gy + 1) : Vertex_Slope_Y(gx, gy + 1);
            long v11 = is_x ? Vertex_Slope_X(gx + 1, gy + 1) : Vertex_Slope_Y(gx + 1, gy + 1);
            Int128 top = (Int128)v00 * (1000 - wx) + (Int128)v10 * wx;
            Int128 bottom = (Int128)v01 * (1000 - wx) + (Int128)v11 * wx;
            Int128 value = top * (1000 - wy) + bottom * wy;
            return (long)(value / 1000000);
        }

        /// <summary>
        /// 按编号取地形属性行。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>属性行；编号无效为 null。</returns>
        private Terrain_Row? Find_Terrain(int terrain_id)
        {
            if (terrain_id <= 0 || terrain_id > _terrains.Count)
            {
                return null;
            }
            return _terrains[terrain_id - 1];
        }

        /// <summary>
        /// 校验格坐标在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        private void Require_Cell(int gx, int gy)
        {
            if (Is_In_Grid(gx, gy) == false)
            {
                throw new ArgumentException("格坐标越界 ｜ gx=" + gx + " gy=" + gy);
            }
        }
    }
}
