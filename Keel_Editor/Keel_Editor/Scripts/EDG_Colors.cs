using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑器自持色常量——只放「必须由代码读取」的颜色：视口类型高亮与 debug 对照三层。
    /// 界面主题色一律只存于 `Themes/EDG_Theme.tres`——代码与场景不写界面裸色值
    /// （口径 → docs/editor-ui.md §五；debug 三色与视口高亮属例外，见同节「三色 CH4 没有」）。
    /// </summary>
    public static class EDG_Colors
    {
        /// <summary>
        /// 选中类型的高亮色（数值青蓝 #4fc1ff）——该类型的全部摆放实例在视口内改为此色。
        /// </summary>
        public static readonly Color Highlight = new Color(0.309804f, 0.756863f, 1.0f, 1.0f);

        /// <summary>
        /// 选中实例的高亮色（主色 #0e639c）——单选模型下与类型高亮互斥，两者同时存在时选中优先。
        /// </summary>
        public static readonly Color Selected = new Color(0.054902f, 0.388235f, 0.611765f, 1.0f);

        /// <summary>
        /// debug 阻挡格（硬对照 #f48771）——事实来源 = 地图碰撞位图。
        /// </summary>
        public static readonly Color Debug_Block = new Color(0.956863f, 0.529412f, 0.443137f, 1.0f);

        /// <summary>
        /// debug 半径圆柱（硬对照 #569cd6）——E1 取类型参数 radius，不等于碰撞验证通过。
        /// </summary>
        public static readonly Color Debug_Radius = new Color(0.337255f, 0.611765f, 0.839216f, 1.0f);

        /// <summary>
        /// debug 高度线框（软对照 #dcdcaa）——逻辑侧从不消费 height。
        /// </summary>
        public static readonly Color Debug_Height = new Color(0.862745f, 0.862745f, 0.666667f, 1.0f);
    }
}
