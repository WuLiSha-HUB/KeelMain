using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 视口下缘勾选条——渲染开关按模式分组的三项界面入口：地形网格 / 阻挡格 / 非地形总开关
    /// （口径 → docs/editor-ui.md §六；K137）。非地形总开关同开同关装饰物实例 + 半径 + 高度 + 点击盒；
    /// 勾选即显、不勾即隐，默认随模式（由根节点在切模式时写入）。说明文字走悬停浮层
    /// <see cref="EDG_Tip"/>，不再占独立区域。真正改视口由根节点转给 <see cref="EDG_World"/>。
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
        /// 地形网格勾选框。
        /// </summary>
        private CheckBox _terrain = null!;

        /// <summary>
        /// 阻挡格勾选框。
        /// </summary>
        private CheckBox _blocks = null!;

        /// <summary>
        /// 非地形总开关勾选框——同开同关装饰物实例 + 半径 + 高度 + 点击盒。
        /// </summary>
        private CheckBox _non_terrain = null!;

        /// <summary>
        /// 程序化设值中——抑制回发事件，避免「设值 → 事件 → 再设值」回环。
        /// </summary>
        private bool _applying;

        /// <summary>
        /// 接线是否完成——冒烟读它。
        /// </summary>
        private bool _wired;

        /// <summary>
        /// 地形网格勾选项的悬停说明——文字只在本类内，与说明语义同源。
        /// </summary>
        private const string Tip_Terrain = "地形网格 ｜ 逻辑格正交网格线：顶点高度";

        /// <summary>
        /// 阻挡格勾选项的悬停说明。
        /// </summary>
        private const string Tip_Blocks = "阻挡格 ｜ 硬对照：地图通行等级图（子格 4×4）";

        /// <summary>
        /// 非地形总开关的悬停说明。
        /// </summary>
        private const string Tip_Non_Terrain = "非地形 ｜ 装饰物实例 + 半径 + 高度 + 点击盒";

        /// <summary>
        /// 进入场景树：取三个勾选框（tscn 预置）并接线。
        /// </summary>
        public override void _Ready()
        {
            _terrain = GetNode<CheckBox>("EDG_Debug_Terrain");
            _blocks = GetNode<CheckBox>("EDG_Debug_Blocks");
            _non_terrain = GetNode<CheckBox>("EDG_Debug_Non_Terrain");
            _terrain.Toggled += On_Toggled;
            _blocks.Toggled += On_Toggled;
            _non_terrain.Toggled += On_Toggled;
            _terrain.MouseEntered += delegate { Show_Hover_Tip(Tip_Terrain); };
            _blocks.MouseEntered += delegate { Show_Hover_Tip(Tip_Blocks); };
            _non_terrain.MouseEntered += delegate { Show_Hover_Tip(Tip_Non_Terrain); };
            _terrain.MouseExited += delegate { Hide_Hover_Tip(); };
            _blocks.MouseExited += delegate { Hide_Hover_Tip(); };
            _non_terrain.MouseExited += delegate { Hide_Hover_Tip(); };
            _wired = true;
        }

        /// <summary>
        /// 按给定状态设置三个勾选框——程序化设值不回发事件，调用方自行应用一次。
        /// </summary>
        /// <param name="terrain">地形网格。</param>
        /// <param name="blocks">阻挡格。</param>
        /// <param name="non_terrain">非地形总开关（装饰物实例 + 半径 + 高度 + 点击盒）。</param>
        public void Set_Layers(bool terrain, bool blocks, bool non_terrain)
        {
            _applying = true;
            _terrain.ButtonPressed = terrain;
            _blocks.ButtonPressed = blocks;
            _non_terrain.ButtonPressed = non_terrain;
            _applying = false;
        }

        /// <summary>
        /// 当前勾选状态——根节点据此驱动视口，冒烟据此断言界面真实态。
        /// </summary>
        /// <returns>三组勾选状态。</returns>
        public (bool Terrain, bool Blocks, bool Non_Terrain) Get_Layers()
        {
            return (_terrain.ButtonPressed, _blocks.ButtonPressed, _non_terrain.ButtonPressed);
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
        /// 任一勾选框变更——统一出口，不在三个回调里各写一份。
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
