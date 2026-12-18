using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 视口下缘勾选条——五层事实对照的界面开关：阻挡格 / 半径 / 高度 / 点击盒 / 地形网格
    /// （口径 → docs/editor-ui.md §六）。勾选即显、不勾即隐，默认全不勾；说明文字走悬停浮层
    /// <see cref="EDG_Tip"/>，不再占独立区域。真正改视口由根节点转给 <see cref="EDG_World"/>。
    /// E1 的半径取类型参数（声明对照），不等于碰撞验证通过。
    /// </summary>
    public partial class EDG_View_Toggle_Bar : HBoxContainer
    {
        /// <summary>
        /// 悬停浮层——由根节点注入（未注入时不出浮层，勾选照常）。
        /// </summary>
        public EDG_Tip? Tip
        {
            get;
            set;
        }

        /// <summary>
        /// 勾选状态变更——根节点接管后转给视口；程序化设值不触发。
        /// </summary>
        public Action? Layers_Changed
        {
            get;
            set;
        }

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
        /// 地形网格线勾选框。
        /// </summary>
        private CheckBox _terrain = null!;

        /// <summary>
        /// 程序化设值中——抑制回发事件，避免「设值 → 事件 → 再设值」回环。
        /// </summary>
        private bool _applying;

        /// <summary>
        /// 接线是否完成——冒烟读它。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 四个勾选项的悬停说明——文字只在本类内，与说明语义同源。
        /// </summary>
        private const string Tip_Blocks = "阻挡格 ｜ 硬对照：地图通行等级图（子格 4×4）";

        /// <summary>
        /// 半径勾选项的悬停说明。
        /// </summary>
        private const string Tip_Radii = "半径 ｜ 硬对照：取类型参数 radius（声明对照）";

        /// <summary>
        /// 高度勾选项的悬停说明。
        /// </summary>
        private const string Tip_Heights = "高度 ｜ 软对照：逻辑侧从不消费 height";

        /// <summary>
        /// 点击盒勾选项的悬停说明。
        /// </summary>
        private const string Tip_Picks = "点击盒 ｜ 取类型参数 pick_shape / pick_radius / pick_height";

        /// <summary>
        /// 地形网格勾选项的悬停说明。
        /// </summary>
        private const string Tip_Terrain = "地形网格 ｜ 逻辑格正交网格线：顶点高度";

        /// <summary>
        /// 进入场景树：取五个勾选框（tscn 预置）并接线。
        /// </summary>
        public override void _Ready()
        {
            _blocks = GetNode<CheckBox>("EDG_Debug_Blocks");
            _radii = GetNode<CheckBox>("EDG_Debug_Radii");
            _heights = GetNode<CheckBox>("EDG_Debug_Heights");
            _picks = GetNode<CheckBox>("EDG_Debug_Picks");
            _terrain = GetNode<CheckBox>("EDG_Debug_Terrain");
            _blocks.Toggled += On_Toggled;
            _radii.Toggled += On_Toggled;
            _heights.Toggled += On_Toggled;
            _picks.Toggled += On_Toggled;
            _terrain.Toggled += On_Toggled;
            _blocks.MouseEntered += delegate { Show_Hover_Tip(Tip_Blocks); };
            _radii.MouseEntered += delegate { Show_Hover_Tip(Tip_Radii); };
            _heights.MouseEntered += delegate { Show_Hover_Tip(Tip_Heights); };
            _picks.MouseEntered += delegate { Show_Hover_Tip(Tip_Picks); };
            _terrain.MouseEntered += delegate { Show_Hover_Tip(Tip_Terrain); };
            _blocks.MouseExited += delegate { Hide_Hover_Tip(); };
            _radii.MouseExited += delegate { Hide_Hover_Tip(); };
            _heights.MouseExited += delegate { Hide_Hover_Tip(); };
            _picks.MouseExited += delegate { Hide_Hover_Tip(); };
            _terrain.MouseExited += delegate { Hide_Hover_Tip(); };
            _wired = true;
        }

        /// <summary>
        /// 按给定状态设置五个勾选框——程序化设值不回发事件，调用方自行应用一次。
        /// </summary>
        /// <param name="blocks">阻挡格。</param>
        /// <param name="radii">半径圆柱。</param>
        /// <param name="heights">高度线框。</param>
        /// <param name="picks">点击盒线框。</param>
        /// <param name="terrain">地形网格线。</param>
        public void Set_Layers(bool blocks, bool radii, bool heights, bool picks, bool terrain)
        {
            _applying = true;
            _blocks.ButtonPressed = blocks;
            _radii.ButtonPressed = radii;
            _heights.ButtonPressed = heights;
            _picks.ButtonPressed = picks;
            _terrain.ButtonPressed = terrain;
            _applying = false;
        }

        /// <summary>
        /// 当前勾选状态——根节点据此驱动视口，冒烟据此断言界面真实态。
        /// </summary>
        /// <returns>五层勾选状态。</returns>
        public (bool Blocks, bool Radii, bool Heights, bool Picks, bool Terrain) Get_Layers()
        {
            return (_blocks.ButtonPressed, _radii.ButtonPressed, _heights.ButtonPressed, _picks.ButtonPressed, _terrain.ButtonPressed);
        }

        /// <summary>
        /// 接线是否完成——冒烟在勾选条段首读它。
        /// </summary>
        /// <returns>已接线返回 true。</returns>
        public bool Is_Wired()
        {
            return _wired;
        }

        /// <summary>
        /// 任一勾选框变更——统一出口，不在四个回调里各写一份。
        /// </summary>
        /// <param name="pressed">勾选态。</param>
        private void On_Toggled(bool pressed)
        {
            if (_applying == true)
            {
                return;
            }
            Action? handler = Layers_Changed;
            if (handler == null)
            {
                return;
            }
            handler();
        }

        /// <summary>
        /// 悬停进勾选项——把说明交给浮层并摆在勾选条上方。
        /// </summary>
        /// <param name="text">说明文本。</param>
        private void Show_Hover_Tip(string text)
        {
            if (Tip == null)
            {
                return;
            }
            Vector2 at = GlobalPosition + new Vector2(8.0f, -32.0f);
            Tip.Show_Tip(text, at);
        }

        /// <summary>
        /// 悬停离开勾选项——收起浮层。
        /// </summary>
        private void Hide_Hover_Tip()
        {
            if (Tip == null)
            {
                return;
            }
            Tip.Hide_Tip();
        }
    }
}
