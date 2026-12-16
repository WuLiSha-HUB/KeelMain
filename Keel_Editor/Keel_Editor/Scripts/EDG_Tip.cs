using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 自绘浮层——系统的 tooltip 已随 `embed_subwindows=false` 失效，悬停说明统一走本浮层
    /// （口径 → docs/editor-ui.md §二；禁止逐控件各造一份）。节点预置在 Main.tscn，本类只改文本与位置。
    /// </summary>
    public partial class EDG_Tip : PanelContainer
    {
        /// <summary>
        /// 浮层文本。
        /// </summary>
        private Label _text = null!;

        /// <summary>
        /// 进入场景树——取预置节点（浮层不建树）。
        /// </summary>
        public override void _Ready()
        {
            _text = GetNode<Label>("EDG_Tip_Text");
            Visible = false;
        }

        /// <summary>
        /// 显示浮层——写文本并按给定屏幕位置落位。
        /// </summary>
        /// <param name="text">说明文本。</param>
        /// <param name="at">屏幕位置（全局坐标）。</param>
        public void Show_Tip(string text, Vector2 at)
        {
            _text.Text = text;
            GlobalPosition = at;
            Visible = true;
        }

        /// <summary>
        /// 收起浮层。
        /// </summary>
        public void Hide_Tip()
        {
            Visible = false;
        }

        /// <summary>
        /// 浮层当前是否显示——冒烟据此断言。
        /// </summary>
        /// <returns>显示返回 true。</returns>
        public bool Is_Shown()
        {
            return Visible;
        }
    }
}
