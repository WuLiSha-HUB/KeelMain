namespace Keel_Editor_Core
{
    /// <summary>
    /// 窗口条目点击回调——参数为被点击条目的键（<see cref="ED_Window_Item.Key"/>）。
    /// 口径 → docs/editor-ui.md §四 左侧无限窗口机制。
    /// </summary>
    /// <param name="key">条目键。</param>
    public delegate void ED_Window_Content_Delegate(string key);
}
