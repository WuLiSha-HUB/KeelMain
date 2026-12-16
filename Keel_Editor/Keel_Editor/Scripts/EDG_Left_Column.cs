using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 左列按钮列——8 个按钮各开一个独立窗口（7 大类 + setting；口径 → docs/editor-ui.md §四）。
    /// 节点预置在 Main.tscn，本类只接信号、只报类别键；窗口的构造与同键单例归 <see cref="EDG_Window_Registry"/> 与根节点。
    /// </summary>
    public partial class EDG_Left_Column : VBoxContainer
    {
        /// <summary>
        /// 按钮键表——顺序与 8 钮节点名后缀一致（`EDG_Left_Btn_&lt;键&gt;`）。
        /// </summary>
        public static readonly string[] Button_Keys = { "breakable", "deco", "pawn", "projectile", "item", "skill", "buff", "setting" };

        /// <summary>
        /// 按钮按下事件——参数为类别键（7 大类 + `setting`）。
        /// </summary>
        public Action<string>? Category_Pressed
        {
            get;
            set;
        }

        /// <summary>
        /// 接线是否完成——冒烟读它，未接线即判红。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 进入场景树——取 8 个按钮并接上信号（节点来自 .tscn，本类不建任何节点）。
        /// </summary>
        public override void _Ready()
        {
            for (int i = 0; i < Button_Keys.Length; i = i + 1)
            {
                string key = Button_Keys[i];
                Button button = GetNode<Button>("EDG_Left_Btn_" + key);
                button.Pressed += delegate { Raise_Category(key); };
            }
            _wired = true;
        }

        /// <summary>
        /// 接线是否完成——冒烟在左列段首读它。
        /// </summary>
        /// <returns>信号已接返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }

        /// <summary>
        /// 报出类别键——空订阅时不出声（按钮列可独立存在）。
        /// </summary>
        /// <param name="key">类别键。</param>
        private void Raise_Category(string key)
        {
            Action<string>? handler = Category_Pressed;
            if (handler == null)
            {
                return;
            }
            handler(key);
        }
    }
}
