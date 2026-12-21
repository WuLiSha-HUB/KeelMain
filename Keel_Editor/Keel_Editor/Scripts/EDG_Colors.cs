using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑器自持色常量——只放「必须由代码读取」的颜色：视口类型高亮与 debug 对照五层。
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
        /// debug 阻挡格（半透明紫 #a659d9）——事实来源 = 地图通行等级图，按子格贴面绘制。
        /// </summary>
        public static readonly Color Debug_Block = new Color(0.65f, 0.35f, 0.85f, 1.0f);

        /// <summary>
        /// debug 地形网格线（黄 #ffd900）——逻辑格顶点正交连线，顶点高度取地图顶点阵列。
        /// </summary>
        public static readonly Color Debug_Terrain = new Color(1.0f, 0.85f, 0.0f, 1.0f);

        /// <summary>
        /// debug 半径圆柱（硬对照 #569cd6）——E1 取类型参数 radius，不等于碰撞验证通过。
        /// </summary>
        public static readonly Color Debug_Radius = new Color(0.337255f, 0.611765f, 0.839216f, 1.0f);

        /// <summary>
        /// debug 高度线框（软对照 #dcdcaa）——逻辑侧从不消费 height。
        /// </summary>
        public static readonly Color Debug_Height = new Color(0.862745f, 0.862745f, 0.666667f, 1.0f);

        /// <summary>
        /// debug 点击盒（红色线框 #ff0000）——与渲染 / 碰撞尺寸不同源，取类型参数 pick_shape / pick_radius / pick_height。
        /// </summary>
        public static readonly Color Debug_Pick = new Color(1.0f, 0.0f, 0.0f, 1.0f);

        /// <summary>
        /// debug 点击盒预选渐变档（黄 #ffd900）—— hover 预选中的盒线框在红与黄之间插值渐变（红→黄→红）。
        /// </summary>
        public static readonly Color Debug_Pick_Hover = new Color(1.0f, 0.85f, 0.0f, 1.0f);
        /// <summary>
        /// 拉框矩形色（信息蓝 #569cd6）——RTS 框选的屏幕矩形边框，填充取同色 15% 透明。
        /// </summary>
        public static readonly Color Box_Select = new Color(0.337255f, 0.611765f, 0.839216f, 1.0f);
        /// <summary>
        /// 笔刷预览色（淡绿 #66e08a）——地形刷 hover 的贴地格面：填充 25% 透明、边框 85% 透明。
        /// </summary>
        public static readonly Color Brush_Hover = new Color(0.4f, 0.878431f, 0.541176f, 1.0f);
    }
}
