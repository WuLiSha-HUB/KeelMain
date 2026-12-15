using System;

namespace Keel_Main
{
    /// <summary>
    /// 地图数据集——装载结果的系统侧视图：格距、尺寸与三层格点数据的查询入口。
    /// 数据本身住 <see cref="I_Map"/>（运行环境装载、进程级共享），本类只做校验与转发，不持有副本。
    /// 网格是结构不是状态：不参与演进、不进快照，因此不落数据区块。
    /// 边界外一律按实心处理——移动解析与落位因此天然挡住地图边缘，不需要额外的边界分支。
    /// </summary>
    public sealed class KSM_Map_Data
    {
        /// <summary>
        /// 默认格距（千分位定点）——100 世界单位，即 1 米（一格对应引擎内 1 米）。
        /// </summary>
        public const int Default_Cell_Size = 100000;

        /// <summary>
        /// 默认地图边长（格数）——1024 × 1024 格，边长 102400 世界单位（1024 米）。
        /// </summary>
        public const int Default_Size = 1024;

        /// <summary>
        /// 可通行标记——网格字节取此值即可通行。
        /// </summary>
        public const byte Cell_Open = 0;

        /// <summary>
        /// 实心标记——网格字节取此值即不可通行。
        /// </summary>
        public const byte Cell_Solid = 1;

        /// <summary>
        /// 地图数据源——只读查询面。
        /// </summary>
        private readonly I_Map _map;

        /// <summary>
        /// 包装一份已装载的地图。
        /// </summary>
        /// <param name="map">地图数据源（非空、尺寸与格距必须为正）。</param>
        public KSM_Map_Data(I_Map map)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据源不可为 null");
            }
            if (map.Size_X <= 0 || map.Size_Y <= 0)
            {
                throw new ArgumentException("地图尺寸必须为正 ｜ size=" + map.Size_X + "x" + map.Size_Y, "map");
            }
            if (map.Cell_Size <= 0)
            {
                throw new ArgumentException("格距必须为正 ｜ cell_size=" + map.Cell_Size, "map");
            }
            _map = map;
        }

        /// <summary>
        /// 由整张网格建一份正方形地图——测试与实例化装配用（内存形态，不读文件）。
        /// </summary>
        /// <param name="cell_size">格距（千分位定点，必须为正）。</param>
        /// <param name="size">地图边长（格数，必须为正）。</param>
        /// <param name="grid">可通行网格；长度必须等于 size × size，行主序。</param>
        public KSM_Map_Data(int cell_size, int size, byte[] grid)
        {
            if (cell_size <= 0)
            {
                throw new ArgumentException("格距必须为正 ｜ cell_size=" + cell_size, "cell_size");
            }
            if (size <= 0)
            {
                throw new ArgumentException("地图边长必须为正 ｜ size=" + size, "size");
            }
            if (grid == null)
            {
                throw new ArgumentNullException("grid", "网格数据不可为 null");
            }
            long expected = (long)size * size;
            if (grid.LongLength != expected)
            {
                throw new ArgumentException("网格长度与边长不符 ｜ 期望=" + expected + " 实际=" + grid.LongLength, "grid");
            }
            KSM_Map_Local local = new KSM_Map_Local(size, size, cell_size);
            for (int gy = 0; gy < size; gy = gy + 1)
            {
                for (int gx = 0; gx < size; gx = gx + 1)
                {
                    local.Set_Solid(gx, gy, grid[gy * size + gx] != Cell_Open);
                }
            }
            _map = local;
        }

        /// <summary>
        /// 地图数据源——供需要整层数据的消费方（装配期一次性取用）。
        /// </summary>
        public I_Map Source
        {
            get
            {
                return _map;
            }
        }

        /// <summary>
        /// 格距（千分位定点）——一个最小格对应的世界单位。
        /// </summary>
        public int Cell_Size
        {
            get
            {
                return _map.Cell_Size;
            }
        }

        /// <summary>
        /// 横向格数。
        /// </summary>
        public int Size_X
        {
            get
            {
                return _map.Size_X;
            }
        }

        /// <summary>
        /// 纵向格数。
        /// </summary>
        public int Size_Y
        {
            get
            {
                return _map.Size_Y;
            }
        }

        /// <summary>
        /// 地图世界宽度（千分位定点）；X 坐标域为 [0, World_Extent_X)。
        /// </summary>
        public long World_Extent_X
        {
            get
            {
                return _map.World_Extent_X;
            }
        }

        /// <summary>
        /// 地图世界高度（千分位定点）；Y 坐标域为 [0, World_Extent_Y)。
        /// </summary>
        public long World_Extent_Y
        {
            get
            {
                return _map.World_Extent_Y;
            }
        }

        /// <summary>
        /// 地形种类数。
        /// </summary>
        public int Terrain_Count
        {
            get
            {
                return _map.Terrain_Count;
            }
        }

        /// <summary>
        /// 网格是否落在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Grid(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= _map.Size_X || gy >= _map.Size_Y)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 取格子的原始标记——越界视为实心。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>格标记；越界返回 <c>Cell_Solid</c>。</returns>
        public byte Get_Cell(int gx, int gy)
        {
            if (_map.Is_Solid(gx, gy) == true)
            {
                return Cell_Solid;
            }
            return Cell_Open;
        }

        /// <summary>
        /// 格子是否实心——越界视为实心。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>实心返回 true。</returns>
        public bool Is_Solid(int gx, int gy)
        {
            return _map.Is_Solid(gx, gy);
        }

        /// <summary>
        /// 取格子的地形编号——越界返回 0。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号（1 起）；越界或未铺设返回 0。</returns>
        public int Get_Terrain(int gx, int gy)
        {
            return _map.Get_Terrain(gx, gy);
        }

        /// <summary>
        /// 取格点高度（千分位定点）。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度；越界返回 0。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            return _map.Get_Vertex_Height(vx, vy);
        }

        /// <summary>
        /// 复制一份可通行网格——供外观层渲染棋盘等只读用途，避免外部持有内部数组。
        /// </summary>
        /// <returns>网格副本（长度 = Size_X × Size_Y，行主序）。</returns>
        public byte[] Get_Grid_Copy()
        {
            byte[] copy = new byte[_map.Size_X * _map.Size_Y];
            for (int gy = 0; gy < _map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < _map.Size_X; gx = gx + 1)
                {
                    copy[gy * _map.Size_X + gx] = Get_Cell(gx, gy);
                }
            }
            return copy;
        }
    }
}
