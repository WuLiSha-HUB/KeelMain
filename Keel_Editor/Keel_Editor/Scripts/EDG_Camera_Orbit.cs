using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 轨道相机——四参（焦点 / 距离 / 偏航 / 俯仰）住 <see cref="ED_Camera_State"/>，本类只做输入收集与位姿施加；
    /// 位姿换算与手势算术归 <see cref="ED_Camera_Math"/>（Core，零 Godot）。
    /// 手势：右键拖拽平移焦点（地面平面内）· 中键拖拽连续缩放 · 滚轮步进缩放（1.25 倍 / 格）· Ctrl + 右键拖拽旋转偏航与俯仰。
    /// 节点树由 Main.tscn 声明，脚本挂在 EDG_World_Camera 节点上。
    /// </summary>
    public partial class EDG_Camera_Orbit : Camera3D
    {
        /// <summary>
        /// 相机四参状态——定点 int；一切手势只改这里，再整体换算成相机位姿。
        /// </summary>
        private ED_Camera_State _state;

        /// <summary>
        /// 是否处于拖拽中（右键平移 / 旋转 · 中键缩放）。
        /// </summary>
        private bool _dragging;

        /// <summary>
        /// 本次拖拽的按键——松手时按它配对结束。
        /// </summary>
        private MouseButton _drag_button = MouseButton.None;

        /// <summary>
        /// 按下时是否按住 Ctrl——旋转还是平移在按下那一刻定死，拖拽中途不切换。
        /// </summary>
        private bool _drag_ctrl;

        /// <summary>
        /// 进入场景树——相机初值（距离 500 米 · 俯仰 30 度 · 偏航 0 度 · 焦点取地图中心即世界原点）并施加位姿。
        /// </summary>
        public override void _Ready()
        {
            _state = ED_Camera_State.Create_Default(0, 0);
            Apply_State();
        }

        /// <summary>
        /// 读当前相机四参。
        /// </summary>
        /// <returns>相机状态。</returns>
        public ED_Camera_State Get_State()
        {
            return _state;
        }

        /// <summary>
        /// 写入相机四参——先钳制再施加位姿。
        /// </summary>
        /// <param name="state">相机状态。</param>
        public void Set_State(ED_Camera_State state)
        {
            _state = state;
            ED_Camera_State.Clamp(ref _state);
            Apply_State();
        }

        /// <summary>
        /// 相机当前世界位置——冒烟与拾取射线用（判据要能读数）。
        /// </summary>
        /// <returns>相机位置。</returns>
        public Vector3 Get_Camera_Position()
        {
            return Position;
        }

        /// <summary>
        /// 右键拖拽平移焦点——屏幕位移按当前距离换算成焦点在地面平面内的位移（方向取相机本地横纵轴的水平投影）。
        /// </summary>
        /// <param name="relative">鼠标相对位移（像素）。</param>
        public void Pan_By_Screen(Vector2 relative)
        {
            ED_Camera_Math.Pan(ref _state, (int)relative.X, (int)relative.Y);
            Apply_State();
        }

        /// <summary>
        /// Ctrl + 右键拖拽旋转——横移改偏航、纵移改俯仰（拖动方向与镜头转向一致）；钳制在 <see cref="ED_Camera_State.Clamp"/> 里。
        /// </summary>
        /// <param name="relative">鼠标相对位移（像素）。</param>
        public void Rotate_By_Screen(Vector2 relative)
        {
            ED_Camera_Math.Rotate(ref _state, (int)relative.X, (int)relative.Y);
            Apply_State();
        }

        /// <summary>
        /// 滚轮步进缩放——正数拉近、负数拉远，每格乘除 1.25 倍。
        /// </summary>
        /// <param name="steps">滚轮格数（正拉近 · 负拉远）。</param>
        public void Zoom_By_Wheel(int steps)
        {
            if (steps == 0)
            {
                return;
            }
            ED_Camera_Math.Zoom_Steps(ref _state, steps);
            Apply_State();
        }

        /// <summary>
        /// 中键拖拽连续缩放——屏幕纵向位移按比例改距离（向下拖拉远、向上拖拉近）。
        /// </summary>
        /// <param name="pixels">屏幕纵向相对位移（像素）。</param>
        public void Zoom_By_Drag(float pixels)
        {
            ED_Camera_Math.Zoom_Drag(ref _state, (int)pixels);
            Apply_State();
        }

        /// <summary>
        /// 进入拖拽态——只认右键与中键；按下的一刻定死本次拖拽是缩放 / 旋转还是平移。
        /// </summary>
        /// <param name="button">按下的鼠标键。</param>
        /// <param name="ctrl">按下时是否按住 Ctrl。</param>
        public void Begin_Drag(MouseButton button, bool ctrl)
        {
            if (button != MouseButton.Right && button != MouseButton.Middle)
            {
                return;
            }
            _dragging = true;
            _drag_button = button;
            _drag_ctrl = ctrl;
        }

        /// <summary>
        /// 拖拽位移分派——中键走缩放、Ctrl 走旋转、其余走平移。
        /// </summary>
        /// <param name="relative">鼠标相对位移（像素）。</param>
        public void Drag(Vector2 relative)
        {
            if (_dragging == false)
            {
                return;
            }
            if (_drag_button == MouseButton.Middle)
            {
                Zoom_By_Drag(relative.Y);
                return;
            }
            if (_drag_ctrl == true)
            {
                Rotate_By_Screen(relative);
                return;
            }
            Pan_By_Screen(relative);
        }

        /// <summary>
        /// 退出拖拽态。
        /// </summary>
        public void End_Drag()
        {
            _dragging = false;
            _drag_button = MouseButton.None;
            _drag_ctrl = false;
        }

        /// <summary>
        /// 视口输入——滚轮推拉、右键 / 中键按下松开切拖拽态、拖拽中按相对位移分派。
        /// 面板等 Control 在自身矩形内先吃事件，因此在面板上拖拽不会误动镜头。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            InputEventMouseButton? button = @event as InputEventMouseButton;
            if (button != null)
            {
                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    if (button.Pressed == true)
                    {
                        Zoom_By_Wheel(1);
                    }
                    return;
                }
                if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    if (button.Pressed == true)
                    {
                        Zoom_By_Wheel(-1);
                    }
                    return;
                }
                if (button.ButtonIndex == MouseButton.Right || button.ButtonIndex == MouseButton.Middle)
                {
                    if (button.Pressed == true)
                    {
                        Begin_Drag(button.ButtonIndex, button.CtrlPressed);
                        return;
                    }
                    if (_dragging == true && button.ButtonIndex == _drag_button)
                    {
                        End_Drag();
                    }
                }
                return;
            }
            InputEventMouseMotion? motion = @event as InputEventMouseMotion;
            if (motion == null)
            {
                return;
            }
            if (_dragging == true)
            {
                Drag(motion.Relative);
            }
        }

        /// <summary>
        /// 把四参换算成相机位姿——焦点在焦点点（y = 0），相机按偏航与俯仰绕焦点摆到距离处并看向焦点。
        /// </summary>
        private void Apply_State()
        {
            ED_Camera_Pose pose = ED_Camera_Math.Get_Pose(_state);
            Position = new Vector3(pose.Eye_X / 1000.0f, pose.Eye_Y / 1000.0f, pose.Eye_Z / 1000.0f);
            Vector3 focus = new Vector3(_state.Focus_X / 1000.0f, 0.0f, _state.Focus_Y / 1000.0f);
            LookAt(focus, Vector3.Up);
        }
    }
}
