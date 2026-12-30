namespace Keel_Editor_Core
{
    /// <summary>
    /// 轨道相机参数——焦点（地面平面）+ 距离 + 偏航 + 俯仰 + 镜头裁剪距离。
    /// 一律千分位定点 int：长度为引擎单位（格 = 1 米）× 1000，角度为千分之一度；焦点坐标原点为世界原点（地图中心）。
    /// 镜头裁剪距离（<see cref="View_Distance"/>）为绝对距离——块可见距离，与相机距离无关（K150）。
    /// GUI 只做换算与相机驱动，钳制归本结构。
    /// </summary>
    public struct ED_Camera_State
    {
        /// <summary>
        /// 距离下限（5 米）。
        /// </summary>
        public const int Distance_Min = 5000;

        /// <summary>
        /// 距离上限（2000 米）——地图 1024 米，此值可俯瞰全图。
        /// </summary>
        public const int Distance_Max = 2000000;

        /// <summary>
        /// 俯仰下限（15 度）——过低穿地。
        /// </summary>
        public const int Pitch_Min = 15000;

        /// <summary>
        /// 俯仰上限（85 度）——过高翻顶。
        /// </summary>
        public const int Pitch_Max = 85000;

        /// <summary>
        /// 偏航一整圈（360 度）——偏航归一到 [0, Yaw_Full)。
        /// </summary>
        public const int Yaw_Full = 360000;

        /// <summary>
        /// 镜头裁剪距离下限（32 米）——至少覆盖一块。
        /// </summary>
        public const int View_Distance_Min = 32000;

        /// <summary>
        /// 镜头裁剪距离上限（2000 米）——与相机距离上界同量级，可俯瞰全图。
        /// </summary>
        public const int View_Distance_Max = 2000000;

        /// <summary>
        /// 镜头裁剪距离初值（500 米）——块可见距离（K150）。
        /// </summary>
        public const int View_Distance_Default = 500000;

        /// <summary>
        /// 焦点世界 X（引擎单位 × 1000，原点 = 世界原点）。
        /// </summary>
        public int Focus_X { get; set; }

        /// <summary>
        /// 焦点世界 Z（引擎单位 × 1000，原点 = 世界原点）。
        /// </summary>
        public int Focus_Y { get; set; }

        /// <summary>
        /// 相机到焦点的距离（引擎单位 × 1000）。
        /// </summary>
        public int Distance { get; set; }

        /// <summary>
        /// 镜头裁剪距离（引擎单位 × 1000）——块可见距离：离相机超过此值的块不渲染（K150）。
        /// 绝对距离，与相机距离无关；初值取 <see cref="View_Distance_Default"/>。
        /// </summary>
        public int View_Distance { get; set; }

        /// <summary>
        /// 偏航角（千分之一度，绕焦点，归一到 [0, 360 度)）。
        /// </summary>
        public int Yaw { get; set; }

        /// <summary>
        /// 俯仰角（千分之一度，相机高出地面的仰角）。
        /// </summary>
        public int Pitch { get; set; }

        /// <summary>
        /// 造初值——距离 500 米、俯仰 30 度、偏航 0 度，焦点取给定坐标（地图中心为世界原点，传 0, 0）。
        /// </summary>
        /// <param name="focus_x">焦点世界 X（引擎单位 × 1000）。</param>
        /// <param name="focus_y">焦点世界 Z（引擎单位 × 1000）。</param>
        /// <returns>初值相机状态。</returns>
        public static ED_Camera_State Create_Default(int focus_x, int focus_y)
        {
            ED_Camera_State state = new ED_Camera_State();
            state.Focus_X = focus_x;
            state.Focus_Y = focus_y;
            state.Distance = 500000;
            state.View_Distance = View_Distance_Default;
            state.Yaw = 0;
            state.Pitch = 30000;
            return state;
        }

        /// <summary>
        /// 参数钳制——距离 / 镜头裁剪距离与俯仰就地钳回范围，偏航归一到 [0, Yaw_Full)，焦点不钳。
        /// 出声由调用方做（返回 true 即发生过钳制）。
        /// </summary>
        /// <param name="state">相机状态（就地改写）。</param>
        /// <returns>发生了钳制返回 true。</returns>
        public static bool Clamp(ref ED_Camera_State state)
        {
            bool clamped = false;
            if (state.Distance < Distance_Min)
            {
                state.Distance = Distance_Min;
                clamped = true;
            }
            if (state.Distance > Distance_Max)
            {
                state.Distance = Distance_Max;
                clamped = true;
            }
            if (state.View_Distance < View_Distance_Min)
            {
                state.View_Distance = View_Distance_Min;
                clamped = true;
            }
            if (state.View_Distance > View_Distance_Max)
            {
                state.View_Distance = View_Distance_Max;
                clamped = true;
            }
            if (state.Pitch < Pitch_Min)
            {
                state.Pitch = Pitch_Min;
                clamped = true;
            }
            if (state.Pitch > Pitch_Max)
            {
                state.Pitch = Pitch_Max;
                clamped = true;
            }
            int yaw = state.Yaw % Yaw_Full;
            if (yaw < 0)
            {
                yaw = yaw + Yaw_Full;
            }
            if (yaw != state.Yaw)
            {
                state.Yaw = yaw;
                clamped = true;
            }
            return clamped;
        }
    }
}
