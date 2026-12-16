using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 顶部按钮栏——三个全局命令：编辑态开关、保存与重载数据集（口径 → docs/editor-ui.md §三）。
    /// 五区常驻，区域显隐语义已退役（K98）；撤销钮随撤销冻结移除（K90）。
    /// 节点全部预置在 Main.tscn，本类只接信号、只改已有节点属性——运行时零建树。
    /// </summary>
    public partial class EDG_Top_Bar : PanelContainer
    {
        /// <summary>
        /// 保存按钮按下事件。
        /// </summary>
        public Action? Save_Pressed
        {
            get;
            set;
        }

        /// <summary>
        /// 重载数据集按钮按下事件——重新装载三包（只读、不写盘）。
        /// </summary>
        public Action? Reload_Pressed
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
        /// 编辑态开关按钮。
        /// </summary>
        private Button _edit_button = null!;

        /// <summary>
        /// 接线是否完成——未完成时不再重复接信号（_Ready 只跑一次，此处仅作自证）。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 进入场景树：取全部按钮引用并接上信号（节点来自 .tscn，本类不建任何节点）。
        /// </summary>
        public override void _Ready()
        {
            _edit_button = GetNode<Button>("Top_Bar_Box/EDG_Top_Edit");
            _edit_button.Toggled += On_Edit_Toggled;
            Button save = GetNode<Button>("Top_Bar_Box/EDG_Top_Save");
            save.Pressed += On_Save_Pressed;
            Button reload = GetNode<Button>("Top_Bar_Box/EDG_Top_Reload");
            reload.Pressed += On_Reload_Pressed;
            _wired = true;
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
        /// 重载数据集钮被点击。
        /// </summary>
        private void On_Reload_Pressed()
        {
            Action? handler = Reload_Pressed;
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
        /// 接线是否完成——冒烟在按钮栏段首读它，未接线即判红。
        /// </summary>
        /// <returns>信号已接返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }
    }
}
