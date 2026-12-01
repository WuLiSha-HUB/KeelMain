using Keel_SpaceMap;

namespace TG_Game
{
    /// <summary>
    /// 测试地图生成器——按固定种子确定性生成可通行网格，逻辑层与外观层各调一次即得同一份地图。
    /// 同一种子 + 同一算法 = 同一网格：两侧不需要文件、不需要路径协商，也不可能出现两份不一致的数据。
    /// 随机数由本类自持（xorshift64），不占内核随机源——地图是装配配置，不属于演进状态。
    /// </summary>
    public static class TG_Map_Gen
    {
        /// <summary>
        /// 地图生成种子——装配配置，两侧必须同值。
        /// </summary>
        public const ulong Default_Seed = 0x5DEECE66DUL;

        /// <summary>
        /// 地图边长（格数）。
        /// </summary>
        public const int Map_Size = KSM_Map_Data.Default_Size;

        /// <summary>
        /// 外围墙厚度（格）——地图四周不可通行的圈宽。
        /// </summary>
        public const int Wall_Thickness = 2;

        /// <summary>
        /// 障碍块数量——地图内部的矩形障碍区域个数。
        /// </summary>
        public const int Block_Count = 28;

        /// <summary>
        /// 障碍块最小边长（格）。
        /// </summary>
        public const int Block_Min = 24;

        /// <summary>
        /// 障碍块最大边长（格）。
        /// </summary>
        public const int Block_Max = 72;

        /// <summary>
        /// 中心保留半径（格）——中心这块always 可通行，保证至少有一个可用落点。
        /// </summary>
        public const int Center_Clear_Radius = 16;

        /// <summary>
        /// 生成地图数据集。
        /// </summary>
        /// <param name="seed">生成种子。</param>
        /// <returns>地图数据集。</returns>
        public static KSM_Map_Data Gen(ulong seed)
        {
            int size = Map_Size;
            byte[] grid = new byte[size * size];
            ulong state = seed;
            if (state == 0)
            {
                state = 0x9E3779B97F4A7C15UL;
            }
            for (int gy = 0; gy < size; gy = gy + 1)
            {
                for (int gx = 0; gx < size; gx = gx + 1)
                {
                    if (Is_Wall(gx, gy, size) == true)
                    {
                        grid[gy * size + gx] = KSM_Map_Data.Cell_Solid;
                    }
                }
            }
            int center = size / 2;
            for (int b = 0; b < Block_Count; b = b + 1)
            {
                state = Next_State(state);
                int x0 = 64 + (int)(state % (ulong)(size - 160));
                state = Next_State(state);
                int y0 = 64 + (int)(state % (ulong)(size - 160));
                state = Next_State(state);
                int w = Block_Min + (int)(state % (ulong)(Block_Max - Block_Min + 1));
                state = Next_State(state);
                int h = Block_Min + (int)(state % (ulong)(Block_Max - Block_Min + 1));
                if (Is_Center_Clear(x0, y0, center) == true)
                {
                    continue;
                }
                for (int gy = y0; gy < y0 + h; gy = gy + 1)
                {
                    for (int gx = x0; gx < x0 + w; gx = gx + 1)
                    {
                        if (gx < 0 || gy < 0 || gx >= size || gy >= size)
                        {
                            continue;
                        }
                        if (Is_Center_Clear(gx, gy, center) == true)
                        {
                            continue;
                        }
                        grid[gy * size + gx] = KSM_Map_Data.Cell_Solid;
                    }
                }
            }
            return new KSM_Map_Data(KSM_Map_Data.Default_Cell_Size, size, grid);
        }

        /// <summary>
        /// 是否属于外围墙。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="size">边长。</param>
        /// <returns>是墙返回 true。</returns>
        private static bool Is_Wall(int gx, int gy, int size)
        {
            if (gx < Wall_Thickness || gy < Wall_Thickness)
            {
                return true;
            }
            if (gx >= size - Wall_Thickness || gy >= size - Wall_Thickness)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 是否落在中心保留区——保证地图至少有一个可通行落点。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="center">中心格下标。</param>
        /// <returns>在保留区返回 true。</returns>
        private static bool Is_Center_Clear(int gx, int gy, int center)
        {
            int dx = gx - center;
            int dy = gy - center;
            if (dx * dx + dy * dy <= Center_Clear_Radius * Center_Clear_Radius)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// xorshift64 单步——纯整数、无浮点、同输入同输出。
        /// </summary>
        /// <param name="state">当前状态。</param>
        /// <returns>下一个状态。</returns>
        private static ulong Next_State(ulong state)
        {
            ulong value = state;
            value = value ^ (value << 13);
            value = value ^ (value >> 7);
            value = value ^ (value << 17);
            return value;
        }
    }
}
