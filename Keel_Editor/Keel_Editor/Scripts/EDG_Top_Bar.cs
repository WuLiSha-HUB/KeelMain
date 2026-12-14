using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 顶部按钮栏——五个区域显隐开关 + 保存 / 撤销 / 编辑态三钮（K80，口径 → docs/editor-ui.md §二 / §四）。
    /// 节点全部预置在 Main.tscn，本类只接信号、只改已有节点属性——运行时零建树。
    /// 区域显隐与编辑动作的执行权归 <see cref="EDG_Main"/>：本类只报事件，不直接操作区域节点。
    /// </summary>
    public partial class EDG_Top_Bar : PanelContainer
    {
        /// <summary>
        /// 区域显隐切换事件——参数为区域键（`world` / `types` / `pick` / `debug` / `status`）与目标可见态。
        /// </summary>
        public Action<string, bool>? Region_Toggled
        {
            get;
            set;
        }

        /// <summary>
        /// 保存按钮按下事件。
        /// </summary>
        public Action? Save_Pressed
        {
            get;
            set;
        }

        /// <summary>
        /// 撤销按钮按下事件。
        /// </summary>
        public Action? Undo_Pressed
        {
            get;
            set;
        }

        /// <summary>
        /// 编辑态开关事件——参数为目标编辑态。
        /// </summary>
        public Action<bool>? Edit_Toggled
        {
            get;
            set;
        }

        /// <summary>
        /// 区域键表——六个区域，顺序与节点名后缀一致（`EDG_Top_Toggle_<键首字母大写>`）。
        /// </summary>
        public static readonly string[] Region_Keys = { "world", "types", "pick", "debug", "status", "log" };

        /// <summary>
        /// 区域开关按钮——线性索引与 <see cref="Region_Keys"/> 对齐。
        /// </summary>
        private Button[] _region_buttons = null!;

        /// <summary>
        /// 编辑态开关按钮。
        /// </summary>
        private Button _edit_button = null!;

        /// <summary>
        /// 撤销按钮——栈空时置灰，不靠点击后报错提示。
        /// </summary>
        private Button _undo_button = null!;

        /// <summary>
        /// 接线是否完成——未完成时不再重复接信号（_Ready 只跑一次，此处仅作自证）。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 进入场景树：取全部按钮引用并接上信号（节点来自 .tscn，本类不建任何节点）。
        /// </summary>
        public override void _Ready()
        {
            _region_buttons = new Button[Region_Keys.Length];
            _region_buttons[0] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_world");
            _region_buttons[1] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_types");
            _region_buttons[2] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_pick");
            _region_buttons[3] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_debug");
            _region_buttons[4] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_status");
            _region_buttons[5] = GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_log");
            _region_buttons[0].Toggled += On_World_Toggled;
            _region_buttons[1].Toggled += On_Types_Toggled;
            _region_buttons[2].Toggled += On_Pick_Toggled;
            _region_buttons[3].Toggled += On_Debug_Toggled;
            _region_buttons[4].Toggled += On_Status_Toggled;
            _region_buttons[5].Toggled += On_Log_Toggled;
            _edit_button = GetNode<Button>("Top_Bar_Box/EDG_Top_Edit");
            _edit_button.Toggled += On_Edit_Toggled;
            _undo_button = GetNode<Button>("Top_Bar_Box/EDG_Top_Undo");
            _undo_button.Disabled = true;
            Button save = GetNode<Button>("Top_Bar_Box/EDG_Top_Save");
            save.Pressed += On_Save_Pressed;
            _undo_button.Pressed += On_Undo_Pressed;
            _wired = true;
        }

        /// <summary>
        /// 视口开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_World_Toggled(bool pressed)
        {
            Raise_Region("world", pressed);
        }

        /// <summary>
        /// 类型面板开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_Types_Toggled(bool pressed)
        {
            Raise_Region("types", pressed);
        }

        /// <summary>
        /// 拾取读数开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_Pick_Toggled(bool pressed)
        {
            Raise_Region("pick", pressed);
        }

        /// <summary>
        /// debug 区域开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_Debug_Toggled(bool pressed)
        {
            Raise_Region("debug", pressed);
        }

        /// <summary>
        /// 状态栏开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_Status_Toggled(bool pressed)
        {
            Raise_Region("status", pressed);
        }

        /// <summary>
        /// 报出区域显隐切换——空订阅时不出声（按钮栏可独立存在）。
        /// </summary>
        /// <param name="key">区域键。</param>
        /// <param name="pressed">目标可见态。</param>
        private void Raise_Region(string key, bool pressed)
        {
            Action<string, bool>? handler = Region_Toggled;
            if (handler == null)
            {
                return;
            }
            handler(key, pressed);
        }

        /// <summary>
        /// 编辑态开关被点击——报出目标编辑态。
        /// </summary>
        /// <param name="pressed">true = 进入编辑态。</param>
        private void On_Edit_Toggled(bool pressed)
        {
            Action<bool>? handler = Edit_Toggled;
            if (handler == null)
            {
                return;
            }
            handler(pressed);
        }

        /// <summary>
        /// 保存钮被点击。
        /// </summary>
        private void On_Save_Pressed()
        {
            Action? handler = Save_Pressed;
            if (handler == null)
            {
                return;
            }
            handler();
        }

        /// <summary>
        /// 撤销钮被点击。
        /// </summary>
        private void On_Undo_Pressed()
        {
            Action? handler = Undo_Pressed;
            if (handler == null)
            {
                return;
            }
            handler();
        }

        /// <summary>
        /// 同步编辑态开关的按下态与文案——启动参数、按钮点击、冒烟三处走这一条出口。
        /// </summary>
        /// <param name="enabled">当前编辑态。</param>
        public void Set_Edit_Enabled(bool enabled)
        {
            _edit_button.SetPressedNoSignal(enabled);
            if (enabled == true)
            {
                _edit_button.Text = "编辑态 开";
                return;
            }
            _edit_button.Text = "编辑态 关";
        }

        /// <summary>
        /// 撤销钮可用态——栈空置灰（Disabled 是提示，不是判据；点击路径仍由控制器出声）。
        /// </summary>
        /// <param name="enabled">可撤销时 true。</param>
        public void Set_Undo_Enabled(bool enabled)
        {
            _undo_button.Disabled = enabled == false;
        }

        /// <summary>
        /// 区域开关的按下态与区域真实可见性同步——区域由别处改显隐时（如冒烟）界面不撒谎。
        /// </summary>
        /// <param name="key">区域键。</param>
        /// <param name="visible">区域当前可见态。</param>
        public void Set_Region_Visible(string key, bool visible)
        {
            for (int i = 0; i < Region_Keys.Length; i = i + 1)
            {
                if (Region_Keys[i] != key)
                {
                    continue;
                }
                _region_buttons[i].SetPressedNoSignal(visible);
                return;
            }
            GD.PushWarning("按钮栏 ｜ 未登记的区域键 ｜ " + key);
        }

        /// <summary>
        /// 区域开关的按下态——冒烟断言与界面自证读它。
        /// </summary>
        /// <param name="key">区域键。</param>
        /// <returns>按下态；未登记键返回 false 并出声。</returns>
        public bool Get_Region_Pressed(string key)
        {
            for (int i = 0; i < Region_Keys.Length; i = i + 1)
            {
                if (Region_Keys[i] != key)
                {
                    continue;
                }
                return _region_buttons[i].ButtonPressed;
            }
            GD.PushWarning("按钮栏 ｜ 未登记的区域键 ｜ " + key);
            return false;
        }

        /// <summary>
        /// 接线是否完成——冒烟在按钮栏段首读它，未接线即判红。
        /// </summary>
        /// <returns>信号已接返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }
        /// <summary>
        /// 日志区开关被点击。
        /// </summary>
        /// <param name="pressed">true = 显示。</param>
        private void On_Log_Toggled(bool pressed)
        {
            Raise_Region("log", pressed);
        }
    }
}
