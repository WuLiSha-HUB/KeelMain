using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Keel_Editor_Core;
using Keel_Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>模式功能窗——当前模式的常驻界面（口径 → docs/editor-ui.md §五）。
    /// 本期「实体编辑」显示相机四参（焦点 / 距离 / 偏航 / 俯仰）并提供复位；「地形刷」为空壳（K113）；其余模式键只出占位文本（预留）；切模式即换内容。</summary>
    public partial class EDG_Page_Mode : PanelContainer
    {
        /// <summary>
        /// 模式标题。
        /// </summary>
        private Label _title = null!;

        /// <summary>
        /// 功能窗正文（相机四参或占位文本）。
        /// </summary>
        private Label _text = null!;

        /// <summary>
        /// 相机复位钮——只在实体编辑模式显示。
        /// </summary>
        private Button _reset = null!;

        /// <summary>
        /// 相机引用——实体编辑模式的功能窗数据源（由根节点注入）。
        /// </summary>
        private EDG_Camera_Orbit? _camera;

        /// <summary>
        /// 当前模式键。
        /// </summary>
        private string _mode = string.Empty;

        /// <summary>
        /// 上次刷新的相机四参——逐帧比对，变了才重写文本。
        /// </summary>
        private KGV_Camera_State _last;

        /// <summary>
        /// 上次值是否有效——首次刷新前为 false。
        /// </summary>
        private bool _has_last;

        /// <summary>
        /// 属性状态——地形刷模式的数据源（当前层 + 三层各自保留的目标值 · K123）。
        /// </summary>
        private ED_Map_Prop? _prop;

        /// <summary>
        /// 地图只读面——回显把地形编号翻成地形键。
        /// </summary>
        private I_Map? _map;

        /// <summary>
        /// 属性区容器——只在原地形刷模式显示。
        /// </summary>
        private Control _prop_box = null!;

        /// <summary>
        /// 属性层钮·通行。
        /// </summary>
        private Button _prop_pass = null!;

        /// <summary>
        /// 属性层钮·地形。
        /// </summary>
        private Button _prop_terrain = null!;

        /// <summary>
        /// 属性层钮·高度。
        /// </summary>
        private Button _prop_height = null!;

        /// <summary>
        /// 值输入框——录入即拒：非法文本回滚到当前层保留值。
        /// </summary>
        private LineEdit _prop_value = null!;

        /// <summary>
        /// 回显标签——属性层 + 值 + 名字。
        /// </summary>
        private Label _prop_echo = null!;

        /// <summary>
        /// 笔刷类型钮表——16 个笔刷类型各自一键（K127）。
        /// </summary>
        private readonly Dictionary<ED_Map_Brush_Type, Button> _brush_buttons = new Dictionary<ED_Map_Brush_Type, Button>();

        /// <summary>
        /// 笔刷回显标签——当前笔刷类型文本（K127）。
        /// </summary>
        private Label _brush_echo = null!;

        /// <summary>
        /// 回滚中——程序改控件文本时不再触发值判定（防自激）。
        /// </summary>
        private bool _prop_reverting;

        /// <summary>
        /// 进入场景树——取预置节点并接复位钮与属性区信号。
        /// </summary>
        public override void _Ready()
        {
            _title = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Title");
            _text = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Text");
            _reset = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Reset");
            _reset.Pressed += On_Reset_Pressed;
            _prop_box = GetNode<Control>("EDG_Mode_Box/EDG_Mode_Prop");
            _prop_pass = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Pass");
            _prop_terrain = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Terrain");
            _prop_height = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Height");
            _prop_value = GetNode<LineEdit>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Value");
            _prop_echo = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Echo");
            _prop_pass.Pressed += On_Prop_Pass_Pressed;
            _prop_terrain.Pressed += On_Prop_Terrain_Pressed;
            _prop_height.Pressed += On_Prop_Height_Pressed;
            _prop_value.TextChanged += On_Prop_Value_Changed;
            _brush_echo = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush_Echo");
            int brush_max = (int)ED_Map_Brush_Type.Rect_7_7;
            for (int code = 0; code <= brush_max; code = code + 1)
            {
                ED_Map_Brush_Type type = (ED_Map_Brush_Type)code;
                Button brush_button = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush/EDG_Mode_Prop_Brush_" + type.ToString());
                brush_button.Pressed += delegate { On_Brush_Type_Pressed(type); };
                _brush_buttons[type] = brush_button;
            }
            _prop_box.Visible = false;
            Refresh();
        }

        /// <summary>
        /// 绑定属性状态与地图只读面——地形刷功能窗的数据源（K123）；绑定后立即刷新。
        /// </summary>
        /// <param name="prop">属性状态。</param>
        /// <param name="map">地图只读面（地形键回显用）。</param>
        public void Bind_Prop(ED_Map_Prop prop, I_Map map)
        {
            _prop = prop;
            _map = map;
            Refresh_Prop();
        }

        /// <summary>
        /// 绑定相机——功能窗的数据源；绑定后立即刷新。
        /// </summary>
        /// <param name="camera">轨道相机。</param>
        public void Bind_Camera(EDG_Camera_Orbit camera)
        {
            _camera = camera;
            _has_last = false;
            Refresh();
        }

        /// <summary>切模式——换标题与正文（实体编辑模式出四参 + 复位钮，地形刷出空壳文本，其余出占位文本）。</summary>
        /// <param name="key">模式键。</param>
        public void Set_Mode(string key)
        {
            _mode = key;
            if (string.Equals(_mode, "entity_change", StringComparison.Ordinal) == true)
            {
                _title.Text = "实体编辑";
                _reset.Visible = true;
                _prop_box.Visible = false;
            }
            else if (string.Equals(_mode, "brush", StringComparison.Ordinal) == true)
            {
                _title.Text = "地形刷";
                _reset.Visible = false;
                _prop_box.Visible = true;
            }
            else
            {
                _title.Text = _mode;
                _reset.Visible = false;
                _prop_box.Visible = false;
            }
            _has_last = false;
            Refresh();
        }

        /// <summary>
        /// 读当前模式键——冒烟据此断言「切模式即换功能窗」。
        /// </summary>
        /// <returns>模式键。</returns>
        public string Get_Mode()
        {
            return _mode;
        }

        /// <summary>刷新正文——实体编辑模式写相机四参，地形刷写空壳文本，其余模式写占位文本。</summary>
        public void Refresh()
        {
            if (string.Equals(_mode, "brush", StringComparison.Ordinal) == true)
            {
                _text.Text = "笔刷类型 ｜ 点 · 圆 1..8 · 矩形 7 组";
                Refresh_Prop();
                return;
            }
            if (string.Equals(_mode, "entity_change", StringComparison.Ordinal) == false)
            {
                _text.Text = "模式「" + _mode + "」预留——功能窗未实现";
                return;
            }
            if (_camera == null)
            {
                _text.Text = "相机未绑定";
                return;
            }
            KGV_Camera_State state = _camera.Get_State();
            _last = state;
            _has_last = true;
            _text.Text = "焦点 " + Format_Units(state.Focus_X) + ", " + Format_Units(state.Focus_Y)
                + "\n距离 " + Format_Units(state.Distance)
                + "\n偏航 " + Format_Degree(state.Yaw)
                + "\n俯仰 " + Format_Degree(state.Pitch);
        }

        /// <summary>
        /// 逐帧比对相机四参——变了才刷新正文（未变不重写文本）。
        /// </summary>
        /// <param name="delta">帧间隔（未用）。</param>
        public override void _Process(double delta)
        {
            if (_camera == null || string.Equals(_mode, "entity_change", StringComparison.Ordinal) == false)
            {
                return;
            }
            KGV_Camera_State state = _camera.Get_State();
            if (_has_last == true && state.Focus_X == _last.Focus_X && state.Focus_Y == _last.Focus_Y
                && state.Distance == _last.Distance && state.Yaw == _last.Yaw && state.Pitch == _last.Pitch)
            {
                return;
            }
            Refresh();
        }

        /// <summary>
        /// 刷新属性区——三钮高亮、输入框回填当前层值、回显文本（K123）。
        /// </summary>
        private void Refresh_Prop()
        {
            if (_prop == null)
            {
                return;
            }
            ED_Map_Layer layer = _prop.Get_Layer();
            _prop_pass.ButtonPressed = layer == ED_Map_Layer.Pass;
            _prop_terrain.ButtonPressed = layer == ED_Map_Layer.Terrain;
            _prop_height.ButtonPressed = layer == ED_Map_Layer.Height;
            int value = _prop.Get_Value();
            string text = value.ToString(CultureInfo.InvariantCulture);
            _prop_reverting = true;
            if (string.Equals(_prop_value.Text, text, StringComparison.Ordinal) == false)
            {
                _prop_value.Text = text;
            }
            _prop_reverting = false;
            _prop_echo.Text = Format_Echo(layer, value);
            Refresh_Brush_Prop();
        }

        /// <summary>
        /// 回显文本——属性层 + 值 + 名字（地形键 / 通行等级名）；口径 → docs/editor.md §14.3。
        /// </summary>
        /// <param name="layer">属性层。</param>
        /// <param name="value">当前层的目标值。</param>
        /// <returns>回显文本。</returns>
        private string Format_Echo(ED_Map_Layer layer, int value)
        {
            if (layer == ED_Map_Layer.Pass)
            {
                return "通行 ｜ " + value + "（" + Format_Pass_Name(value) + "）";
            }
            if (layer == ED_Map_Layer.Terrain)
            {
                string key = "未铺设";
                I_Map? map = _map;
                if (value > 0 && map != null)
                {
                    key = map.Get_Terrain_Key(value);
                }
                return "地形 ｜ " + value + "（" + key + "）";
            }
            return "高度 ｜ " + value;
        }

        /// <summary>
        /// 通行等级名——四值穷尽（口径 → `Pass_Level`）。
        /// </summary>
        /// <param name="level">通行等级值。</param>
        /// <returns>中文名。</returns>
        private static string Format_Pass_Name(int level)
        {
            if (level == 1)
            {
                return "不可步行";
            }
            if (level == 2)
            {
                return "不可飞行";
            }
            if (level == 3)
            {
                return "不可存在";
            }
            return "自由";
        }

        /// <summary>
        /// 刷新笔刷区——16 钮独占高亮 + 回显文本（K127）。
        /// </summary>
        private void Refresh_Brush_Prop()
        {
            if (_prop == null)
            {
                return;
            }
            ED_Map_Brush_Type current = _prop.Get_Brush_Type();
            int brush_max = (int)ED_Map_Brush_Type.Rect_7_7;
            for (int code = 0; code <= brush_max; code = code + 1)
            {
                ED_Map_Brush_Type type = (ED_Map_Brush_Type)code;
                if (_brush_buttons.ContainsKey(type) == true)
                {
                    _brush_buttons[type].ButtonPressed = type == current;
                }
            }
            _brush_echo.Text = Format_Brush_Echo(current);
        }

        /// <summary>
        /// 笔刷类型钮按下——写属性状态并刷新独占高亮与回显。
        /// </summary>
        /// <param name="type">目标笔刷类型。</param>
        private void On_Brush_Type_Pressed(ED_Map_Brush_Type type)
        {
            if (_prop == null)
            {
                return;
            }
            if (_prop.Set_Brush_Type(type) == false)
            {
                GD.PushWarning("地形刷笔刷 ｜ 未知笔刷类型 ｜ " + (int)type);
            }
            Refresh_Brush_Prop();
        }

        /// <summary>
        /// 笔刷回显文本——点 · 圆 ｜ 半径 N · 矩形 ｜ W×H（K127）。
        /// </summary>
        /// <param name="type">笔刷类型。</param>
        /// <returns>回显文本。</returns>
        private static string Format_Brush_Echo(ED_Map_Brush_Type type)
        {
            int code = (int)type;
            if (type == ED_Map_Brush_Type.Point)
            {
                return "点";
            }
            if (code >= (int)ED_Map_Brush_Type.Circle_1 && code <= (int)ED_Map_Brush_Type.Circle_8)
            {
                return "圆 ｜ 半径 " + code;
            }
            if (type == ED_Map_Brush_Type.Rect_3_3)
            {
                return "矩形 ｜ 3×3";
            }
            if (type == ED_Map_Brush_Type.Rect_3_5)
            {
                return "矩形 ｜ 3×5";
            }
            if (type == ED_Map_Brush_Type.Rect_5_3)
            {
                return "矩形 ｜ 5×3";
            }
            if (type == ED_Map_Brush_Type.Rect_5_5)
            {
                return "矩形 ｜ 5×5";
            }
            if (type == ED_Map_Brush_Type.Rect_3_7)
            {
                return "矩形 ｜ 3×7";
            }
            if (type == ED_Map_Brush_Type.Rect_7_3)
            {
                return "矩形 ｜ 7×3";
            }
            if (type == ED_Map_Brush_Type.Rect_7_7)
            {
                return "矩形 ｜ 7×7";
            }
            return "未知";
        }

        /// <summary>
        /// 属性层钮·通行——切到通行层并刷新回显。
        /// </summary>
        private void On_Prop_Pass_Pressed()
        {
            On_Prop_Layer_Pressed(ED_Map_Layer.Pass);
        }

        /// <summary>
        /// 属性层钮·地形——切到地形层并刷新回显。
        /// </summary>
        private void On_Prop_Terrain_Pressed()
        {
            On_Prop_Layer_Pressed(ED_Map_Layer.Terrain);
        }

        /// <summary>
        /// 属性层钮·高度——切到高度层并刷新回显。
        /// </summary>
        private void On_Prop_Height_Pressed()
        {
            On_Prop_Layer_Pressed(ED_Map_Layer.Height);
        }

        /// <summary>
        /// 切属性层——写属性状态并刷新界面（三钮互斥高亮由 <see cref="Refresh_Prop"/> 统一设态）。
        /// </summary>
        /// <param name="layer">目标属性层。</param>
        private void On_Prop_Layer_Pressed(ED_Map_Layer layer)
        {
            if (_prop == null)
            {
                return;
            }
            if (_prop.Set_Layer(layer) == false)
            {
                GD.PushWarning("地形刷属性 ｜ 未知属性层 ｜ " + (int)layer);
            }
            Refresh_Prop();
        }

        /// <summary>
        /// 值输入框文本变化——录入即拒：非整数或值域外即回滚到当前层保留值并出声；合法即写入并刷新回显。
        /// 高度层允许负号输入中（"-" 暂不判，等后续字符）。
        /// </summary>
        /// <param name="new_text">新文本。</param>
        private void On_Prop_Value_Changed(string new_text)
        {
            if (_prop_reverting == true)
            {
                return;
            }
            if (_prop == null)
            {
                return;
            }
            ED_Map_Layer layer = _prop.Get_Layer();
            int parsed = 0;
            if (int.TryParse(new_text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) == false)
            {
                if (layer == ED_Map_Layer.Height && string.Equals(new_text, "-", StringComparison.Ordinal) == true)
                {
                    return;
                }
                Revert_Prop_Value("非整数输入已拒绝 ｜ " + new_text);
                return;
            }
            if (_prop.Set_Value(parsed) == false)
            {
                Revert_Prop_Value("值域外输入已拒绝 ｜ " + new_text);
                return;
            }
            Refresh_Prop();
        }

        /// <summary>
        /// 回填当前层保留值并出声——录入被拒时用。
        /// </summary>
        /// <param name="reason">拒绝原因（进日志）。</param>
        private void Revert_Prop_Value(string reason)
        {
            GD.PushWarning("地形刷属性 ｜ " + reason);
            _prop_reverting = true;
            if (_prop != null)
            {
                _prop_value.Text = _prop.Get_Value().ToString(CultureInfo.InvariantCulture);
            }
            _prop_reverting = false;
        }

        /// <summary>
        /// 复位钮——相机四参回初值（距离 500 米 · 俯仰 30 度 · 偏航 0 度 · 焦点地图中心）。
        /// </summary>
        private void On_Reset_Pressed()
        {
            if (_camera == null)
            {
                return;
            }
            _camera.Set_State(KGV_Camera_State.Create_Default(0, 0));
            _has_last = false;
            Refresh();
        }

        /// <summary>
        /// 长度文本——定点 ×1000 换回引擎单位显示（最多三位小数）。
        /// </summary>
        /// <param name="fixed_value">定点值。</param>
        /// <returns>文本。</returns>
        private static string Format_Units(int fixed_value)
        {
            return (fixed_value / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 角度文本——千分之一度换回度显示。
        /// </summary>
        /// <param name="fixed_degree">定点角度。</param>
        /// <returns>文本。</returns>
        private static string Format_Degree(int fixed_degree)
        {
            return (fixed_degree / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "°";
        }
    }
}
