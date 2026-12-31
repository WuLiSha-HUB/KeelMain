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
        /// 静摩擦比例——最大静摩擦力 = 动摩擦力 × 1500 / 1000（1.5 倍 · 动静迟滞）。
        /// </summary>
        public const long Static_Mu_Ratio = 1500;
        /// <summary>
        /// 费米胶囊弹性系数——恢复系数 e（千分位）：碰后相对法向分离速度 = e × 碰前接近速度（200 = 20% 反弹）。
        /// 只用于费米 × 费米动量交换；墙侧不走本系数（被挡轴速度清零 · 恒 0）。
        /// </summary>
        public const long Fermi_Restitution = 200;
    }
}
