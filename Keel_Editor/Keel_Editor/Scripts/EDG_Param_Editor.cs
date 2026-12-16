using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Type_Row = Keel_Editor_Core.ED_Edit_Model.Type_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 类型参数编辑器——次级窗口内容（VBox：参数行列表 + 手动「应用」钮；口径 → docs/editor-ui.md §七）。
    /// 应用 = 统一路径：Core 模型改值 → 受影响面最小校验 → 落盘 → 视口重建，全经 <see cref="EDG_Edit_Ctrl.Apply_Params"/>。
    /// 数据编辑与编辑态无关——不走编辑态开关（编辑态只管视口操作）。
    /// </summary>
    public partial class EDG_Param_Editor : VBoxContainer
    {
        /// <summary>
        /// 编辑模型——参数键与值都从它读。
        /// </summary>
        private ED_Edit_Model? _model;

        /// <summary>
        /// 编辑控制器——应用动作的唯一出口。
        /// </summary>
        private EDG_Edit_Ctrl? _edit;

        /// <summary>
        /// 类型号。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 参数行容器。
        /// </summary>
        private VBoxContainer? _rows_box;

        /// <summary>
        /// 应用钮。
        /// </summary>
        private Button? _apply_button;

        /// <summary>
        /// 参数行——顺序与模型参数表一致。
        /// </summary>
        private readonly List<EDG_Param_Row> _rows = new List<EDG_Param_Row>();

        /// <summary>
        /// 装配编辑器——建行列表与应用钮，接上应用信号。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <param name="edit">编辑控制器。</param>
        public void Configure(ED_Edit_Model model, int type_id, EDG_Edit_Ctrl edit)
        {
            _model = model;
            _type_id = type_id;
            _edit = edit;
            _rows_box = new VBoxContainer();
            _rows_box.Name = "EDG_Param_Rows";
            _rows_box.SizeFlagsVertical = SizeFlags.ExpandFill;
            AddChild(_rows_box);
            _apply_button = new Button();
            _apply_button.Name = "EDG_Param_Apply";
            _apply_button.Text = "应用";
            _apply_button.Pressed += On_Apply_Pressed;
            AddChild(_apply_button);
            Build_Rows();
        }

        /// <summary>
        /// 按模型重建参数行——类型参数条数或键变化后走它。
        /// </summary>
        private void Build_Rows()
        {
            if (_rows_box == null)
            {
                return;
            }
            for (int i = _rows_box.GetChildCount() - 1; i >= 0; i = i - 1)
            {
                Node child = _rows_box.GetChild(i);
                _rows_box.RemoveChild(child);
                child.QueueFree();
            }
            _rows.Clear();
            if (_model == null)
            {
                GD.PushWarning("参数编辑器 ｜ 编辑模型为空");
                return;
            }
            Type_Row? row = _model.Get_Type(_type_id);
            if (row == null)
            {
                GD.PushWarning("参数编辑器 ｜ 类型号未登记 ｜ " + _type_id);
                return;
            }
            for (int i = 0; i < row.Params.Count; i = i + 1)
            {
                EDG_Param_Row param_row = new EDG_Param_Row();
                param_row.Name = "EDG_Param_Row_" + row.Params[i].Key;
                param_row.Bind_Param(row.Params[i]);
                param_row.Value_Rejected = On_Row_Value_Rejected;
                _rows_box.AddChild(param_row);
                _rows.Add(param_row);
            }
        }

        /// <summary>
        /// 按模型原值刷新每行——模型侧值被改过后走它（不重建行）。
        /// </summary>
        public void Refresh()
        {
            if (_model == null)
            {
                return;
            }
            Type_Row? row = _model.Get_Type(_type_id);
            if (row == null)
            {
                return;
            }
            for (int i = 0; i < _rows.Count && i < row.Params.Count; i = i + 1)
            {
                _rows[i].Set_Value_Text(row.Params[i].Value_Text);
            }
        }

        /// <summary>
        /// 读类型号。
        /// </summary>
        /// <returns>类型号。</returns>
        public int Get_Type_Id()
        {
            return _type_id;
        }

        /// <summary>
        /// 参数行数——冒烟断言「行数 == 参数数」读它。
        /// </summary>
        /// <returns>行数。</returns>
        public int Get_Row_Count()
        {
            return _rows.Count;
        }

        /// <summary>
        /// 按序号取参数行——越界返回 null。
        /// </summary>
        /// <param name="index">行序号。</param>
        /// <returns>参数行；越界为 null。</returns>
        public EDG_Param_Row? Get_Row(int index)
        {
            if (index < 0 || index >= _rows.Count)
            {
                return null;
            }
            return _rows[index];
        }

        /// <summary>
        /// 「应用」钮被按下——收集每行的键与值，交编辑控制器走统一应用链。
        /// </summary>
        private void On_Apply_Pressed()
        {
            if (_edit == null)
            {
                GD.PushWarning("参数编辑器 ｜ 编辑控制器缺失");
                return;
            }
            string[] keys = new string[_rows.Count];
            string[] values = new string[_rows.Count];
            for (int i = 0; i < _rows.Count; i = i + 1)
            {
                keys[i] = _rows[i].Get_Param_Key();
                values[i] = _rows[i].Get_Value_Text();
            }
            ED_Edit_Result result = _edit.Apply_Params(_type_id, keys, values);
            if (result == ED_Edit_Result.Save_OK)
            {
                Refresh();
            }
        }

        /// <summary>
        /// 某行录入被拒——出声并留痕，值已回滚。
        /// </summary>
        /// <param name="param_key">参数键。</param>
        private void On_Row_Value_Rejected(string param_key)
        {
            GD.PushWarning("参数录入被拒 ｜ 值非法或含保留字符 ｜ " + param_key);
            EDG_Log.Add(EDG_Log.Level_Warn, "参数录入被拒 ｜ " + param_key);
        }
    }
}
