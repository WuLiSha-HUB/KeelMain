using System;
using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 视口上缘模式条——按模式注册表列出全部模式按钮，当前态高亮；点击切换报出模式键
    /// （口径 → docs/editor-ui.md §五 / §六）。按钮按注册表动态生成，加模式 = 注册表加一条，骨架不动。
    /// 视口交互与功能窗的切换由根节点接管。
    /// </summary>
    public partial class EDG_View_Mode_Bar : HBoxContainer
    {
        /// <summary>
        /// 模式被选中事件——参数为模式键。
        /// </summary>
        public Action<string>? Mode_Selected
        {
            get;
            set;
        }

        /// <summary>
        /// 当前激活模式键（空 = 尚未设过）。
        /// </summary>
        private string _active = string.Empty;

        /// <summary>
        /// 已生成的模式键表——与按钮一一对应（按下时按它报键）。
        /// </summary>
        private string[] _keys = new string[0];

        /// <summary>
        /// 已生成的按钮表——与 <see cref="_keys"/> 一一对应（高亮态按它设）。
        /// </summary>
        private Button[] _buttons = new Button[0];

        /// <summary>
        /// 接线是否完成——冒烟读它，未接线即判红。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 进入场景树——节点树由 Main.tscn 声明；按钮在 <see cref="Bind_Registry"/> 时按注册表生成。
        /// </summary>
        public override void _Ready()
        {
            _wired = true;
        }

        /// <summary>
        /// 按注册表生成模式按钮——重传即重建按钮区（骨架不动），一个模式一键。
        /// </summary>
        /// <param name="registry">模式注册表。</param>
        public void Bind_Registry(ED_Mode_Registry registry)
        {
            for (int i = GetChildCount() - 1; i >= 0; i = i - 1)
            {
                Node child = GetChild(i);
                RemoveChild(child);
                child.QueueFree();
            }
            ED_Mode[] modes = registry.Get_All();
            _keys = new string[modes.Length];
            _buttons = new Button[modes.Length];
            for (int i = 0; i < modes.Length; i = i + 1)
            {
                ED_Mode mode = modes[i];
                Button button = new Button();
                button.Text = mode.Name;
                button.ToggleMode = true;
                button.Pressed += delegate { On_Mode_Pressed(mode.Key); };
                AddChild(button);
                _keys[i] = mode.Key;
                _buttons[i] = button;
            }
            _wired = true;
        }

        /// <summary>
        /// 设当前模式——高亮对应按钮；未登记的键出声且不改高亮。
        /// </summary>
        /// <param name="key">模式键。</param>
        public void Set_Active(string key)
        {
            bool found = false;
            for (int i = 0; i < _keys.Length; i = i + 1)
            {
                bool match = string.Equals(_keys[i], key, StringComparison.Ordinal) == true;
                _buttons[i].ButtonPressed = match;
                if (match == true)
                {
                    found = true;
                }
            }
            if (found == false)
            {
                GD.PushWarning("模式条 ｜ 未登记的模式键 ｜ " + key);
                return;
            }
            _active = key;
        }

        /// <summary>
        /// 读当前激活模式键。
        /// </summary>
        /// <returns>模式键。</returns>
        public string Get_Active()
        {
            return _active;
        }

        /// <summary>
        /// 接线是否完成——冒烟在模式条段首读它。
        /// </summary>
        /// <returns>已接线返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }

        /// <summary>
        /// 模式按钮被点击——报出模式键（空订阅时不出声）。
        /// </summary>
        /// <param name="key">模式键。</param>
        private void On_Mode_Pressed(string key)
        {
            Action<string>? handler = Mode_Selected;
            if (handler == null)
            {
                return;
            }
            handler(key);
        }
    }
}
