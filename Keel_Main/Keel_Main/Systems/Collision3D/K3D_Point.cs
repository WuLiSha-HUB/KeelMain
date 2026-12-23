namespace Keel_Main
{
    /// <summary>
    /// 3D 定点坐标——X / Y / Z 三轴，千分位定点（缩放因子 1000）。
    /// 值语义（readonly struct），只承载几何坐标，不带运算。
    /// </summary>
    public readonly struct K3D_Point
    {
        /// <summary>
        /// X 轴坐标（千分位定点）。
        /// </summary>
        public long X
        {
            get;
        }

        /// <summary>
        /// Y 轴坐标（千分位定点）。
        /// </summary>
        public long Y
        {
            get;
        }

        /// <summary>
        /// Z 轴坐标（千分位定点）。
        /// </summary>
        public long Z
        {
            get;
        }

        /// <summary>
        /// 构造 3D 定点坐标。
        /// </summary>
        /// <param name="x">X 轴坐标（千分位定点）。</param>
        /// <param name="y">Y 轴坐标（千分位定点）。</param>
        /// <param name="z">Z 轴坐标（千分位定点）。</param>
        public K3D_Point(long x, long y, long z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}
