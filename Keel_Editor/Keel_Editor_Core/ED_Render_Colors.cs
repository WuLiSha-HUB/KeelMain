/*
已注释（2026-12-31 莎裁）：CLI 地图渲染（K99）——实验性功能，实测效果差；未来以结构化字符 / md ASCII 阵列重构。
namespace Keel_Editor_Core
{
    /// <summary>
    /// CLI 渲染 debug 五层色值——与编辑器 `EDG_Colors` 同值复述（Core 零 Godot，不能直接引 GUI 常量）。
    /// 同源义务：`EDG_Colors` 五色变更时同轮改本表（`EDG_Colors.Debug_Block` / `Debug_Terrain` / `Debug_Radius` / `Debug_Height` / `Debug_Pick`）。
    /// 字节值 = GUI 浮点色 × 255 四舍五入。
    /// </summary>
    public static class ED_Render_Colors
    {
        /// <summary>
        /// 阻挡格子格面（紫 #a659d9 · 同 EDG_Colors.Debug_Block）。
        /// </summary>
        public static readonly (byte R, byte G, byte B) Block = (166, 89, 217);

        /// <summary>
        /// 地形网格线（黄 #ffd900 · 同 EDG_Colors.Debug_Terrain）。
        /// </summary>
        public static readonly (byte R, byte G, byte B) Terrain_Grid = (255, 217, 0);

        /// <summary>
        /// 半径圆盘（蓝 #569cd6 · 同 EDG_Colors.Debug_Radius）。
        /// </summary>
        public static readonly (byte R, byte G, byte B) Radius = (86, 156, 214);

        /// <summary>
        /// 高度立柱（米黄 #dcdcaa · 同 EDG_Colors.Debug_Height）。
        /// </summary>
        public static readonly (byte R, byte G, byte B) Height = (220, 220, 170);

        /// <summary>
        /// 点击盒线框（红 #ff0000 · 同 EDG_Colors.Debug_Pick）。
        /// </summary>
        public static readonly (byte R, byte G, byte B) Pick = (255, 0, 0);
    }
}

*/
