namespace Keel_SpaceMap
{
    /// <summary>
    /// 空间点——X / Y 为平面坐标，Z 为高度；三个分量都是千分位定点整数（后三位为小数）。
    /// 轴系与引擎无关：逻辑层一律 X-Y 平面、Z 高度，引擎侧的轴换算只在外观层做。
    /// </summary>
    public readonly struct KSM_Point
    {
        /// <summary>
        /// 平面 X 坐标（千分位定点）。
        /// </summary>
        public long X
        {
            get;
        }

        /// <summary>
        /// 平面 Y 坐标（千分位定点）。
        /// </summary>
        public long Y
        {
            get;
        }

        /// <summary>
        /// 高度 Z（千分位定点）。
        /// </summary>
        public long Z
        {
            get;
        }

        /// <summary>
        /// 原点。
        /// </summary>
        public static KSM_Point Zero
        {
            get
            {
                return new KSM_Point(0, 0, 0);
            }
        }

        /// <summary>
        /// 构造空间点。
        /// </summary>
        /// <param name="x">平面 X 坐标（千分位定点）。</param>
        /// <param name="y">平面 Y 坐标（千分位定点）。</param>
        /// <param name="z">高度 Z（千分位定点）。</param>
        public KSM_Point(long x, long y, long z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}
