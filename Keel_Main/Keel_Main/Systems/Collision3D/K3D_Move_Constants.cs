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

        /// <summary>
        /// 路径点上限——路径块每槽可容纳的点数（3 点固定 · 移位消费）。
        /// </summary>
        public const int Path_Max_Points = 3;

        /// <summary>
        /// 静摩擦比例——最大静摩擦力 = 动摩擦力 × 1500 / 1000（1.5 倍 · 动静迟滞）。
        /// </summary>
        public const long Static_Mu_Ratio = 1500;
    }
}
