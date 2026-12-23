using System;

namespace Keel_Main
{
    /// <summary>
    /// 3D 形状窄相位查询——纯静态几何：球 × 球 · 球 × 胶囊 · 胶囊 × 胶囊。
    /// 全程定点整数（千分位），不用浮点、不开方：相交判据 = 距离平方与半径和平方比较（相切算相交）。
    /// 胶囊几何 = 半径 R 的球沿两端点连线的扫掠体；两端点重合按球（点）处理。
    /// 中间量一律走 Int128、舍入一律截断（向零）；坐标量级建议 ≤ 10⁶ 单位（千分位定点 ≤ 10⁹）。
    /// </summary>
    public static class K3D_Query
    {
        /// <summary>
        /// 线段最近点参数刻度——端点参数以百万分之一为单位（内部定点口径）。
        /// </summary>
        private const long Param_Scale = 1000000;

        /// <summary>
        /// 球 × 球——球心距平方 ≤ (r1 + r2)²（相切算相交）。
        /// </summary>
        /// <param name="a">球 A。</param>
        /// <param name="b">球 B。</param>
        /// <returns>相交返回 true。</returns>
        public static bool Overlaps_Ball_Ball(K3D_Ball a, K3D_Ball b)
        {
            Int128 reach = (Int128)a.Radius + b.Radius;
            return Overlaps_Point_Point(a.Center, b.Center, reach);
        }

        /// <summary>
        /// 球 × 胶囊——球心到胶囊轴线段最近点距离平方 ≤ (r_球 + r_胶囊)²。
        /// </summary>
        /// <param name="ball">球。</param>
        /// <param name="capsule">胶囊。</param>
        /// <returns>相交返回 true。</returns>
        public static bool Overlaps_Ball_Capsule(K3D_Ball ball, K3D_Capsule capsule)
        {
            Int128 reach = (Int128)ball.Radius + capsule.Radius;
            return Overlaps_Point_Segment(ball.Center, capsule.A, capsule.B, reach);
        }

        /// <summary>
        /// 胶囊 × 胶囊——两轴线段最近距离平方 ≤ (r1 + r2)²。
        /// </summary>
        /// <param name="a">胶囊 A。</param>
        /// <param name="b">胶囊 B。</param>
        /// <returns>相交返回 true。</returns>
        public static bool Overlaps_Capsule_Capsule(K3D_Capsule a, K3D_Capsule b)
        {
            Int128 reach = (Int128)a.Radius + b.Radius;
            return Overlaps_Segment_Segment(a.A, a.B, b.A, b.B, reach);
        }

        /// <summary>
        /// 点 × 点——距离平方 ≤ reach²。
        /// </summary>
        /// <param name="a">点 A。</param>
        /// <param name="b">点 B。</param>
        /// <param name="reach">命中半径和（千分位定点）。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Overlaps_Point_Point(K3D_Point a, K3D_Point b, Int128 reach)
        {
            long dx = a.X - b.X;
            long dy = a.Y - b.Y;
            long dz = a.Z - b.Z;
            Int128 dist2 = (Int128)dx * dx + (Int128)dy * dy + (Int128)dz * dz;
            return dist2 <= reach * reach;
        }

        /// <summary>
        /// 点 × 线段——点到线段最近点的距离平方 ≤ reach²；退化线段（两端点重合）按点处理。
        /// 投影参数 t 被钳制在 [0, |v|²] 两端，段内用精确整数判据 (|w|² − reach²)·|v|² ≤ (w·v)²。
        /// </summary>
        /// <param name="p">点。</param>
        /// <param name="a">线段起点。</param>
        /// <param name="b">线段终点。</param>
        /// <param name="reach">命中半径和。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Overlaps_Point_Segment(K3D_Point p, K3D_Point a, K3D_Point b, Int128 reach)
        {
            long vx = b.X - a.X;
            long vy = b.Y - a.Y;
            long vz = b.Z - a.Z;
            Int128 vv = (Int128)vx * vx + (Int128)vy * vy + (Int128)vz * vz;
            long wx = p.X - a.X;
            long wy = p.Y - a.Y;
            long wz = p.Z - a.Z;
            Int128 ww = (Int128)wx * wx + (Int128)wy * wy + (Int128)wz * wz;
            Int128 rr = reach * reach;
            if (ww <= rr)
            {
                return true;
            }
            if (vv == 0)
            {
                return false;
            }
            Int128 wv = (Int128)wx * vx + (Int128)wy * vy + (Int128)wz * vz;
            if (wv <= 0)
            {
                return false;
            }
            if (wv >= vv)
            {
                long ux = p.X - b.X;
                long uy = p.Y - b.Y;
                long uz = p.Z - b.Z;
                Int128 uu = (Int128)ux * ux + (Int128)uy * uy + (Int128)uz * uz;
                return uu <= rr;
            }
            return (ww - rr) * vv <= wv * wv;
        }

        /// <summary>
        /// 线段 × 线段——两线段最近距离平方 ≤ reach²。
        /// 最近点参数以定点（百万分之一）求取后比较两最近点距离平方；退化线段按点处理。
        /// </summary>
        /// <param name="p1">线段 1 起点。</param>
        /// <param name="q1">线段 1 终点。</param>
        /// <param name="p2">线段 2 起点。</param>
        /// <param name="q2">线段 2 终点。</param>
        /// <param name="reach">命中半径和。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Overlaps_Segment_Segment(K3D_Point p1, K3D_Point q1, K3D_Point p2, K3D_Point q2, Int128 reach)
        {
            long d1x = q1.X - p1.X;
            long d1y = q1.Y - p1.Y;
            long d1z = q1.Z - p1.Z;
            long d2x = q2.X - p2.X;
            long d2y = q2.Y - p2.Y;
            long d2z = q2.Z - p2.Z;
            long rx = p1.X - p2.X;
            long ry = p1.Y - p2.Y;
            long rz = p1.Z - p2.Z;
            Int128 a = (Int128)d1x * d1x + (Int128)d1y * d1y + (Int128)d1z * d1z;
            Int128 e = (Int128)d2x * d2x + (Int128)d2y * d2y + (Int128)d2z * d2z;
            if (a == 0 && e == 0)
            {
                return Overlaps_Point_Point(p1, p2, reach);
            }
            if (a == 0)
            {
                return Overlaps_Point_Segment(p1, p2, q2, reach);
            }
            if (e == 0)
            {
                return Overlaps_Point_Segment(p2, p1, q1, reach);
            }
            Int128 f = (Int128)d2x * rx + (Int128)d2y * ry + (Int128)d2z * rz;
            Int128 c = (Int128)d1x * rx + (Int128)d1y * ry + (Int128)d1z * rz;
            Int128 b = (Int128)d1x * d2x + (Int128)d1y * d2y + (Int128)d1z * d2z;
            Int128 denom = a * e - b * b;
            long s_q = 0;
            if (denom > 0)
            {
                s_q = Clamp_Ratio(b * f - c * e, denom, Param_Scale);
            }
            long t_q = Clamp_Ratio(b * s_q + f * Param_Scale, e * Param_Scale, Param_Scale);
            if (t_q == 0)
            {
                s_q = Clamp_Ratio(-c, a, Param_Scale);
            }
            else if (t_q == Param_Scale)
            {
                s_q = Clamp_Ratio(b - c, a, Param_Scale);
            }
            K3D_Point c1 = new K3D_Point(
                p1.X + (long)((Int128)d1x * s_q / Param_Scale),
                p1.Y + (long)((Int128)d1y * s_q / Param_Scale),
                p1.Z + (long)((Int128)d1z * s_q / Param_Scale));
            K3D_Point c2 = new K3D_Point(
                p2.X + (long)((Int128)d2x * t_q / Param_Scale),
                p2.Y + (long)((Int128)d2y * t_q / Param_Scale),
                p2.Z + (long)((Int128)d2z * t_q / Param_Scale));
            return Overlaps_Point_Point(c1, c2, reach);
        }

        /// <summary>
        /// 比值比例化并钳制到 [0, scale]——计算 clamp(num / den × scale)；den 须为正。
        /// </summary>
        /// <param name="num">分子（可为负）。</param>
        /// <param name="den">分母（须为正）。</param>
        /// <param name="scale">目标刻度。</param>
        /// <returns>钳制后的定点值（0..scale）。</returns>
        private static long Clamp_Ratio(Int128 num, Int128 den, long scale)
        {
            if (num <= 0)
            {
                return 0;
            }
            if (num >= den)
            {
                return scale;
            }
            return (long)(num * scale / den);
        }
    }
}
