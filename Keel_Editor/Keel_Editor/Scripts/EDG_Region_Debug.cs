using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// debug 区域（K68）——三层事实对照的界面开关：阻挡格 / 半径圆柱 / 高度线框。
    /// 区域只承载勾选状态与常驻说明，真正改视口由根节点转给 <see cref="EDG_World"/>
    /// （口径 → docs/asset-spec.md §八 · 布局 → docs/editor-ui.md §二）。
    /// E1 的半径取类型参数（声明对照），不等于碰撞验证通过——说明文字常驻，不随开关消失。
    /// </summary>
    public partial class EDG_Region_Debug : EDG_Region
    {
        /// <summary>
        /// 阻挡格勾选框。
        /// </summary>
        private CheckBox _blocks = null!;

        /// <summary>
        /// 半径圆柱勾选框。
        /// </summary>
        private CheckBox _radii = null!;

        /// <summary>
        /// 高度线框勾选框。
        /// </summary>
        private CheckBox _heights = null!;

        /// <summary>
        /// 点击盒线框勾选框。
        /// </summary>
        private CheckBox _picks = null!;

        /// <summary>
        /// 程序化设值中——抑制回发事件，避免「设值 → 事件 → 再设值」回环。
        /// </summary>
        private bool _applying;

        /// <summary>
        /// 勾选状态变更——根节点接管后转给视口；程序化设值不触发。
        /// </summary>
        public event System.Action? Layers_Changed;

        /// <summary>
        /// 进入场景树：取三个勾选框（tscn 预置）并接线。
        /// </summary>
        public override void _Ready()
        {
            _blocks = GetNode<CheckBox>("Debug_Box/EDG_Debug_Blocks");
            _radii = GetNode<CheckBox>("Debug_Box/EDG_Debug_Radii");
            _heights = GetNode<CheckBox>("Debug_Box/EDG_Debug_Heights");
            _picks = GetNode<CheckBox>("Debug_Box/EDG_Debug_Picks");
            _blocks.Toggled += On_Toggled;
            _radii.Toggled += On_Toggled;
            _heights.Toggled += On_Toggled;
            _picks.Toggled += On_Toggled;
        }

        /// <summary>
        /// 按给定状态设置四个勾选框——程序化设值不回发事件，调用方自行应用一次。
        /// </summary>
        /// <param name="blocks">阻挡格。</param>
        /// <param name="radii">半径圆柱。</param>
        /// <param name="heights">高度线框。</param>
        /// <param name="picks">点击盒线框。</param>
        public void Set_Layers(bool blocks, bool radii, bool heights, bool picks)
        {
            _applying = true;
            _blocks.ButtonPressed = blocks;
            _radii.ButtonPressed = radii;
            _heights.ButtonPressed = heights;
            _picks.ButtonPressed = picks;
            _applying = false;
        }

        /// <summary>
        /// 当前勾选状态——根节点据此驱动视口，冒烟据此断言界面真实态。
        /// </summary>
        /// <returns>四层勾选状态。</returns>
        public (bool Blocks, bool Radii, bool Heights, bool Picks) Get_Layers()
        {
            return (_blocks.ButtonPressed, _radii.ButtonPressed, _heights.ButtonPressed, _picks.ButtonPressed);
        }

        /// <summary>
        /// 任一勾选框变更——统一出口，不在三个回调里各写一份。
        /// </summary>
        /// <param name="pressed">勾选态。</param>
        private void On_Toggled(bool pressed)
        {
            if (_applying == true)
            {
                return;
            }
            if (Layers_Changed != null)
            {
                Layers_Changed();
            }
        }
    }
}
