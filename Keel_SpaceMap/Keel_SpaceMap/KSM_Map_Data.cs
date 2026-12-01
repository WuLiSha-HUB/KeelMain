using System;

namespace Keel_SpaceMap
{
    /// <summary>
    /// 地图数据集——格距、边长与可通行网格；装配期一次装载，随内核生命周期常驻。
    /// 网格是结构不是状态：它不参与演进、不进快照，因此住成员字段而非数据区块。
    /// 边界外一律按实心处理——移动解析与落位因此天然挡住地图边缘，不需要额外的边界分支。
    /// </summary>
    public sealed class KSM_Map_Data
    {
        /// <summary>
        /// 默认格距（千分位定点）——32 世界单位，即 32 厘米。
        /// </summary>
        public const int Default_Cell_Size = 32000;

        /// <summary>
        /// 默认地图边长（格数）——1024 × 1024 格，边长 32768 世界单位。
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
        /// 可通行网格——长度 = 边长 × 边长，行主序（先 Y 后 X）。
        /// </summary>
        private readonly byte[] _grid;

        /// <summary>
        /// 格距（千分位定点）——一个最小格对应的世界单位。
        /// </summary>
        public int Cell_Size
        {
            get;
        }

        /// <summary>
        /// 地图边长（格数）——正方形地图，X / Y 两向同长。
        /// </summary>
        public int Size
        {
            get;
        }

        /// <summary>
        /// 地图世界边长（千分位定点）= 格距 × 边长；坐标域为 [0, World_Extent)。
        /// </summary>
        public long World_Extent
        {
            get;
        }

        /// <summary>
        /// 构造地图数据集。
        /// </summary>
        /// <param name="cell_size">格距（千分位定点，必须为正）。</param>
        /// <param name="size">地图边长（格数，必须为正）。</param>
        /// <param name="grid">可通行网格；长度必须等于 size × size。</param>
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
            Cell_Size = cell_size;
            Size = size;
            World_Extent = (long)cell_size * size;
            _grid = grid;
        }
        /// <summary>
        /// 复制一份可通行网格——供外观层渲染棋盘等只读用途，避免外部持有内部数组。
        /// </summary>
        /// <returns>网格副本（长度 = 边长 × 边长）。</returns>
        public byte[] Get_Grid_Copy()
        {
            byte[] copy = new byte[_grid.Length];
            for (int i = 0; i < _grid.Length; i = i + 1)
            {
                copy[i] = _grid[i];
            }
            return copy;
        }

        /// <summary>
        /// 网格是否落在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        public bool Is_In_Grid(int gx, int gy)
        {
            if (gx < 0 || gy < 0 || gx >= Size || gy >= Size)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 取格子的原始字节——越界视为实心。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>格字节；越界返回 <c>Cell_Solid</c>。</returns>
        public byte Get_Cell(int gx, int gy)
        {
            if (Is_In_Grid(gx, gy) == false)
            {
                return Cell_Solid;
            }
            return _grid[gy * Size + gx];
        }

        /// <summary>
        /// 格子是否实心——越界视为实心。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>实心返回 true。</returns>
        public bool Is_Solid(int gx, int gy)
        {
            return Get_Cell(gx, gy) != Cell_Open;
        }

        /// <summary>
        /// 建一张全可通行的空地图——测试与实例化装配用。
        /// </summary>
        /// <param name="size">地图边长（格数）。</param>
        /// <returns>全可通行的地图数据集。</returns>
        public static KSM_Map_Data Create_Empty(int size)
        {
            byte[] grid = new byte[(long)size * size];
            return new KSM_Map_Data(Default_Cell_Size, size, grid);
        }
    }
}
