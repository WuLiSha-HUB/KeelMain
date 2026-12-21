namespace Keel_Editor_Core
{
    /// <summary>
    /// 模式条目——一条模式 = 模式键 + 显示名 + 视口交互键（口径 → docs/editor-ui.md §五）。
    /// 模式的视口交互与功能窗由 GUI 按键挂接，本类只承载数据。
    /// </summary>
    public sealed class ED_Mode
    {
        /// <summary>
        /// 模式键——稳定字符串（`camera` 等），模式条与功能窗按它对位。
        /// </summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// 显示名——上缘模式条按钮文本。
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 视口交互键——该模式下生效的左键处理器键（`entity_change` / `rts` / `brush`）；由 `EDG_View_Input_Router` 按它取处理器。
        /// </summary>
        public string Input_Key { get; set; } = "none";
    }
}
