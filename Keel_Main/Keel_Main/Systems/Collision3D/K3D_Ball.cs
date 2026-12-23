using System;

namespace Keel_Main
{
    /// <summary>
    /// 3D 球——判定形状的唯一基元（球心 + 半径，千分位定点）。
    /// </summary>
    public readonly struct K3D_Ball
    {
        /// <summary>
        /// 球心（世界或局部坐标，随用途）。
        /// </summary>
        public K3D_Point Center
        {
            get;
        }

        /// <summary>
        /// 半径（千分位定点，须 ≥ 0）。
        /// </summary>
        public long Radius
        {
            get;
        }

        /// <summary>
        /// 构造球。
        /// </summary>
        /// <param name="center">球心坐标。</param>
        /// <param name="radius">半径（千分位定点；负值即抛异常）。</param>
        public K3D_Ball(K3D_Point center, long radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            Center = center;
            Radius = radius;
        }
    }
}
