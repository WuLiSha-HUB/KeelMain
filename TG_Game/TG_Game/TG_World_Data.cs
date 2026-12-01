using Keel_SpaceMap;

namespace TG_Game
{
    /// <summary>
    /// 世界数据门面——把地图数据以纯 BCL 形态交给外观层。
    /// 外观层对 Keel 零依赖：它拿到的只有 int 与 byte[]，不认识 KSM_* 任何类型。
    /// 逻辑层与外观层各自调用同一生成器，故两侧看到的是同一份地图——不存在两份数据不一致的可能。
    /// </summary>
    public static class TG_World_Data
    {
        /// <summary>
        /// 地图边长（格数）。
        /// </summary>
        /// <returns>边长。</returns>
        public static int Get_Map_Size()
        {
            return TG_Map_Gen.Map_Size;
        }

        /// <summary>
        /// 最小格的世界单位（厘米）——1 格 = 该值。
        /// </summary>
        /// <returns>格距（千分位定点）。</returns>
        public static int Get_Cell_Size()
        {
            return KSM_Map_Data.Default_Cell_Size;
        }

        /// <summary>
        /// 可通行网格副本——行主序，0 可通行 / 1 实心。
        /// </summary>
        /// <returns>网格副本。</returns>
        public static byte[] Get_Grid_Copy()
        {
            KSM_Map_Data map = TG_Map_Gen.Gen(TG_Map_Gen.Default_Seed);
            return map.Get_Grid_Copy();
        }
    }
}
