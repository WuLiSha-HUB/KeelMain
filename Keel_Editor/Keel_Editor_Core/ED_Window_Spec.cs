using System;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 窗口规格——调用方描述一个窗口的全部输入：窗口键、标题、位置尺寸初值与条目列表。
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
        /// 位置初值 X——配置无该窗口记录时使用。
        /// </summary>
        public int X { get; set; }

        /// <summary>
        /// 位置初值 Y——配置无该窗口记录时使用。
        /// </summary>
        public int Y { get; set; }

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
