namespace Keel_Main
{
    /// <summary>
    /// 3D 动量驱动移动的内核常量——硬编码，不外露模板（2026-12-28 定案）。
    /// </summary>
    public static class K3D_Move_Constants
    {
        /// <summary>
        /// 重力加速度——10 格/秒²（= 1000000 千分位/秒²）。
        /// </summary>
        public const long Gravity = 1000000;

        /// <summary>
        /// 落地容差——5 世界单位（= 5000 千分位）。
        /// </summary>
        public const long Ground_Touch_Tolerance = 5000;
    }
}
