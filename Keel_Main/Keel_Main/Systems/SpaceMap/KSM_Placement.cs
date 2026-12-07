using System;

namespace Keel_Main
{
    /// <summary>
    /// 落位解析——把「想放哪里」解析为「实际放在哪里」，必须有解，绝不拒绝。
    /// 退让三级：想放的位置直接可用 → 环形搜索最近的可站位置 → 全图无可站位置时兜底落原点。
    /// 环形搜索遍历顺序固定，故同一输入必得同一落位（确定性）。
    /// </summary>
    public static class KSM_Placement
    {
        /// <summary>
        /// 解析落位。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="wanted">想放的位置（X / Y 参与夹取，Z 原样保留）。</param>
        /// <param name="radius">半径（千分位定点，0 允许）。</param>
        /// <param name="occupancy">动态占位查询；null 表示不考虑动态重叠。</param>
        /// <param name="placed">实际落位。</param>
        /// <returns>落位判定结果。</returns>
        public static KSM_Spawn_Result Resolve(
            KSM_Map_Data map,
            KSM_Point wanted,
            long radius,
            KSM_Occupancy? occupancy,
            out KSM_Point placed)
        {
            placed = KSM_Point.Zero;
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            bool clamped = false;
            long x = Clamp_Axis(wanted.X, radius, map.World_Extent_X, ref clamped);
            long y = Clamp_Axis(wanted.Y, radius, map.World_Extent_Y, ref clamped);
            KSM_Point start = new KSM_Point(x, y, wanted.Z);
            if (Is_Usable(map, start, radius, occupancy, true) == true)
            {
                placed = start;
                if (clamped == true)
                {
                    return KSM_Spawn_Result.Spawn_Adjusted;
                }
                return KSM_Spawn_Result.Spawn_OK;
            }
            KSM_Point probe = KSM_Point.Zero;
            if (Search_Ring(map, start, radius, occupancy, true, out probe) == true)
            {
                placed = probe;
                return KSM_Spawn_Result.Spawn_Adjusted;
            }
            if (Search_Ring(map, start, radius, occupancy, false, out probe) == true)
            {
                placed = probe;
                return KSM_Spawn_Result.Spawn_Overlapped;
            }
            placed = KSM_Point.Zero;
            return KSM_Spawn_Result.Spawn_Fallback;
        }

        /// <summary>
        /// 环形搜索——从起始格向外逐圈扩大，命中即返回；遍历顺序固定，首个命中即最近的唯一定义。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="start">起始点。</param>
        /// <param name="radius">半径。</param>
        /// <param name="occupancy">动态占位查询；null 表示不考虑动态重叠。</param>
        /// <param name="require_free">true 要求无动态重叠，false 只要求静态可站。</param>
        /// <param name="placed">命中的落位。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Search_Ring(
            KSM_Map_Data map,
            KSM_Point start,
            long radius,
            KSM_Occupancy? occupancy,
            bool require_free,
            out KSM_Point placed)
        {
            placed = start;
            long cell = map.Cell_Size;
            int origin_x = (int)(start.X / cell);
            int origin_y = (int)(start.Y / cell);
            for (int ring = 1; ring <= Map_Ring_Limit(map); ring = ring + 1)
            {
                for (int ox = origin_x - ring; ox <= origin_x + ring; ox = ox + 1)
                {
                    if (Try_Cell(map, ox, origin_y - ring, start.Z, radius, occupancy, require_free, out placed) == true)
                    {
                        return true;
                    }
                }
                for (int oy = origin_y - ring + 1; oy <= origin_y + ring; oy = oy + 1)
                {
                    if (Try_Cell(map, origin_x + ring, oy, start.Z, radius, occupancy, require_free, out placed) == true)
                    {
                        return true;
                    }
                }
                for (int ox = origin_x + ring - 1; ox >= origin_x - ring; ox = ox - 1)
                {
                    if (Try_Cell(map, ox, origin_y + ring, start.Z, radius, occupancy, require_free, out placed) == true)
                    {
                        return true;
                    }
                }
                for (int oy = origin_y + ring - 1; oy >= origin_y - ring + 1; oy = oy - 1)
                {
                    if (Try_Cell(map, origin_x - ring, oy, start.Z, radius, occupancy, require_free, out placed) == true)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 尝试一格——以格心为候选圆心，判定静态可站与动态是否重叠。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="base_z">高度（原样带到落位）。</param>
        /// <param name="radius">半径。</param>
        /// <param name="occupancy">动态占位查询；null 表示不考虑动态重叠。</param>
        /// <param name="require_free">是否要求无动态重叠。</param>
        /// <param name="placed">命中的落位。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Try_Cell(
            KSM_Map_Data map,
            int gx,
            int gy,
            long base_z,
            long radius,
            KSM_Occupancy? occupancy,
            bool require_free,
            out KSM_Point placed)
        {
            placed = KSM_Point.Zero;
            if (map.Is_In_Grid(gx, gy) == false)
            {
                return false;
            }
            long cell = map.Cell_Size;
            KSM_Point candidate = new KSM_Point((long)gx * cell + cell / 2, (long)gy * cell + cell / 2, base_z);
            if (Is_Usable(map, candidate, radius, occupancy, require_free) == false)
            {
                return false;
            }
            placed = candidate;
            return true;
        }

        /// <summary>
        /// 候选点是否可用——静态可站，且（按需）不与已放置实体重叠。
        /// </summary>
        private static bool Is_Usable(
            KSM_Map_Data map,
            KSM_Point candidate,
            long radius,
            KSM_Occupancy? occupancy,
            bool require_free)
        {
            if (KSM_Grid_Query.Can_Stand(map, candidate, radius) == false)
            {
                return false;
            }
            if (require_free == false)
            {
                return true;
            }
            if (occupancy == null)
            {
                return true;
            }
            if (occupancy.Overlaps(candidate, radius, 0) == true)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 把单个轴向坐标夹到 [半径, 世界边长 − 半径]；地图比直径还小时取中线。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="radius">半径。</param>
        /// <param name="extent">世界边长。</param>
        /// <param name="changed">夹取是否改变了取值。</param>
        /// <returns>夹取后的坐标。</returns>
        private static long Clamp_Axis(long value, long radius, long extent, ref bool changed)
        {
            long min = radius;
            long max = extent - radius;
            if (min > max)
            {
                long mid = extent / 2;
                if (value != mid)
                {
                    changed = true;
                }
                return mid;
            }
            if (value < min)
            {
                changed = true;
                return min;
            }
            if (value > max)
            {
                changed = true;
                return max;
            }
            return value;
        }
        /// <summary>
        /// 环形搜索的圈数上限——矩形地图取两向的长边，保证全图都能被扫到。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <returns>圈数上限。</returns>
        private static int Map_Ring_Limit(KSM_Map_Data map)
        {
            if (map.Size_X >= map.Size_Y)
            {
                return map.Size_X;
            }
            return map.Size_Y;
        }
    }
}
