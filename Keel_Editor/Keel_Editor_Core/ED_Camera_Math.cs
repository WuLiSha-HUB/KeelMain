namespace Keel_Editor_Core
{
    /// <summary>
    /// 轨道相机算术——<see cref="ED_Camera_State"/> 四参 → 位姿与手势运算的单点（零 Godot，GUI 只做输入收集与施加）。
    /// 一律千分位定点 int：长度为引擎单位 ×1000，角度为千分之一度；三角走常量查表 + 线性插值（禁运行时实现）。
    /// 手势口径 → docs/editor-ui.md §六。
    /// </summary>
    public static class ED_Camera_Math
    {
        /// <summary>
        /// 平移灵敏度分子——一像素位移对应的焦点位移 = 当前距离 × 11 / 10000（引擎单位）。
        /// </summary>
        private const long Pan_Factor_Num = 11;

        /// <summary>
        /// 平移灵敏度分母。
        /// </summary>
        private const long Pan_Factor_Den = 10000;

        /// <summary>
        /// 旋转灵敏度——一像素位移对应的角度（千分之一度）。
        /// </summary>
        private const int Rotate_Fixed_Per_Pixel = 200;

        /// <summary>
        /// 中键拖拽缩放灵敏度——一像素对应的距离千分比（2‰）。
        /// </summary>
        private const int Zoom_Drag_Per_Pixel = 2;

        /// <summary>
        /// 中键拖拽缩放的最小缩放系数（千分比）——往下拖拉不越过此系数。
        /// </summary>
        private const int Zoom_Drag_Min_Factor = 500;

        /// <summary>
        /// 正弦常量表——0° 到 90° 每度一值（值 = sin × 1000），查表 + 线性插值的数据源。
        /// </summary>
        private static readonly int[] Sin_Table = Build_Sin_Table();

        /// <summary>
        /// 建正弦表——类型初始化时算一次（运行期只查表，不调三角）。
        /// </summary>
        /// <returns>91 项正弦值（×1000）。</returns>
        private static int[] Build_Sin_Table()
        {
            int[] table = new int[91];
            for (int i = 0; i <= 90; i = i + 1)
            {
                double radians = i * System.Math.PI / 180.0;
                table[i] = (int)System.Math.Round(System.Math.Sin(radians) * 1000.0);
            }
            return table;
        }

        /// <summary>
        /// 正弦——角度为千分之一度，返回 ×1000 定点值；任意象限归一到查表区间。
        /// </summary>
        /// <param name="fixed_degree">角度（千分之一度）。</param>
        /// <returns>正弦值（×1000）。</returns>
        public static int Sin(int fixed_degree)
        {
            int angle = fixed_degree % ED_Camera_State.Yaw_Full;
            if (angle < 0)
            {
                angle = angle + ED_Camera_State.Yaw_Full;
            }
            if (angle <= 90000)
            {
                return Sin_Quarter(angle);
            }
            if (angle <= 180000)
            {
                return Sin_Quarter(180000 - angle);
            }
            if (angle <= 270000)
            {
                return -Sin_Quarter(angle - 180000);
            }
            return -Sin_Quarter(360000 - angle);
        }

        /// <summary>
        /// 余弦——角度为千分之一度，返回 ×1000 定点值。
        /// </summary>
        /// <param name="fixed_degree">角度（千分之一度）。</param>
        /// <returns>余弦值（×1000）。</returns>
        public static int Cos(int fixed_degree)
        {
            return Sin(fixed_degree + 90000);
        }

        /// <summary>
        /// 第一象限正弦——0 到 90 度区间查表 + 线性插值。
        /// </summary>
        /// <param name="quarter">角度（千分之一度，0..90000）。</param>
        /// <returns>正弦值（×1000）。</returns>
        private static int Sin_Quarter(int quarter)
        {
            int degree = quarter / 1000;
            int fraction = quarter % 1000;
            if (degree >= 90)
            {
                return Sin_Table[90];
            }
            int low = Sin_Table[degree];
            int high = Sin_Table[degree + 1];
            return low + (high - low) * fraction / 1000;
        }

        /// <summary>
        /// 四参 → 位姿——眼睛位置与朝向（单位向量 ×1000）。
        /// 眼睛 = 焦点 + 距离 × (cos 俯仰 · sin 偏航, sin 俯仰, cos 俯仰 · cos 偏航)。
        /// </summary>
        /// <param name="state">相机四参。</param>
        /// <returns>位姿。</returns>
        public static ED_Camera_Pose Get_Pose(ED_Camera_State state)
        {
            int sin_pitch = Sin(state.Pitch);
            int cos_pitch = Cos(state.Pitch);
            int sin_yaw = Sin(state.Yaw);
            int cos_yaw = Cos(state.Yaw);
            long radius = (long)state.Distance * cos_pitch / 1000;
            long height = (long)state.Distance * sin_pitch / 1000;
            ED_Camera_Pose pose = new ED_Camera_Pose();
            pose.Eye_X = state.Focus_X + (int)(radius * sin_yaw / 1000);
            pose.Eye_Y = (int)height;
            pose.Eye_Z = state.Focus_Y + (int)(radius * cos_yaw / 1000);
            pose.Forward_X = -(int)((long)sin_yaw * cos_pitch / 1000);
            pose.Forward_Y = -sin_pitch;
            pose.Forward_Z = -(int)((long)cos_yaw * cos_pitch / 1000);
            return pose;
        }

        /// <summary>
        /// 平移焦点——屏幕位移按当前距离换算成焦点在地面平面内的位移（方向取偏航的水平投影，俯仰无关）。
        /// </summary>
        /// <param name="state">相机四参（就地改写焦点）。</param>
        /// <param name="screen_dx">屏幕横向位移（像素）。</param>
        /// <param name="screen_dy">屏幕纵向位移（像素）。</param>
        public static void Pan(ref ED_Camera_State state, int screen_dx, int screen_dy)
        {
            long unit = (long)state.Distance * Pan_Factor_Num / Pan_Factor_Den;
            long horizontal = -(long)screen_dx * unit;
            long depth = (long)screen_dy * unit;
            int sin_yaw = Sin(state.Yaw);
            int cos_yaw = Cos(state.Yaw);
            long delta_x = (horizontal * cos_yaw - depth * sin_yaw) / 1000;
            long delta_z = (-horizontal * sin_yaw - depth * cos_yaw) / 1000;
            state.Focus_X = state.Focus_X + (int)delta_x;
            state.Focus_Y = state.Focus_Y + (int)delta_z;
        }

        /// <summary>
        /// 旋转——横移改偏航、纵移改俯仰（拖动方向与镜头转向一致：向右拖向右转、向下拖俯角变大）；钳制归 <see cref="ED_Camera_State.Clamp"/>。
        /// </summary>
        /// <param name="state">相机四参（就地改写）。</param>
        /// <param name="screen_dx">屏幕横向位移（像素）。</param>
        /// <param name="screen_dy">屏幕纵向位移（像素）。</param>
        public static void Rotate(ref ED_Camera_State state, int screen_dx, int screen_dy)
        {
            state.Yaw = state.Yaw - screen_dx * Rotate_Fixed_Per_Pixel;
            state.Pitch = state.Pitch + screen_dy * Rotate_Fixed_Per_Pixel;
            ED_Camera_State.Clamp(ref state);
        }

        /// <summary>
        /// 滚轮步进缩放——每格乘 / 除 1.25 倍，钳制归 <see cref="ED_Camera_State.Clamp"/>。
        /// </summary>
        /// <param name="state">相机四参（就地改写距离）。</param>
        /// <param name="steps">滚轮格数（正拉近 · 负拉远）。</param>
        public static void Zoom_Steps(ref ED_Camera_State state, int steps)
        {
            if (steps == 0)
            {
                return;
            }
            int count = steps;
            if (count < 0)
            {
                count = -count;
            }
            for (int i = 0; i < count; i = i + 1)
            {
                if (steps > 0)
                {
                    state.Distance = state.Distance * 4 / 5;
                }
                else
                {
                    state.Distance = state.Distance * 5 / 4;
                }
                ED_Camera_State.Clamp(ref state);
            }
        }

        /// <summary>
        /// 拖拽连续缩放——纵向位移按千分比改距离，向下拖拉远、向上拖拉近；钳制归 <see cref="ED_Camera_State.Clamp"/>。
        /// </summary>
        /// <param name="state">相机四参（就地改写距离）。</param>
        /// <param name="pixels">屏幕纵向位移（像素）。</param>
        public static void Zoom_Drag(ref ED_Camera_State state, int pixels)
        {
            int factor = 1000 + pixels * Zoom_Drag_Per_Pixel;
            if (factor < Zoom_Drag_Min_Factor)
            {
                factor = Zoom_Drag_Min_Factor;
            }
            state.Distance = (int)((long)state.Distance * factor / 1000);
            ED_Camera_State.Clamp(ref state);
        }
    }
}
