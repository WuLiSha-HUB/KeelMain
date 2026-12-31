namespace Keel_Godot
{
    /// <summary>
    /// 越肩跟随相机算术——<see cref="KGV_Camera_Follow_State"/> 到目标位置 → 位姿与手势运算原语的单点（零引擎对象）。
    /// 一律千分位定点 int：长度为引擎单位 ×1000，角度为千分之一度；三角走 <see cref="KGV_Camera_Math"/> 查表。
    /// 目标坐标为 Keel 坐标（X / Y 平面 + Z 高度）；位姿输出为引擎轴（Y 竖直）。
    /// 手势口径（什么输入调哪个原语）归宿主。
    /// </summary>
    public static class KGV_Camera_Follow_Math
    {
        /// <summary>
        /// 旋转——鼠标位移改偏航与俯仰（向右拖向右转 · 向下拖俯角变小），俯仰钳制归 <see cref="KGV_Camera_Follow_State.Clamp"/>。
        /// </summary>
        /// <param name="state">相机状态（就地改写）。</param>
        /// <param name="screen_dx">屏幕横向位移（像素）。</param>
        /// <param name="screen_dy">屏幕纵向位移（像素）。</param>
        public static void Rotate(ref KGV_Camera_Follow_State state, int screen_dx, int screen_dy)
        {
            state.Yaw = state.Yaw - screen_dx * KGV_Camera_Follow_State.Yaw_Sensitivity;
            state.Pitch = state.Pitch - screen_dy * KGV_Camera_Follow_State.Pitch_Sensitivity;
            KGV_Camera_Follow_State.Clamp(ref state);
        }

        /// <summary>
        /// 状态 + 目标位置 → 位姿——焦点 = 目标 + 焦点高度；相机绕焦点按偏航与俯仰摆到距离处并加右肩偏移；
        /// 朝向 = 焦点 − 眼睛 的单位向量。
        /// </summary>
        /// <param name="state">相机状态。</param>
        /// <param name="target_x">目标 Keel X（千分位定点）。</param>
        /// <param name="target_y">目标 Keel Y（千分位定点）。</param>
        /// <param name="target_z">目标 Keel Z 高度（千分位定点）。</param>
        /// <returns>位姿（引擎轴 ×1000）。</returns>
        public static KGV_Camera_Pose Get_Pose(KGV_Camera_Follow_State state, int target_x, int target_y, int target_z)
        {
            int focus_x = target_x;
            int focus_y = target_z + state.Target_Height;
            int focus_z = target_y;
            int cos_pitch = KGV_Camera_Math.Cos(state.Pitch);
            int sin_pitch = KGV_Camera_Math.Sin(state.Pitch);
            long horizontal = (long)state.Distance * cos_pitch / 1000;
            long vertical = -((long)state.Distance * sin_pitch / 1000);
            long offset_x = -horizontal;
            long offset_z = state.Shoulder_Offset;
            int cos_yaw = KGV_Camera_Math.Cos(state.Yaw);
            int sin_yaw = KGV_Camera_Math.Sin(state.Yaw);
            long rotated_x = (offset_x * cos_yaw + offset_z * sin_yaw) / 1000;
            long rotated_z = (-offset_x * sin_yaw + offset_z * cos_yaw) / 1000;
            KGV_Camera_Pose pose = new KGV_Camera_Pose();
            pose.Eye_X = focus_x + (int)rotated_x;
            pose.Eye_Y = focus_y + (int)vertical;
            pose.Eye_Z = focus_z + (int)rotated_z;
            long dx = (long)focus_x - pose.Eye_X;
            long dy = (long)focus_y - pose.Eye_Y;
            long dz = (long)focus_z - pose.Eye_Z;
            double length = System.Math.Sqrt((double)dx * dx + (double)dy * dy + (double)dz * dz);
            if (length <= 0.0)
            {
                pose.Forward_X = 0;
                pose.Forward_Y = -1000;
                pose.Forward_Z = 0;
                return pose;
            }
            pose.Forward_X = (int)System.Math.Round(dx / length * 1000.0);
            pose.Forward_Y = (int)System.Math.Round(dy / length * 1000.0);
            pose.Forward_Z = (int)System.Math.Round(dz / length * 1000.0);
            return pose;
        }

        /// <summary>
        /// 相机水平基——把朝向投影到地面并归一（单位向量 ×1000 · 引擎轴 X / Z）；右向 = 前向绕 Y 转 90 度。
        /// </summary>
        /// <param name="state">相机状态。</param>
        /// <param name="forward_x">水平前向 X（千分位）。</param>
        /// <param name="forward_z">水平前向 Z（千分位）。</param>
        /// <param name="right_x">水平右向 X（千分位）。</param>
        /// <param name="right_z">水平右向 Z（千分位）。</param>
        public static void Get_Ground_Axis(KGV_Camera_Follow_State state, out int forward_x, out int forward_z, out int right_x, out int right_z)
        {
            KGV_Camera_Pose pose = Get_Pose(state, 0, 0, 0);
            double length = System.Math.Sqrt((double)pose.Forward_X * pose.Forward_X + (double)pose.Forward_Z * pose.Forward_Z);
            if (length <= 0.0)
            {
                forward_x = 0;
                forward_z = -1000;
                right_x = 1000;
                right_z = 0;
                return;
            }
            forward_x = (int)System.Math.Round(pose.Forward_X / length * 1000.0);
            forward_z = (int)System.Math.Round(pose.Forward_Z / length * 1000.0);
            right_x = -forward_z;
            right_z = forward_x;
        }
    }
}
