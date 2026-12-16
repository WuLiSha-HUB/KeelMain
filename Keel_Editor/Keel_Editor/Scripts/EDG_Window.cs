using Godot;
using Keel_Editor_Core;

namespace Keel_Editor
{
    /// <summary>
    /// 窗口壳——自绘标题栏 / 关闭钮 / 拖动 / 内容槽（口径 → docs/editor-ui.md §二 / §四）。
    /// 壳结构预置在 EDG_Window.tscn；条目按钮按规格生成（数量无上限，无法预置）。
    /// 关闭 = 隐藏（保内容与尺寸），不销毁；销毁归注册表统一处置。
    /// 弹出位置归注册表（每次打开落在鼠标点）；本类不落盘、不报位置事件。
    /// 置顶 = always_on_top（tscn 预置）——点击主窗压不住弹窗；不用 transient（Windows 非 exclusive 的 transient 不改 z 序）。
    /// </summary>
    public partial class EDG_Window : Window
    {
        /// <summary>
        /// 窗口键——规格注入后固定。
        /// </summary>
        private string _window_key = string.Empty;

        /// <summary>
        /// 标题栏——承接拖动。
        /// </summary>
        private HBoxContainer _title_bar = null!;

        /// <summary>
        /// 标题文本。
        /// </summary>
        private Label _title = null!;

        /// <summary>
        /// 关闭钮。
        /// </summary>
        private Button _close = null!;

        /// <summary>
        /// 内容槽——条目按钮的容器。
        /// </summary>
        private VBoxContainer _items = null!;

        /// <summary>
        /// 进入场景树——取预置节点并接信号（壳节点不重建）。
        /// </summary>
        public override void _Ready()
        {
            _title_bar = GetNode<HBoxContainer>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Title_Bar");
            _title = GetNode<Label>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Title_Bar/EDG_Window_Title");
            _close = GetNode<Button>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Title_Bar/EDG_Window_Close");
            _items = GetNode<VBoxContainer>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items");
            _close.Pressed += On_Close_Pressed;
            _title_bar.GuiInput += On_Title_Bar_Gui_Input;
        }

        /// <summary>
        /// 按规格装配——标题、条目与尺寸（位置由注册表按鼠标点另设）。
        /// </summary>
        /// <param name="spec">窗口规格。</param>
        public void Bind_Spec(ED_Window_Spec spec)
        {
            _window_key = spec.Key;
            Title = spec.Title;
            _title.Text = spec.Title;
            Set_Items(spec.Items);
            Size = new Vector2I(spec.Width, spec.Height);
        }

        /// <summary>
        /// 重传条目——条目区重建，壳不重建（内容更新的唯一入口）。
        /// </summary>
        /// <param name="items">条目列表。</param>
        public void Set_Items(ED_Window_Item[] items)
        {
            for (int i = _items.GetChildCount() - 1; i >= 0; i = i - 1)
            {
                Node child = _items.GetChild(i);
                _items.RemoveChild(child);
                child.QueueFree();
            }
            for (int i = 0; i < items.Length; i = i + 1)
            {
                ED_Window_Item item = items[i];
                Button button = new Button();
                button.Text = item.Text;
                button.Disabled = item.Enabled == false;
                button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                button.Pressed += delegate { On_Item_Pressed(item); };
                _items.AddChild(button);
            }
        }

        /// <summary>
        /// 换自定义内容——清空条目区并挂入调用方给的内容节点（壳不重建）。
        /// </summary>
        /// <param name="content">内容节点（如参数编辑器）。</param>
        public void Set_Content(Control content)
        {
            for (int i = _items.GetChildCount() - 1; i >= 0; i = i - 1)
            {
                Node child = _items.GetChild(i);
                _items.RemoveChild(child);
                child.QueueFree();
            }
            if (content == null)
            {
                return;
            }
            content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
            _items.AddChild(content);
        }

        /// <summary>
        /// 读窗口键——注册表按它对位。
        /// </summary>
        /// <returns>窗口键。</returns>
        public string Get_Window_Key()
        {
            return _window_key;
        }

        /// <summary>
        /// 读窗口位置尺寸。
        /// </summary>
        /// <returns>位置尺寸。</returns>
        public ED_Window_Rect Get_Window_Rect()
        {
            ED_Window_Rect rect = new ED_Window_Rect();
            rect.X = Position.X;
            rect.Y = Position.Y;
            rect.Width = Size.X;
            rect.Height = Size.Y;
            return rect;
        }

        /// <summary>
        /// 写窗口位置尺寸——注册表按鼠标点定位时用；不报变化事件。
        /// </summary>
        /// <param name="rect">位置尺寸。</param>
        public void Set_Window_Rect(ED_Window_Rect rect)
        {
            Position = new Vector2I(rect.X, rect.Y);
            Size = new Vector2I(rect.Width, rect.Height);
        }

        /// <summary>
        /// 条目被点击——转发给该条目的回调（空回调不出声）。
        /// </summary>
        /// <param name="item">被点击的条目。</param>
        private void On_Item_Pressed(ED_Window_Item item)
        {
            ED_Window_Content_Delegate? command = item.Command;
            if (command == null)
            {
                return;
            }
            command(item.Key);
        }

        /// <summary>
        /// 关闭钮被点击——隐藏窗口（保内容与尺寸），不销毁。
        /// </summary>
        private void On_Close_Pressed()
        {
            Hide();
        }

        /// <summary>
        /// 标题栏按下左键——启动窗口拖动（自绘壳的拖动由窗口自身承担）。
        /// </summary>
        /// <param name="event">输入事件。</param>
        private void On_Title_Bar_Gui_Input(InputEvent @event)
        {
            if (@event is InputEventMouseButton == false)
            {
                return;
            }
            InputEventMouseButton mouse = (InputEventMouseButton)@event;
            if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed == true)
            {
                StartDrag();
            }
        }
    }
}
