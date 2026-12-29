namespace Keel_Main
{
    /// <summary>
    /// 寻路 clearance 距离场——子格级「离最近阻挡子格的距离」（1/10 子格单位 · 0 = 阻挡）。
    /// 派生量：由地图通行等级一次算出，供寻路采样点的可站快判（O(1)）使用；不进块、不进快照。
    /// </summary>
    internal sealed class KSM_Clearance_Field
    {
        /// <summary>
        /// 子格边长（千分位定点）。
        /// </summary>
        public int Sub_Size;

        /// <summary>
        /// 子格列数。
        /// </summary>
        public int Sub_X;

        /// <summary>
        /// 子格行数。
        /// </summary>
        public int Sub_Y;

        /// <summary>
        /// 世界宽度（千分位定点）。
        /// </summary>
        public long Extent_X;

        /// <summary>
        /// 世界高度（千分位定点）。
        /// </summary>
        public long Extent_Y;

        /// <summary>
        /// 距离场——下标 = 行主序子格下标；值 = 到最近阻挡子格的 chamfer 距离（1/10 子格单位 · 10 = 一个子格）。
        /// </summary>
        public ushort[] Dist = System.Array.Empty<ushort>();
    }
}
