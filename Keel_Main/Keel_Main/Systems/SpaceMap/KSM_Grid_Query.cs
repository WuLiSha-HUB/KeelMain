using System;

namespace Keel_Main
{
    /// <summary>
    /// 静态网格查询与移动解析——纯算法，只依赖地图数据集，不认识数据区与实体槽。
    /// 全程定点整数：不开方、不用浮点、不取除法精度，圆形判定一律比较距离平方。
    /// </summary>
    public static class KSM_Grid_Query
    {
        /// <summary>
        /// 圆形区域在静态网格上是否可站——贴边（相切）按相交处理，出界即不可站。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径（千分位定点，0 允许）。</param>
        /// <param name="allowed">可通行的最高子格等级——子格等级高于它即挡（walk = Pass_Free，fly = Block_Walk）。</param>
        /// <returns>可站返回 true。</returns>
        public static bool Can_Stand(KSM_Map_Data map, KSM_Point center, long radius, Pass_Level allowed)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            long cell = map.Cell_Size;
            long sub = cell / I_Map.Sub_Per_Cell;
            long extent_x = map.World_Extent_X;
            long extent_y = map.World_Extent_Y;
            if (center.X - radius < 0 || center.Y - radius < 0)
            {
                return false;
            }
            if (center.X + radius > extent_x || center.Y + radius > extent_y)
            {
                return false;
            }
            int sx_max = map.Size_X * I_Map.Sub_Per_Cell;
            int sy_max = map.Size_Y * I_Map.Sub_Per_Cell;
            int sx0 = (int)((center.X - radius) / sub);
            int sx1 = (int)((center.X + radius) / sub);
            int sy0 = (int)((center.Y - radius) / sub);
            int sy1 = (int)((center.Y + radius) / sub);
            if (sx1 >= sx_max)
            {
                sx1 = sx_max - 1;
            }
            if (sy1 >= sy_max)
            {
                sy1 = sy_max - 1;
            }
            for (int sy = sy0; sy <= sy1; sy = sy + 1)
            {
                for (int sx = sx0; sx <= sx1; sx = sx + 1)
                {
                    if ((int)map.Get_Pass_Level(sx, sy) <= (int)allowed)
                    {
                        continue;
                    }
                    if (Overlaps_Cell(sub, sx, sy, center, radius) == true)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// 移动解析——轴向分离：先试 X 再试 Y，各轴取允许的最大分量；不写回任何状态。
        /// 沿轴向逐段推进并检查全程，不能只看终点——终点可站但中途穿墙的位移必须截断。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="from">起点。</param>
        /// <param name="dx">期望的平面 X 位移（千分位定点）。</param>
        /// <param name="dy">期望的平面 Y 位移（千分位定点）。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="allowed">可通行的最高子格等级（walk = Pass_Free，fly = Block_Walk）。</param>
        /// <param name="out_dx">实际允许的 X 位移。</param>
        /// <param name="out_dy">实际允许的 Y 位移。</param>
        /// <returns>移动结果。</returns>
        public static KSM_Move_Result Resolve_Move(
            KSM_Map_Data map,
            KSM_Point from,
            long dx,
            long dy,
            long radius,
            Pass_Level allowed,
            out long out_dx,
            out long out_dy)
        {
            out_dx = 0;
            out_dy = 0;
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            long allowed_x = Sweep(map, from, dx, radius, allowed, true);
            KSM_Point after_x = new KSM_Point(from.X + allowed_x, from.Y, from.Z);
            long allowed_y = Sweep(map, after_x, dy, radius, allowed, false);
            out_dx = allowed_x;
            out_dy = allowed_y;
            if (allowed_x == dx && allowed_y == dy)
            {
                return KSM_Move_Result.Move_OK;
            }
            return KSM_Move_Result.Move_Blocked;
        }

        /// <summary>
        /// 沿单轴求出允许的最大位移——逐段推进检查全程，遇到第一个不可行点后在该段内二分细化。
        /// 步长按半径与半格取小者：圆心每次移动不超过该步长，采样圆才能覆盖整条扫掠路径。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="from">起点。</param>
        /// <param name="delta">期望位移（可负）。</param>
        /// <param name="radius">半径。</param>
        /// <param name="allowed">可通行的最高子格等级。</param>
        /// <param name="along_x">true 沿 X 轴，false 沿 Y 轴。</param>
        /// <returns>允许的位移（与输入同号）。</returns>
        private static long Sweep(KSM_Map_Data map, KSM_Point from, long delta, long radius, Pass_Level allowed, bool along_x)
        {
            if (delta == 0)
            {
                return 0;
            }
            long sign = 1;
            if (delta < 0)
            {
                sign = -1;
            }
            long magnitude = delta * sign;
            long step = radius;
            long step_cap = map.Cell_Size / I_Map.Sub_Per_Cell / 2;
            if (step > step_cap)
            {
                step = step_cap;
            }
            if (step < 1)
            {
                step = 1;
            }
            long reached = 0;
            while (reached < magnitude)
            {
                long next = reached + step;
                if (next > magnitude)
                {
                    next = magnitude;
                }
                if (Can_Stand(map, Offset(from, next * sign, along_x), radius, allowed) == true)
                {
                    reached = next;
                    continue;
                }
                long low = reached;
                long high = next;
                while (low < high)
                {
                    long mid = low + (high - low + 1) / 2;
                    if (Can_Stand(map, Offset(from, mid * sign, along_x), radius, allowed) == true)
                    {
                        low = mid;
                    }
                    else
                    {
                        high = mid - 1;
                    }
                }
                return low * sign;
            }
            return delta;
        }

        /// <summary>
        /// 按单轴偏移生成新点——另一轴与高度保持不变。
        /// </summary>
        /// <param name="from">起点。</param>
        /// <param name="offset">单轴偏移量。</param>
        /// <param name="along_x">true 偏移 X，false 偏移 Y。</param>
        /// <returns>偏移后的点。</returns>
        private static KSM_Point Offset(KSM_Point from, long offset, bool along_x)
        {
            if (along_x == true)
            {
                return new KSM_Point(from.X + offset, from.Y, from.Z);
            }
            return new KSM_Point(from.X, from.Y + offset, from.Z);
        }

        /// <summary>
        /// 圆与单格矩形的相交判定——圆心到矩形的最近点距离平方与半径平方比较。
        /// </summary>
        private static bool Overlaps_Cell(long cell, int gx, int gy, KSM_Point center, long radius)
        {
            long x0 = (long)gx * cell;
            long x1 = x0 + cell;
            long y0 = (long)gy * cell;
            long y1 = y0 + cell;
            long nearest_x = center.X;
            if (nearest_x < x0)
            {
                nearest_x = x0;
            }
            if (nearest_x > x1)
            {
                nearest_x = x1;
            }
            long nearest_y = center.Y;
            if (nearest_y < y0)
            {
                nearest_y = y0;
            }
            if (nearest_y > y1)
            {
                nearest_y = y1;
            }
            long dx = center.X - nearest_x;
            long dy = center.Y - nearest_y;
            long dist2 = dx * dx + dy * dy;
            long r2 = radius * radius;
            return dist2 <= r2;
        }

        /// <summary>
        /// 圆形区域在静态网格上是否可站（步行口径）——等价于 <see cref="Can_Stand(KSM_Map_Data, KSM_Point, long, Pass_Level)"/> 传 <c>Pass_Free</c>。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径（千分位定点，0 允许）。</param>
        /// <returns>可站返回 true。</returns>
        public static bool Can_Stand(KSM_Map_Data map, KSM_Point center, long radius)
        {
            return Can_Stand(map, center, radius, Pass_Level.Pass_Free);
        }

        /// <summary>
        /// 移动解析（步行口径）——等价于 <see cref="Resolve_Move(KSM_Map_Data, KSM_Point, long, long, long, Pass_Level, out long, out long)"/> 传 <c>Pass_Free</c>。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="from">起点。</param>
        /// <param name="dx">期望的平面 X 位移（千分位定点）。</param>
        /// <param name="dy">期望的平面 Y 位移（千分位定点）。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="out_dx">实际允许的 X 位移。</param>
        /// <param name="out_dy">实际允许的 Y 位移。</param>
        /// <returns>移动结果。</returns>
        public static KSM_Move_Result Resolve_Move(
            KSM_Map_Data map,
            KSM_Point from,
            long dx,
            long dy,
            long radius,
            out long out_dx,
            out long out_dy)
        {
            return Resolve_Move(map, from, dx, dy, radius, Pass_Level.Pass_Free, out out_dx, out out_dy);
        }
    }
}
