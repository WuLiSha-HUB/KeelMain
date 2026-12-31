using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 越肩跟随相机呈现——状态 + 目标位置落到 Camera3D 位姿。
    /// 只做「状态 + 目标 → 引擎对象」的换算；手势组织（什么输入调哪个原语）归宿主。
    /// </summary>
    public static class KGV_Camera_Follow_View
    {
        /// <summary>
        /// 状态 + 目标位置 → Camera3D 位姿——眼睛与焦点由千分位定点换算成引擎单位（米），相机看向焦点。
        /// </summary>
        /// <param name="camera">目标相机。</param>
        /// <param name="state">相机状态。</param>
        /// <param name="target_x">目标 Keel X（千分位定点）。</param>
        /// <param name="target_y">目标 Keel Y（千分位定点）。</param>
        /// <param name="target_z">目标 Keel Z 高度（千分位定点）。</param>
        public static void Apply_Pose(Camera3D camera, KGV_Camera_Follow_State state, int target_x, int target_y, int target_z)
        {
            KGV_Camera_Pose pose = KGV_Camera_Follow_Math.Get_Pose(state, target_x, target_y, target_z);
            camera.Position = new Vector3(pose.Eye_X / 1000.0f, pose.Eye_Y / 1000.0f, pose.Eye_Z / 1000.0f);
            Vector3 focus = new Vector3(target_x / 1000.0f, (target_z + state.Target_Height) / 1000.0f, target_y / 1000.0f);
            camera.LookAt(focus, Vector3.Up);
        }
    }
}
