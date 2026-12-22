using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 视口输入路由器——视口左键输入按 Input_Key 分派（口径 → docs/editor-ui.md §六）。
    /// 节点树由 Main.tscn 声明；相机手势（右 / 中键 · 滚轮）归 EDG_Camera_Orbit 全模式常开，不经本类。
    /// </summary>
    public partial class EDG_View_Input_Router : Node
    {
        /// <summary>
        /// 框选结束事件——参数为命中的模型实例序号数组（空数组 = 未命中）。
        /// </summary>
        public event Action<int[]>? Box_Selected;

        /// <summary>
        /// 格点击事件——参数为格坐标。
        /// </summary>
        public event Action<int, int>? Cell_Clicked;

        /// <summary>
        /// 格拖拽结束事件——参数为松手处的格坐标。
        /// </summary>
        public event Action<int, int>? Cell_Drag_End;

        /// <summary>
        /// 实例点击事件——参数为模型实例序号（命中即不再发 <see cref="Cell_Clicked"/>）。
        /// </summary>
        public event Action<int>? Instance_Clicked;

        /// <summary>
        /// 一笔提交事件——参数为格坐标（gx, gy）；地形刷每成笔一次（K114）。
        /// </summary>
        public event Action<int, int>? Stroke_Committed;

        /// <summary>
        /// 输入键 → 左键处理器表——与模式注册表的 Input_Key 对位。
        /// </summary>
        private readonly Dictionary<string, EDG_View_Input_Handler> _handlers = new Dictionary<string, EDG_View_Input_Handler>();

        /// <summary>
        /// 当前生效的左键处理器（null = 未登记键，不挂任何处理器）。
        /// </summary>
        private EDG_View_Input_Handler? _current;

        /// <summary>
        /// 当前输入键——<see cref="Set_Input_Key"/> 设入的原值。
        /// </summary>
        private string _input_key = string.Empty;

        /// <summary>进入场景树——取视口、拉框覆盖层与笔刷浮层，装配三张处理器表（entity_change / rts / brush）。</summary>
        public override void _Ready()
        {
            EDG_World world = GetNode<EDG_World>("../../../EDG_World");
            EDG_View_Box_Overlay overlay = GetNode<EDG_View_Box_Overlay>("../EDG_View_Box_Overlay");
            EDG_View_Input_Entity_Change entity_change = new EDG_View_Input_Entity_Change(
                world, overlay, Raise_Box_Selected, Raise_Cell_Clicked, Raise_Cell_Drag_End, Raise_Instance_Clicked);
            _handlers["entity_change"] = entity_change;
            EDG_View_Input_Rts rts = new EDG_View_Input_Rts(
                world, overlay, Raise_Box_Selected, Raise_Cell_Drag_End, Raise_Instance_Clicked);
            _handlers["rts"] = rts;
            EDG_View_Brush_Overlay brush_overlay = GetNode<EDG_View_Brush_Overlay>("../../../EDG_World/EDG_World_Brush_Overlay");
            EDG_View_Input_Brush brush = new EDG_View_Input_Brush(world, brush_overlay, Raise_Stroke_Committed);
            _handlers["brush"] = brush;
        }

        /// <summary>
        /// 按输入键换处理器——旧处理器先失活（清中间态），未登记的键出声且不挂任何处理器。
        /// </summary>
        /// <param name="key">输入键（模式注册表的 Input_Key）。</param>
        public void Set_Input_Key(string key)
        {
            EDG_View_Input_Handler? previous = _current;
            if (previous != null)
            {
                previous.On_Deactivate();
            }
            _input_key = key;
            EDG_View_Input_Handler? next = null;
            if (_handlers.ContainsKey(key) == true)
            {
                next = _handlers[key];
            }
            if (next == null)
            {
                GD.PushWarning("视口输入路由 ｜ 未登记的输入键 ｜ " + key);
            }
            _current = next;
        }

        /// <summary>
        /// 读当前输入键——冒烟据此断言「切模式即换输入键」。
        /// </summary>
        /// <returns>输入键。</returns>
        public string Get_Input_Key()
        {
            return _input_key;
        }

        /// <summary>
        /// 当前是否挂着处理器——未登记键时为 false（冒烟负例判据）。
        /// </summary>
        /// <returns>有处理器返回 true。</returns>
        public bool Has_Handler()
        {
            return _current != null;
        }

        /// <summary>
        /// 读当前处理器——冒烟受控时刻入口与类型判据读它。
        /// </summary>
        /// <returns>当前处理器；未挂为 null。</returns>
        public EDG_View_Input_Handler? Get_Handler()
        {
            return _current;
        }

        /// <summary>
        /// 绑定属性状态——转给地形刷处理器（hover 预览按笔刷类型求采样集 · K127）。
        /// </summary>
        /// <param name="prop">属性状态。</param>
        public void Bind_Prop(ED_Map_Prop prop)
        {
            if (_handlers.ContainsKey("brush") == true)
            {
                EDG_View_Input_Brush brush = (EDG_View_Input_Brush)_handlers["brush"];
                brush.Bind_Prop(prop);
            }
        }

        /// <summary>
        /// 视口输入——只收左键（按下 / 抬起）与鼠标移动，转发给当前处理器；相机手势归 EDG_Camera_Orbit。
        /// 面板等 Control 在自身矩形内先吃事件，因此在面板上拖拽不会误触视口。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            InputEventMouseButton? button = @event as InputEventMouseButton;
            if (button != null)
            {
                if (button.ButtonIndex == MouseButton.Left)
                {
                    EDG_View_Input_Handler? handler = _current;
                    if (handler == null)
                    {
                        return;
                    }
                    ulong now_msec = Time.GetTicksMsec();
                    if (button.Pressed == true)
                    {
                        handler.On_Left_Press(button.Position, now_msec);
                    }
                    else
                    {
                        handler.On_Left_Release(button.Position, now_msec);
                    }
                }
                return;
            }
            InputEventMouseMotion? motion = @event as InputEventMouseMotion;
            if (motion == null)
            {
                return;
            }
            EDG_View_Input_Handler? motion_handler = _current;
            if (motion_handler == null)
            {
                return;
            }
            motion_handler.On_Mouse_Move(motion.Position);
        }

        /// <summary>
        /// 每帧推进——把当前时刻喂给处理器（长按转框选的计时在处理器内判）。
        /// </summary>
        /// <param name="delta">帧间隔（未用）。</param>
        public override void _Process(double delta)
        {
            EDG_View_Input_Handler? handler = _current;
            if (handler == null)
            {
                return;
            }
            handler.On_Tick(Time.GetTicksMsec());
        }

        /// <summary>
        /// 框选结束——转成路由事件。
        /// </summary>
        /// <param name="instance_indices">命中的模型实例序号数组。</param>
        private void Raise_Box_Selected(int[] instance_indices)
        {
            Action<int[]>? handler = Box_Selected;
            if (handler != null)
            {
                handler(instance_indices);
            }
        }

        /// <summary>
        /// 格点击——转成路由事件。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        private void Raise_Cell_Clicked(int grid_x, int grid_y)
        {
            Action<int, int>? handler = Cell_Clicked;
            if (handler != null)
            {
                handler(grid_x, grid_y);
            }
        }

        /// <summary>
        /// 格拖拽结束——转成路由事件。
        /// </summary>
        /// <param name="grid_x">落点格 X。</param>
        /// <param name="grid_y">落点格 Y。</param>
        private void Raise_Cell_Drag_End(int grid_x, int grid_y)
        {
            Action<int, int>? handler = Cell_Drag_End;
            if (handler != null)
            {
                handler(grid_x, grid_y);
            }
        }

        /// <summary>
        /// 实例点击——转成路由事件。
        /// </summary>
        /// <param name="instance_index">模型实例序号。</param>
        private void Raise_Instance_Clicked(int instance_index)
        {
            Action<int>? handler = Instance_Clicked;
            if (handler != null)
            {
                handler(instance_index);
            }
        }
        /// <summary>
        /// 一笔提交——转成路由事件。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        private void Raise_Stroke_Committed(int grid_x, int grid_y)
        {
            Action<int, int>? handler = Stroke_Committed;
            if (handler != null)
            {
                handler(grid_x, grid_y);
            }
        }
    }
}
