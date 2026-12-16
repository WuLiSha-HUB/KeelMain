namespace Keel_Editor_Core
{
    /// <summary>
    /// 窗口规格条目——窗口内容区的一个条目（按钮）：键、显示文本、可用性与点击回调。
    /// 口径 → docs/editor-ui.md §四。
    /// </summary>
    public sealed class ED_Window_Item
    {
        /// <summary>
        /// 条目键——回调入参与内容更新对位都用它。
        /// </summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// 条目显示文本。
        /// </summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// 条目是否可用——false = 按钮置灰不可点。
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// 点击回调——null 表示条目存在但无动作。
        /// </summary>
        public ED_Window_Content_Delegate? Command { get; set; }
    }
}
