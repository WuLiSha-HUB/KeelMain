namespace Keel_Godot
{
    /// <summary>
    /// 越肩跟随相机参数——偏航 / 俯仰 + 焦点高度 / 距离 / 右肩偏移。
    /// 一律千分位定点 int：长度为引擎单位 ×1000，角度为千分之一度（俯仰负 = 相机高于焦点俯视）。
    /// 消费方只做输入收集与施加，钳制归本结构。
    /// </summary>
    public struct KGV_Camera_Follow_State
    {
        /// <summary>
        /// 俯仰下限（−0.55 弧度 ≈ −31.513 度）——再低穿地。
        /// </summary>
        public const int Pitch_Min = -31513;

        /// <summary>
        /// 俯仰上限（0.25 弧度 ≈ 14.324 度）——再高翻顶。
        /// </summary>
        public const int Pitch_Max = 14324;

        /// <summary>
        /// 鼠标水平灵敏度——一像素位移对应的偏航变化（千分之一度 · 0.008 弧度 / 像素）。
        /// </summary>
        public const int Yaw_Sensitivity = 458;

        /// <summary>
        /// 鼠标垂直灵敏度——一像素位移对应的俯仰变化（千分之一度 · 0.004 弧度 / 像素）。
        /// </summary>
        public const int Pitch_Sensitivity = 229;

        /// <summary>
        /// 偏航一整圈（360 度）——偏航归一到 [0, Yaw_Full)。
        /// </summary>
        public const int Yaw_Full = 360000;

        /// <summary>
        /// 偏航角（千分之一度，绕目标竖轴，归一到 [0, 360 度)）。
        /// </summary>
        public int Yaw { get; set; }

        /// <summary>
        /// 俯仰角（千分之一度，负 = 相机高于焦点俯视）。
        /// </summary>
        public int Pitch { get; set; }

        /// <summary>
        /// 焦点高度（引擎单位 ×1000）——焦点 = 目标位置 + 该高度。
        /// </summary>
        public int Target_Height { get; set; }

        /// <summary>
        /// 相机到焦点的距离（引擎单位 ×1000）。
        /// </summary>
        public int Distance { get; set; }

        /// <summary>
        /// 右肩横向偏移（引擎单位 ×1000）——相机沿目标右向偏移，让焦点不挡画面中心。
        /// </summary>
        public int Shoulder_Offset { get; set; }

        /// <summary>
        /// 造初值——焦点高 1.8 米、距离 4.8 米、右肩偏移 0.9 米、偏航 0、俯仰 −0.04 弧度（−2.292 度）。
        /// </summary>
        /// <returns>初值相机状态。</returns>
        public static KGV_Camera_Follow_State Create_Default()
        {
            KGV_Camera_Follow_State state = new KGV_Camera_Follow_State();
            state.Yaw = 0;
            state.Pitch = -2292;
            state.Target_Height = 1800;
            state.Distance = 4800;
            state.Shoulder_Offset = 900;
            return state;
        }

        /// <summary>
        /// 参数钳制——俯仰就地钳回范围，偏航归一到 [0, Yaw_Full)，其余不钳。
        /// 出声由调用方做（返回 true 即发生过钳制）。
        /// </summary>
        /// <param name="state">相机状态（就地改写）。</param>
        /// <returns>发生了钳制返回 true。</returns>
        public static bool Clamp(ref KGV_Camera_Follow_State state)
        {
            bool clamped = false;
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
