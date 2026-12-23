using System;

namespace Keel_Main
{
    /// <summary>
    /// 3D 胶囊——两同径球的派生几何（半径 R 的球沿 A→B 的扫掠体）。
    /// 轴向由两端点给出、不存方位角；A 与 B 重合即退化为球（按点处理）。
    /// </summary>
    public readonly struct K3D_Capsule
    {
        /// <summary>
        /// 端点 A 球心。
        /// </summary>
        public K3D_Point A
        {
            get;
        }

        /// <summary>
        /// 端点 B 球心。
        /// </summary>
        public K3D_Point B
        {
            get;
        }

        /// <summary>
        /// 胶囊半径（千分位定点，须 ≥ 0）。
        /// </summary>
        public long Radius
        {
            get;
        }

        /// <summary>
        /// 构造胶囊。
        /// </summary>
        /// <param name="a">端点 A 球心。</param>
        /// <param name="b">端点 B 球心。</param>
        /// <param name="radius">半径（千分位定点；负值即抛异常）。</param>
        public K3D_Capsule(K3D_Point a, K3D_Point b, long radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            A = a;
            B = b;
            Radius = radius;
        }
    }
}
