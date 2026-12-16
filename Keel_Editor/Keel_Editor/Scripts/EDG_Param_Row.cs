using System;
using Godot;
using Keel_Editor_Core;
using Param_Row = Keel_Editor_Core.ED_Edit_Model.Param_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 参数行——参数编辑器的一行：参数键标签 + 输入控件（三形态：数值 `l` / `i` → LineEdit ·
    /// 布尔 `b` → CheckBox · 文本 `s` → LineEdit；口径 → docs/editor-ui.md §七）。
    /// 录入即拒：新文本不过 <see cref="ED_Edit_Model.Is_Valid_Param_Value"/> 即回滚到上一个合法值并出声。
    /// </summary>
    public partial class EDG_Param_Row : HBoxContainer
    {
        /// <summary>
        /// 录入被拒事件——参数为参数键；值已回滚，不改变模型。
        /// </summary>
        public Action<string>? Value_Rejected
        {
            get;
            set;
        }

        /// <summary>
        /// 参数键。
        /// </summary>
        private string _key = string.Empty;

        /// <summary>
        /// 类型字符（`l` / `i` / `b` / `s`）。
        /// </summary>
        private string _kind = string.Empty;

        /// <summary>
        /// 当前合法值文本——录入被拒时回滚到这个值。
        /// </summary>
        private string _value_text = string.Empty;

        /// <summary>
        /// 回滚中——程序改控件文本时不再触发拒绝判定（防自激）。
        /// </summary>
        private bool _reverting;

        /// <summary>
        /// 参数键标签。
        /// </summary>
        private Label? _label;

        /// <summary>
        /// 数值 / 文本形态的输入框。
        /// </summary>
        private LineEdit? _line_edit;

        /// <summary>
        /// 布尔形态的勾选框。
        /// </summary>
        private CheckBox? _check_box;

        /// <summary>
        /// 按参数行装配——接形态与输入控件，初始值取模型原文本。
        /// </summary>
        /// <param name="param">参数行。</param>
        public void Bind_Param(Param_Row param)
        {
            _key = param.Key;
            _kind = param.Kind;
            _value_text = param.Value_Text;
            _label = new Label();
            _label.Name = "EDG_Param_Label";
            _label.Text = param.Key + " · " + param.Kind;
            _label.CustomMinimumSize = new Vector2(140.0f, 0.0f);
            AddChild(_label);
            if (string.Equals(_kind, "b", StringComparison.Ordinal) == true)
            {
                _check_box = new CheckBox();
                _check_box.Name = "EDG_Param_Input";
                _check_box.ButtonPressed = string.Equals(_value_text, "true", StringComparison.Ordinal) == true;
                _check_box.Toggled += On_Check_Toggled;
                AddChild(_check_box);
                return;
            }
            _line_edit = new LineEdit();
            _line_edit.Name = "EDG_Param_Input";
            _line_edit.Text = _value_text;
            _line_edit.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _line_edit.TextChanged += On_Text_Changed;
            AddChild(_line_edit);
        }

        /// <summary>
        /// 读参数键。
        /// </summary>
        /// <returns>参数键。</returns>
        public string Get_Param_Key()
        {
            return _key;
        }

        /// <summary>
        /// 读类型字符。
        /// </summary>
        /// <returns>类型字符。</returns>
        public string Get_Param_Kind()
        {
            return _kind;
        }

        /// <summary>
        /// 读当前值文本——应用时取它，不用控件文本（回滚后两者一致）。
        /// </summary>
        /// <returns>值的文本形态。</returns>
        public string Get_Value_Text()
        {
            return _value_text;
        }

        /// <summary>
        /// 程序写值——非法值不写并出声，返回 false。
        /// </summary>
        /// <param name="text">目标值文本。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Value_Text(string text)
        {
            if (ED_Edit_Model.Is_Valid_Param_Value(_kind, text) == false)
            {
                Raise_Value_Rejected();
                return false;
            }
            _value_text = text;
            _reverting = true;
            if (_check_box != null)
            {
                _check_box.ButtonPressed = string.Equals(text, "true", StringComparison.Ordinal) == true;
            }
            if (_line_edit != null)
            {
                _line_edit.Text = text;
            }
            _reverting = false;
            return true;
        }

        /// <summary>
        /// 输入框文本变化——录入即拒：非法文本回滚到上一个合法值并出声。
        /// </summary>
        /// <param name="new_text">新文本。</param>
        private void On_Text_Changed(string new_text)
        {
            if (_reverting == true)
            {
                return;
            }
            if (ED_Edit_Model.Is_Valid_Param_Value(_kind, new_text) == false)
            {
                _reverting = true;
                if (_line_edit != null)
                {
                    _line_edit.Text = _value_text;
                }
                _reverting = false;
                Raise_Value_Rejected();
                return;
            }
            _value_text = new_text;
        }

        /// <summary>
        /// 布尔勾选框切换——取值文本固定 true / false。
        /// </summary>
        /// <param name="pressed">勾选态。</param>
        private void On_Check_Toggled(bool pressed)
        {
            if (_reverting == true)
            {
                return;
            }
            if (pressed == true)
            {
                _value_text = "true";
                return;
            }
            _value_text = "false";
        }

        /// <summary>
        /// 报出录入被拒——空订阅时不出声（行可独立存在）。
        /// </summary>
        private void Raise_Value_Rejected()
        {
            Action<string>? handler = Value_Rejected;
            if (handler == null)
            {
                return;
            }
            handler(_key);
        }
    }
}
