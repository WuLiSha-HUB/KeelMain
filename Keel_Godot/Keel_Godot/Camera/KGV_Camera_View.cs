using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 镜头呈现——相机四参落到 Camera3D 位姿、镜头裁剪距离落到节点可见距离（`GeometryInstance3D.VisibilityRangeEnd`）。
    /// 只做「四参 → 引擎对象」的换算；手势组织（什么输入调哪个原语）归宿主。
    /// </summary>
    public static class KGV_Camera_View
    {
        /// <summary>
        /// 四参 → Camera3D 位姿——眼睛与焦点由千分位定点换算成引擎单位（米），相机看向焦点。
        /// </summary>
        /// <param name="camera">目标相机。</param>
        /// <param name="state">相机四参。</param>
        public static void Apply_Pose(Camera3D camera, KGV_Camera_State state)
        {
            KGV_Camera_Pose pose = KGV_Camera_Math.Get_Pose(state);
            camera.Position = new Vector3(pose.Eye_X / 1000.0f, pose.Eye_Y / 1000.0f, pose.Eye_Z / 1000.0f);
            Vector3 focus = new Vector3(state.Focus_X / 1000.0f, 0.0f, state.Focus_Y / 1000.0f);
            camera.LookAt(focus, Vector3.Up);
        }

        /// <summary>
        /// 镜头裁剪距离 → 节点可见距离（`GeometryInstance3D.VisibilityRangeEnd`）——0 = 关（range check 不生效）。
        /// 视锥剔除由引擎按节点 AABB 自动做，本方法只管距离。
        /// </summary>
        /// <param name="node">块节点。</param>
        /// <param name="view_distance">镜头裁剪距离（千分位定点 · 引擎单位 × 1000）。</param>
        public static void Apply_View_Range(GeometryInstance3D node, int view_distance)
        {
            node.VisibilityRangeEnd = view_distance / 1000.0f;
        }
    }
}
