using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Keel_Main;
using Type_Row = Keel_Editor_Core.ED_Edit_Model.Type_Row;
using Instance_Row = Keel_Editor_Core.ED_Edit_Model.Instance_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 类型面板——七类分组列类型键（K62），点选一行把该类型的全部摆放实例在视口内高亮。
    /// 槽位是 tscn 里预置的固定节点（每类 <see cref="Row_Slots"/> 行）：本类只改文本与显隐，
    /// 不建树、不改节点名；类型数超出槽位时出声，扩槽同步改 Main.tscn。
    /// </summary>
    public partial class EDG_Region_Types : EDG_Region
    {
        /// <summary>
        /// 每类的固定行槽位数——类型数超出即出声（当前数据集每类最多 4 个）。
        /// </summary>
        public const int Row_Slots = 8;

        /// <summary>
        /// 类别键表——顺序必须与 <see cref="Entity_Category"/> 的数值一致（节点名按它拼）。
        /// </summary>
        private static readonly string[] Category_Keys = { "deco", "breakable", "pawn", "projectile", "item", "skill", "buff" };

        /// <summary>
        /// 七类分组头。
        /// </summary>
        private Label[] _group_labels = null!;

        /// <summary>
        /// 七类 × 槽位的行按钮（线性索引 = 类别下标 * Row_Slots + 槽位）。
        /// </summary>
        private Button[] _row_buttons = null!;

        /// <summary>
        /// 每行绑定的类型号（0 = 空槽）。
        /// </summary>
        private int[] _row_type_ids = null!;

        /// <summary>
        /// 类型号到摆放实例数的缓存——一次遍历装饰物集合算出，供行文本与选中判定共用。
        /// </summary>
        private readonly Dictionary<int, int> _instance_counts = new Dictionary<int, int>();

        /// <summary>
        /// 选中类型事件——参数为类型号（0 = 取消选择）；由根节点订阅并转给视口。
        /// </summary>
        public event Action<int>? Type_Selected;

        /// <summary>
        /// 进入场景树：取七类分组头与全部行槽位，接上切换信号（占位文本与显隐等 Refresh 统一给）。
        /// </summary>
        public override void _Ready()
        {
            _group_labels = new Label[Category_Keys.Length];
            _row_buttons = new Button[Category_Keys.Length * Row_Slots];
            _row_type_ids = new int[Category_Keys.Length * Row_Slots];
            for (int c = 0; c < Category_Keys.Length; c = c + 1)
            {
                _group_labels[c] = GetNode<Label>(Group_Path(c));
                for (int slot = 0; slot < Row_Slots; slot = slot + 1)
                {
                    int index = c * Row_Slots + slot;
                    Button row = GetNode<Button>(Row_Path(c, slot));
                    row.Visible = false;
                    row.Toggled += On_Row_Toggled;
                    _row_buttons[index] = row;
                    _row_type_ids[index] = 0;
                }
            }
        }

        /// <summary>
        /// 统计某类型的摆放实例数——只计 `deco` 实例集合（其余六类在 E1 无运行期实体）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>实例数；未登记或未刷新时为 0。</returns>
        public int Count_Instances(int type_id)
        {
            int count = 0;
            if (_instance_counts.TryGetValue(type_id, out count) == false)
            {
                return 0;
            }
            return count;
        }

        /// <summary>
        /// 按当前工作区重建类型列表：统计实例数 → 逐类型填槽 → 更新分组头计数 → 清空选中态。
        /// 类型号不连续（水位大于类型数）时按类型键为空跳过，槽位溢出与未知类别一律出声。
        /// </summary>
        public override void Refresh()
        {
            if (_row_buttons == null)
            {
                GD.PushWarning("类型面板未就绪 ｜ 刷新早于 _Ready");
                return;
            }
            ED_Edit_Model? model = Model;
            if (model == null)
            {
                GD.PushWarning("类型面板未绑定编辑模型");
                return;
            }
            _instance_counts.Clear();
            for (int i = 0; i < model.Instance_Count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                int type_id = probe.Type_Id;
                if (_instance_counts.ContainsKey(type_id) == true)
                {
                    _instance_counts[type_id] = _instance_counts[type_id] + 1;
                    continue;
                }
                _instance_counts[type_id] = 1;
            }
            int[] used = new int[Category_Keys.Length];
            for (int i = 0; i < _row_buttons.Length; i = i + 1)
            {
                _row_buttons[i].SetPressedNoSignal(false);
                _row_buttons[i].Visible = false;
                _row_type_ids[i] = 0;
            }
            int listed = 0;
            for (int index = 0; index < model.Type_Count; index = index + 1)
            {
                Type_Row? probe = model.Get_Type_At(index);
                if (probe == null)
                {
                    continue;
                }
                int type_id = probe.Type_Id;
                int category_index = (int)probe.Category;
                if (category_index < 0 || category_index >= Category_Keys.Length)
                {
                    GD.PushWarning("类型面板 ｜ 类别越界 ｜ 类型号 " + type_id + " ｜ 类别值 " + category_index);
                    continue;
                }
                if (used[category_index] >= Row_Slots)
                {
                    GD.PushWarning("类型面板 ｜ 槽位不足 ｜ 类别 " + EDG_Text.Get_Category_Name(probe.Category)
                        + " ｜ 类型号 " + type_id + " ｜ 请扩 tscn 槽位");
                    continue;
                }
                int row_index = category_index * Row_Slots + used[category_index];
                _row_buttons[row_index].Text = type_id + " · " + probe.Type_Key + " · 实例 " + Count_Instances(type_id);
                _row_buttons[row_index].Visible = true;
                _row_type_ids[row_index] = type_id;
                used[category_index] = used[category_index] + 1;
                listed = listed + 1;
            }
            int group_total = 0;
            for (int c = 0; c < Category_Keys.Length; c = c + 1)
            {
                _group_labels[c].Text = EDG_Text.Get_Category_Name((Entity_Category)c) + " (" + used[c] + ")";
                group_total = group_total + used[c];
            }
            GD.Print("类型面板 ｜ 类型 " + listed + "/" + model.Type_Count + " ｜ 分组计数合计 " + group_total);
        }

        /// <summary>
        /// 行按钮切换——按控件的按下态找出本次选中行，其余行取消；无按下行即取消选择。
        /// 不依赖回调参数定位行（信号不带索引），因此用按下态扫描，headless 走 <see cref="Select_Type"/> 同一条出口。
        /// </summary>
        /// <param name="pressed">信号携带的按下态（仅用于区分方向，不用于定位行）。</param>
        private void On_Row_Toggled(bool pressed)
        {
            int selected = -1;
            for (int i = 0; i < _row_buttons.Length; i = i + 1)
            {
                Button row = _row_buttons[i];
                if (row.Visible == false || row.ButtonPressed == false)
                {
                    continue;
                }
                if (selected < 0)
                {
                    selected = i;
                    continue;
                }
                row.SetPressedNoSignal(false);
            }
            if (selected < 0)
            {
                Raise_Selected(0);
                return;
            }
            Raise_Selected(_row_type_ids[selected]);
        }

        /// <summary>
        /// 以程序方式选中某类型——与点击走同一条出口（headless 冒烟与后续拾取联动用）。
        /// 类型号不在列表中时出声，不静默。
        /// </summary>
        /// <param name="type_id">类型号；0 = 取消选择。</param>
        public void Select_Type(int type_id)
        {
            if (type_id == 0)
            {
                for (int i = 0; i < _row_buttons.Length; i = i + 1)
                {
                    _row_buttons[i].SetPressedNoSignal(false);
                }
                Raise_Selected(0);
                return;
            }
            for (int i = 0; i < _row_buttons.Length; i = i + 1)
            {
                if (_row_type_ids[i] != type_id)
                {
                    continue;
                }
                _row_buttons[i].SetPressedNoSignal(true);
                Raise_Selected(type_id);
                return;
            }
            GD.PushWarning("类型面板 ｜ 类型号未在列表中 ｜ " + type_id);
        }

        /// <summary>
        /// 抛选中事件——空订阅时不出声（区域可独立存在）。
        /// </summary>
        /// <param name="type_id">类型号（0 = 取消）。</param>
        private void Raise_Selected(int type_id)
        {
            Action<int>? handler = Type_Selected;
            if (handler != null)
            {
                handler(type_id);
            }
        }

        /// <summary>
        /// 拼分组头节点路径。
        /// </summary>
        /// <param name="category_index">类别下标（= 枚举值）。</param>
        /// <returns>相对本节点的路径。</returns>
        private static string Group_Path(int category_index)
        {
            return "Types_Box/EDG_Types_Group_" + Category_Keys[category_index];
        }

        /// <summary>
        /// 拼行按钮节点路径。
        /// </summary>
        /// <param name="category_index">类别下标（= 枚举值）。</param>
        /// <param name="slot">槽位号。</param>
        /// <returns>相对本节点的路径。</returns>
        private static string Row_Path(int category_index, int slot)
        {
            return "Types_Box/EDG_Types_Row_" + Category_Keys[category_index] + "_" + slot;
        }
    }
}
