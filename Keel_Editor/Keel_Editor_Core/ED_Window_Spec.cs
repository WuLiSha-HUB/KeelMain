using System;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 窗口规格——调用方描述一个窗口的全部输入：窗口键、标题、尺寸初值与条目列表（弹出位置取鼠标点，不属规格）。
    /// 口径 → docs/editor-ui.md §四（窗口键 = 同键单例的键）。
    /// </summary>
    public sealed class ED_Window_Spec
    {
        /// <summary>
        /// 窗口键——稳定字符串，同键单例的唯一标识；空键被注册表拒绝。
        /// </summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>
        /// 窗口标题——自绘标题栏的显示文本。
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// 尺寸初值——宽度。
        /// </summary>
        public int Width { get; set; } = 320;

        /// <summary>
        /// 尺寸初值——高度。
        /// </summary>
        public int Height { get; set; } = 420;

        /// <summary>
        /// 条目列表——决定窗口内容区的条目；空数组为无条目窗口。
        /// </summary>
        public ED_Window_Item[] Items { get; set; } = Array.Empty<ED_Window_Item>();
    }
}
