using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 左键处理器基类——一个模式一份左键行为组（口径 → docs/editor-ui.md §六）。
    /// 由 <see cref="EDG_View_Input_Router"/> 按 Input_Key 取用；相机手势全模式常开（归 EDG_Camera_Orbit），不在本域。
    /// </summary>
    public abstract class EDG_View_Input_Handler
    {
        /// <summary>
        /// 左键按下。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public abstract void On_Left_Press(Vector2 screen, ulong now_msec);

        /// <summary>
        /// 左键抬起。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public abstract void On_Left_Release(Vector2 screen, ulong now_msec);

        /// <summary>
        /// 鼠标移动——悬停预选与拉框随动。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        public abstract void On_Mouse_Move(Vector2 screen);

        /// <summary>
        /// 每帧推进——受控时刻入口（长按转框选的计时在帧推进里判）。
        /// </summary>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public abstract void On_Tick(ulong now_msec);

        /// <summary>
        /// 失活——切模式被替换时调用：清按下 / 拉框等中间态。
        /// </summary>
        public abstract void On_Deactivate();

        /// <summary>
        /// 是否处于拉框态——冒烟读它。
        /// </summary>
        /// <returns>拉框中返回 true。</returns>
        public abstract bool Get_Box_Dragging();

        /// <summary>
        /// 按下点是否落在已选中点击盒上——长按门禁态，冒烟读它。
        /// </summary>
        /// <returns>门禁成立返回 true。</returns>
        public abstract bool Get_Box_Blocked();
    }
}
