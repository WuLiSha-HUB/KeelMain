using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 右侧页签容器——两页：`Log` / `模式`（口径 → docs/editor-ui.md §三 / §五）。
    /// 页签按钮与页面节点均预置在 Main.tscn，本类只切显隐、改角标文本、报页键；
    /// 页面内容归 <see cref="EDG_Page_Log"/> / <see cref="EDG_Page_Mode"/>。
    /// Log 页未激活时警告仍须可见——角标计数源是 <see cref="EDG_Log.Get_Warn_Count"/>（只数 WARN）。
    /// </summary>
    public partial class EDG_Right_Tabs : HBoxContainer
    {
        /// <summary>
        /// 页签被选中事件——参数为页键（`log` / `mode`）。
        /// </summary>
        public Action<string>? Page_Selected
        {
            get;
            set;
        }

        /// <summary>
        /// Log 页签钮。
        /// </summary>
        private Button _tab_log = null!;

        /// <summary>
        /// 模式页签钮。
        /// </summary>
        private Button _tab_mode = null!;

        /// <summary>
        /// Log 页节点（`EDG_Frame_Right/EDG_Page_Log`）。
        /// </summary>
        private Control _page_log = null!;

        /// <summary>
        /// 模式功能窗节点（`EDG_Frame_Right/EDG_Page_Mode`）。
        /// </summary>
        private Control _page_mode = null!;

        /// <summary>
        /// 当前激活页键（空 = 尚未设过）。
        /// </summary>
        private string _active = string.Empty;

        /// <summary>
        /// 已写过的角标计数——只在变化时才写文本。
        /// </summary>
        private int _shown_warn = -1;

        /// <summary>
        /// 接线是否完成——冒烟读它。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 进入场景树：取两个页签钮与两个页面节点（全部 tscn 预置，本类不建树）并接线。
        /// </summary>
        public override void _Ready()
        {
            _tab_log = GetNode<Button>("EDG_Right_Tab_Log");
            _tab_mode = GetNode<Button>("EDG_Right_Tab_Mode");
            _page_log = GetParent().GetNode<Control>("EDG_Page_Log");
            _page_mode = GetParent().GetNode<Control>("EDG_Page_Mode");
            _tab_log.Pressed += delegate { On_Tab_Pressed("log"); };
            _tab_mode.Pressed += delegate { On_Tab_Pressed("mode"); };
            _wired = true;
        }

        /// <summary>
        /// 切页——（`log` / `mode`）按键切换两页显隐并同步页签按下态；未登记的键出声且不改状态。
        /// </summary>
        /// <param name="key">页键（`log` / `mode`）。</param>
        public void Set_Active(string key)
        {
            bool is_log = string.Equals(key, "log", StringComparison.Ordinal) == true;
            bool is_mode = string.Equals(key, "mode", StringComparison.Ordinal) == true;
            if (is_log == false && is_mode == false)
            {
                GD.PushWarning("页签 ｜ 未登记的页键 ｜ " + key);
                return;
            }
            _active = key;
            _page_log.Visible = is_log;
            _page_mode.Visible = is_mode;
            _tab_log.ButtonPressed = is_log;
            _tab_mode.ButtonPressed = is_mode;
        }

        /// <summary>
        /// 读当前激活页键——冒烟据此断言。
        /// </summary>
        /// <returns>页键（`log` / `mode`）。</returns>
        public string Get_Active()
        {
            return _active;
        }

        /// <summary>
        /// 写 Log 页签角标——计数大于 0 时写 `Log · N`，为 0 写 `Log`。
        /// </summary>
        /// <param name="count">WARN 条数。</param>
        public void Set_Log_Badge(int count)
        {
            _shown_warn = count;
            if (count > 0)
            {
                _tab_log.Text = "Log · " + count;
                return;
            }
            _tab_log.Text = "Log";
        }

        /// <summary>
        /// 接线是否完成——冒烟在读角标前判它。
        /// </summary>
        /// <returns>已接线返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }

        /// <summary>
        /// 每帧跟随警告条数——只数 WARN；条数变了才写角标（未变不重写文本）。
        /// </summary>
        /// <param name="delta">帧间隔（未用）。</param>
        public override void _Process(double delta)
        {
            int warn = EDG_Log.Get_Warn_Count();
            if (warn == _shown_warn)
            {
                return;
            }
            Set_Log_Badge(warn);
        }

        /// <summary>
        /// 页签被点击——报出页键（空订阅时不出声）。
        /// </summary>
        /// <param name="key">页键。</param>
        private void On_Tab_Pressed(string key)
        {
            Action<string>? handler = Page_Selected;
            if (handler == null)
            {
                return;
            }
            handler(key);
        }
    }
}
