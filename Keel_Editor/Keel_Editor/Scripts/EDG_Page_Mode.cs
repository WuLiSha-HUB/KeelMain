using System;
using System.Globalization;
using Godot;
using Keel_Editor_Core;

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
        private ED_Camera_State _last;

        /// <summary>
        /// 上次值是否有效——首次刷新前为 false。
        /// </summary>
        private bool _has_last;

        /// <summary>
        /// 进入场景树——取预置节点并接复位钮信号。
        /// </summary>
        public override void _Ready()
        {
            _title = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Title");
            _text = GetNode<Label>("EDG_Mode_Box/EDG_Mode_Text");
            _reset = GetNode<Button>("EDG_Mode_Box/EDG_Mode_Reset");
            _reset.Pressed += On_Reset_Pressed;
            Refresh();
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
            }
            else if (string.Equals(_mode, "brush", StringComparison.Ordinal) == true)
            {
                _title.Text = "地形刷";
                _reset.Visible = false;
            }
            else
            {
                _title.Text = _mode;
                _reset.Visible = false;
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
                _text.Text = "地形刷 ｜ 属性层 · 值 · 笔刷形状与半径——后续阶段接入";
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
            ED_Camera_State state = _camera.Get_State();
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
            ED_Camera_State state = _camera.Get_State();
            if (_has_last == true && state.Focus_X == _last.Focus_X && state.Focus_Y == _last.Focus_Y
                && state.Distance == _last.Distance && state.Yaw == _last.Yaw && state.Pitch == _last.Pitch)
            {
                return;
            }
            Refresh();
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
            _camera.Set_State(ED_Camera_State.Create_Default(0, 0));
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
