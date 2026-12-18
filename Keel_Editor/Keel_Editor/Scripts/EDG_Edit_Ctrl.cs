using Godot;
using Keel_Editor_Core;
using Keel_Main;
using Instance_Row = Keel_Editor_Core.ED_Edit_Model.Instance_Row;
using Param_Row = Keel_Editor_Core.ED_Edit_Model.Param_Row;
using Type_Row = Keel_Editor_Core.ED_Edit_Model.Type_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑控制器——把视口报来的格坐标翻成编辑动作（放置 / 选中 / 移动 / 删除 / 保存）。
    /// 只有本类写编辑模型：视口只报格事件、面板只显示、根节点只接线（语义 → docs/editor.md §13.4）。
    /// 单选模型——选中实例序号与选中类型号二选一，后者表示「放置意图」。
    /// 本类是纯 C# 对象，不挂场景树；编辑态关闭时所有编辑动作直接返回，界面行为与 E1 只读一致。
    /// </summary>
    public class EDG_Edit_Ctrl
    {
        /// <summary>
        /// 编辑模型——实例与类型参数的唯一可写副本（Core，零 Godot）。
        /// </summary>
        private ED_Edit_Model _model = null!;

        /// <summary>
        /// 视口——格高取数与渲染刷新都经它。
        /// </summary>
        private EDG_World _world = null!;

        /// <summary>
        /// 地图契约——格宽、格内合法性与格中心换算。
        /// </summary>
        private I_Map _map = null!;

        /// <summary>
        /// 工作区——保存需要数据目录与 IO 通道。
        /// </summary>
        private ED_Workspace _workspace = null!;

        /// <summary>
        /// 状态栏——实例数要跟着编辑变。
        /// </summary>
        private EDG_Region_Status _status = null!;

        /// <summary>
        /// 当前选中类型号（0 = 无）——非 0 即放置意图。
        /// </summary>
        private int _selected_type;

        /// <summary>
        /// 当前选中实例序号集合（空 = 无选中）——框选可多选，点选为单个。
        /// </summary>
        private int[] _selected_instances = new int[0];

        /// <summary>
        /// 编辑态开关——关时一切编辑动作不生效（E1 只读路径原样保留）。
        /// </summary>
        private bool _enabled;

        /// <summary>
        /// 结论后备字段——属性写入的唯一落点。
        /// </summary>
        private string _message_value = string.Empty;

        /// <summary>
        /// 最近一次编辑结论——界面与冒烟读它（成功与拒绝都写，不静默）。
        /// 写入即同步进界面日志：编辑动作的留痕只有这一处收口，各动作不再各自再写一遍。
        /// </summary>
        private string _last_message
        {
            get
            {
                return _message_value;
            }
            set
            {
                _message_value = value;
                if (value.Length == 0)
                {
                    return;
                }
                if (value.Contains("失败", System.StringComparison.Ordinal) == true
                    || value.Contains("无效", System.StringComparison.Ordinal) == true)
                {
                    EDG_Log.Add(EDG_Log.Level_Warn, value);
                    return;
                }
                EDG_Log.Add(EDG_Log.Level_Info, value);
            }
        }

        /// <summary>
        /// 装配控制器——模型、视口、工作区、状态栏各注入一份；重载数据集时重注入（选中态一并复位）。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="world">视口。</param>
        /// <param name="workspace">工作区（取其地图与保存通道）。</param>
        /// <param name="status">状态栏。</param>
        public void Configure(ED_Edit_Model model, EDG_World world, ED_Workspace workspace, EDG_Region_Status status)
        {
            _model = model;
            _world = world;
            _workspace = workspace;
            _map = workspace.Runtime.Map;
            _status = status;
            _selected_type = 0;
            _selected_instances = new int[0];
        }

        /// <summary>
        /// 模型变更事件——已开的类别窗口据此重传条目（不再直持面板对象）。
        /// </summary>
        public System.Action? Model_Changed
        {
            get;
            set;
        }

        /// <summary>
        /// 开 / 关编辑态——入口是启动参数与（后续）按钮栏，二者走同一出口。
        /// </summary>
        /// <param name="enabled">是否可编辑。</param>
        public void Set_Enabled(bool enabled)
        {
            _enabled = enabled;
            if (enabled == true)
            {
                GD.Print("编辑态 ｜ 开");
                return;
            }
            GD.Print("编辑态 ｜ 关");
        }

        /// <summary>
        /// 当前是否可编辑。
        /// </summary>
        /// <returns>可编辑返回 true。</returns>
        public bool Get_Enabled()
        {
            return _enabled;
        }

        /// <summary>
        /// 最近一次编辑结论的文本。
        /// </summary>
        /// <returns>结论文本；未发生编辑时为空串。</returns>
        public string Get_Last_Message()
        {
            return _last_message;
        }

        /// <summary>
        /// 当前选中类型号（0 = 无）。
        /// </summary>
        /// <returns>类型号。</returns>
        public int Get_Selected_Type()
        {
            return _selected_type;
        }

        /// <summary>
        /// 当前单选实例序号——恰一个选中时返回它，多选或未选返回 -1。
        /// </summary>
        /// <returns>实例序号。</returns>
        public int Get_Selected_Instance()
        {
            if (_selected_instances.Length == 1)
            {
                return _selected_instances[0];
            }
            return -1;
        }

        /// <summary>
        /// 当前选中实例序号数组的副本（空数组 = 无选中）。
        /// </summary>
        /// <returns>实例序号数组。</returns>
        public int[] Get_Selected_Instances()
        {
            int[] copy = new int[_selected_instances.Length];
            for (int i = 0; i < _selected_instances.Length; i = i + 1)
            {
                copy[i] = _selected_instances[i];
            }
            return copy;
        }

        /// <summary>
        /// 记下类型面板的选中结果——与实例选中互斥：给了类型号即清实例选中。
        /// </summary>
        /// <param name="type_id">类型号（0 = 取消）。</param>
        public void Set_Selected_Type(int type_id)
        {
            _selected_type = type_id;
            if (type_id != 0)
            {
                Clear_Instance_Selection();
            }
        }

        /// <summary>
        /// 格点击——未命中点击盒的落点：有选中实例即取消选中，有放置意图即放置，否则出声。
        /// 选中实例走点击盒判定（<see cref="On_Instance_Clicked"/>），格内实例不再按格直接选中。
        /// 选中实例时点空白格只取消选中、不放置（放置要再点一次，避免误放）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        public void On_Cell_Clicked(int grid_x, int grid_y)
        {
            if (_enabled == false)
            {
                return;
            }
            if (_selected_instances.Length > 0)
            {
                Clear_Instance_Selection();
                _last_message = "已取消选中实例";
                GD.Print(_last_message);
                return;
            }
            if (_selected_type == 0)
            {
                _last_message = "点击落在空格 ｜ 未选中类型，无可放置内容";
                GD.Print(_last_message);
                return;
            }
            Place_At(grid_x, grid_y, _selected_type);
        }

        /// <summary>
        /// 点击选中实例——左键命中点击盒时由视口发来。
        /// </summary>
        /// <param name="instance_index">模型实例序号。</param>
        public void On_Instance_Clicked(int instance_index)
        {
            if (_enabled == false)
            {
                return;
            }
            if (_model == null || instance_index < 0 || instance_index >= _model.Instance_Count)
            {
                return;
            }
            Select_Instance(instance_index);
        }
        /// <summary>
        /// 框选命中——视口发来实例序号数组（空数组 = 未命中即清空选中）。
        /// </summary>
        /// <param name="instance_indices">命中的模型实例序号数组（空数组即清空选中）。</param>
        public void On_Box_Selected(int[] instance_indices)
        {
            if (_enabled == false)
            {
                return;
            }
            if (_model == null)
            {
                return;
            }
            if (instance_indices == null || instance_indices.Length == 0)
            {
                Clear_Instance_Selection();
                _last_message = "框选 ｜ 未命中实例 ｜ 已清空选中";
                GD.Print(_last_message);
                return;
            }
            int[] valid = new int[instance_indices.Length];
            int count = 0;
            for (int i = 0; i < instance_indices.Length; i = i + 1)
            {
                if (instance_indices[i] < 0 || instance_indices[i] >= _model.Instance_Count)
                {
                    continue;
                }
                valid[count] = instance_indices[i];
                count = count + 1;
            }
            if (count == 0)
            {
                Clear_Instance_Selection();
                _last_message = "框选 ｜ 实例序号全部越界 ｜ 已清空选中";
                GD.PushWarning(_last_message);
                return;
            }
            int[] selected = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                selected[i] = valid[i];
            }
            _selected_instances = selected;
            _selected_type = 0;
            _world.Clear_Highlight();
            int visible = _world.Set_Selected_Instances(selected);
            _last_message = "已框选 ｜ 实例 " + count + " 个 ｜ 渲染可见 " + visible;
            GD.Print(_last_message);
        }

        /// <summary>
        /// 格拖拽结束——有选中实例即移动到落点格。
        /// </summary>
        /// <param name="grid_x">落点格 X。</param>
        /// <param name="grid_y">落点格 Y。</param>
        public void On_Cell_Drag_End(int grid_x, int grid_y)
        {
            if (_enabled == false)
            {
                return;
            }
            if (_selected_instances.Length == 0)
            {
                _last_message = "拖拽结束 ｜ 无选中实例，未移动";
                GD.Print(_last_message);
                return;
            }
            Move_Selected(grid_x, grid_y);
        }

        /// <summary>
        /// 在指定格放一个实例——格中心作平面坐标，落点格高作 Z（口径 → docs/map-file.md §三）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <param name="type_id">类型号（须为 deco）。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Place_At(int grid_x, int grid_y, int type_id)
        {
            if (_model == null || _map == null)
            {
                _last_message = "放置失败 ｜ 编辑器未装配";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (_map.Is_In_Grid(grid_x, grid_y) == false)
            {
                _last_message = "放置失败 ｜ 格不在图内 ｜ (" + grid_x + "," + grid_y + ")";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            int x = Cell_Center(grid_x);
            int y = Cell_Center(grid_y);
            int z = _world.Get_Cell_Height(grid_x, grid_y);
            ED_Edit_Result result = _model.Place_Instance(type_id, x, y, z);
            if (result != ED_Edit_Result.Edit_OK)
            {
                _last_message = _model.Last_Error;
                GD.PushWarning("放置失败 ｜ " + _last_message);
                return result;
            }
            _last_message = "已放置 ｜ 类型 " + type_id + " ｜ 格 (" + grid_x + "," + grid_y + ") ｜ Z " + z
                + " ｜ 实例 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return result;
        }

        /// <summary>
        /// 移动选中实例到指定格——Z 按新格重取（口径 → docs/asset-spec.md §三「坐标已吸附地面」）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Move_Selected(int grid_x, int grid_y)
        {
            if (_selected_instances.Length == 0)
            {
                _last_message = "移动失败 ｜ 无选中实例";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (_selected_instances.Length > 1)
            {
                _last_message = "移动失败 ｜ 多选不支持移动 ｜ 选中 " + _selected_instances.Length + " 个";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (_map.Is_In_Grid(grid_x, grid_y) == false)
            {
                _last_message = "移动失败 ｜ 格不在图内 ｜ (" + grid_x + "," + grid_y + ")";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            int x = Cell_Center(grid_x);
            int y = Cell_Center(grid_y);
            int z = _world.Get_Cell_Height(grid_x, grid_y);
            ED_Edit_Result result = _model.Move_Instance(_selected_instances[0], x, y, z);
            if (result != ED_Edit_Result.Edit_OK)
            {
                _last_message = _model.Last_Error;
                GD.PushWarning("移动失败 ｜ " + _last_message);
                return result;
            }
            _last_message = "已移动 ｜ 实例 " + _selected_instances[0] + " ｜ 格 (" + grid_x + "," + grid_y + ") ｜ Z " + z;
            GD.Print(_last_message);
            Refresh_All();
            return result;
        }

        /// <summary>
        /// 删除选中实例——删后清选中（序号会前移，旧序号不再指向同一实例）。
        /// </summary>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Delete_Selected()
        {
            if (_enabled == false)
            {
                _last_message = "删除无效 ｜ 编辑态未开启";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (_selected_instances.Length == 0)
            {
                _last_message = "删除失败 ｜ 无选中实例";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (_selected_instances.Length > 1)
            {
                _last_message = "删除失败 ｜ 多选不支持删除 ｜ 选中 " + _selected_instances.Length + " 个";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            int index = _selected_instances[0];
            ED_Edit_Result result = _model.Remove_Instance(index);
            if (result != ED_Edit_Result.Edit_OK)
            {
                _last_message = _model.Last_Error;
                GD.PushWarning("删除失败 ｜ " + _last_message);
                return result;
            }
            _selected_instances = new int[0];
            _last_message = "已删除 ｜ 实例序号 " + index + " ｜ 余 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return result;
        }

        /// <summary>
        /// 清空选中——类型与实例一并清（Esc 与点击空白格走同一出口）。
        /// </summary>
        public void Clear_Selection()
        {
            _selected_type = 0;
            Clear_Instance_Selection();
            _world.Clear_Highlight();
            _last_message = "已清空选中";
            GD.Print(_last_message);
        }

        /// <summary>
        /// 保存两包——先实体后装饰物（后者实例类型号依赖前者类型表），任一失败即中止并出声。
        /// 编辑态关时拒绝（编辑态只管视口操作；窗口内的数据编辑走 <see cref="Apply_Params"/>）。
        /// </summary>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Save_Model()
        {
            if (_enabled == false)
            {
                _last_message = "保存无效 ｜ 编辑态未开启";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Save_Write_Failed;
            }
            return Write_And_Refresh();
        }

        /// <summary>
        /// 写回两包并刷新——`Save_Model` 与 <see cref="Apply_Params"/> 共用的写盘出口（不判编辑态）。
        /// </summary>
        /// <returns>结果码。</returns>
        private ED_Edit_Result Write_And_Refresh()
        {
            if (_workspace == null || _workspace.Loaded == false)
            {
                string reason = "工作区缺失";
                if (_workspace != null)
                {
                    reason = _workspace.Last_Error;
                }
                _last_message = "保存失败 ｜ 工作区未就绪 ｜ " + reason;
                GD.PushError(_last_message);
                return ED_Edit_Result.Save_Write_Failed;
            }
            string data_dir = _workspace.Data_Dir;
            if (data_dir.Length == 0)
            {
                _last_message = "保存失败 ｜ 数据目录未知";
                GD.PushError(_last_message);
                return ED_Edit_Result.Save_Write_Failed;
            }
            I_File_IO io = _workspace.Runtime.File_IO;
            string entity_path = data_dir + "/" + ED_Data_Locator.Entity_File_Name;
            string deco_path = data_dir + "/" + ED_Data_Locator.Deco_File_Name;
            string error = string.Empty;
            ED_Edit_Result entity_result = ED_Set_Writer.Write(_model, entity_path, io, out error);
            if (entity_result != ED_Edit_Result.Save_OK)
            {
                _last_message = "保存失败 ｜ 实体数据集 ｜ " + error;
                GD.PushError(_last_message);
                return entity_result;
            }
            ED_Edit_Result deco_result = ED_Deco_Writer.Write(_model, deco_path, io, out error);
            if (deco_result != ED_Edit_Result.Save_OK)
            {
                _last_message = "保存失败 ｜ 装饰物 ｜ " + error;
                GD.PushError(_last_message);
                return deco_result;
            }
            _model.Clear_Dirty();
            _last_message = "已保存两包 ｜ 类型 " + _model.Type_Count + " ｜ 资产 " + _model.Asset_Count
                + " ｜ 实例 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return ED_Edit_Result.Save_OK;
        }

        /// <summary>
        /// 应用参数值——统一路径：Core 模型改值 → 受影响面最小校验 → 落盘 → 视口重建。
        /// 数据编辑与编辑态无关（编辑态只管视口操作）。任一步失败即回滚已改值并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="keys">参数键数组。</param>
        /// <param name="value_texts">值文本数组（与键一一对应）。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Apply_Params(int type_id, string[] keys, string[] value_texts)
        {
            if (_model == null)
            {
                _last_message = "应用参数失败 ｜ 编辑器未装配";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            if (keys == null || value_texts == null || keys.Length != value_texts.Length)
            {
                _last_message = "应用参数失败 ｜ 键与值条数不符";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            Type_Row? type = _model.Get_Type(type_id);
            if (type == null)
            {
                _last_message = "应用参数失败 ｜ 类型号未登记 ｜ " + type_id;
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            string[] previous = new string[keys.Length];
            string[] kinds = new string[keys.Length];
            for (int i = 0; i < keys.Length; i = i + 1)
            {
                Param_Row? param = Find_Param(type, keys[i]);
                if (param == null)
                {
                    _last_message = "应用参数失败 ｜ 参数不存在 ｜ " + keys[i];
                    GD.PushWarning(_last_message);
                    return ED_Edit_Result.Edit_Rejected;
                }
                previous[i] = param.Value_Text;
                kinds[i] = param.Kind;
            }
            // [段1] Core 模型改值
            for (int i = 0; i < keys.Length; i = i + 1)
            {
                ED_Edit_Result set = _model.Set_Param_Text(type_id, keys[i], kinds[i], value_texts[i]);
                if (set != ED_Edit_Result.Edit_OK)
                {
                    _last_message = _model.Last_Error;
                    GD.PushWarning("应用参数失败 ｜ " + _last_message);
                    Roll_Back_Params(type_id, kinds, keys, previous, i);
                    return set;
                }
            }
            // [段2] 受影响面最小校验
            string error;
            if (_model.Validate_Type_Params(type_id, out error) == false)
            {
                _last_message = "应用参数失败 ｜ " + error;
                GD.PushWarning(_last_message);
                Roll_Back_Params(type_id, kinds, keys, previous, keys.Length);
                return ED_Edit_Result.Edit_Rejected;
            }
            // [段3] 落盘（同一条写回链）+ 视口重建
            ED_Edit_Result saved = Write_And_Refresh();
            if (saved != ED_Edit_Result.Save_OK)
            {
                Roll_Back_Params(type_id, kinds, keys, previous, keys.Length);
                return saved;
            }
            _last_message = "已应用参数 ｜ 类型 " + type_id + " ｜ " + keys.Length + " 项";
            GD.Print(_last_message);
            return saved;
        }

        /// <summary>
        /// 按参数键在类型行内找参数——未命中返回 null。
        /// </summary>
        /// <param name="type">类型行。</param>
        /// <param name="key">参数键。</param>
        /// <returns>参数行；未命中为 null。</returns>
        private static Param_Row? Find_Param(Type_Row type, string key)
        {
            for (int i = 0; i < type.Params.Count; i = i + 1)
            {
                if (string.Equals(type.Params[i].Key, key, System.StringComparison.Ordinal) == true)
                {
                    return type.Params[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 回滚已改参数——前 count 项恢复为原值（失败分支同一条出口）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="kinds">类型字符数组。</param>
        /// <param name="keys">参数键数组。</param>
        /// <param name="previous">原值文本数组。</param>
        /// <param name="count">回滚前 count 项。</param>
        private void Roll_Back_Params(int type_id, string[] kinds, string[] keys, string[] previous, int count)
        {
            for (int i = 0; i < count; i = i + 1)
            {
                _model.Set_Param_Text(type_id, keys[i], kinds[i], previous[i]);
            }
        }

        /// <summary>
        /// 选中一个实例——同时清掉放置意图（单选模型二选一），并让类型面板取消选中。
        /// </summary>
        /// <param name="index">模型实例序号。</param>
        private void Select_Instance(int index)
        {
            _selected_instances = new int[] { index };
            _selected_type = 0;
            _world.Clear_Highlight();
            bool visible = _world.Set_Selected_Instance(index);
            Instance_Row? probe = _model.Get_Instance(index);
            string text = "已选中 ｜ 实例 " + index;
            if (probe != null)
            {
                text = text + " ｜ 类型 " + probe.Type_Id + " ｜ " + probe.X + "," + probe.Y + "," + probe.Z;
            }
            if (visible == false)
            {
                text = text + " ｜ 渲染面不可见（尺寸非法）";
                GD.PushWarning(text);
                _last_message = text;
                return;
            }
            _last_message = text;
            GD.Print(text);
        }

        /// <summary>
        /// 清掉实例选中——渲染回到类型高亮或原色。
        /// </summary>
        private void Clear_Instance_Selection()
        {
            if (_selected_instances.Length == 0)
            {
                return;
            }
            _selected_instances = new int[0];
            _world.Clear_Selected_Instances();
        }

        /// <summary>
        /// 格中心坐标——与既有实例同口径（左上格点加半格，口径 → TG_Deco_Gen）。
        /// </summary>
        /// <param name="grid">格下标。</param>
        /// <returns>千分位定点坐标。</returns>
        private int Cell_Center(int grid)
        {
            long value = (long)grid * (long)_map.Cell_Size + (long)(_map.Cell_Size / 2);
            return (int)value;
        }

        /// <summary>
        /// 编辑后统一刷新——视口重放选中、窗口条目与状态栏重算，两面同源不各算一份。
        /// </summary>
        private void Refresh_All()
        {
            _world.Set_Selected_Instances(_selected_instances);
            _world.Refresh_Decos(_model);
            Raise_Model_Changed();
            _status.Refresh();
        }

        /// <summary>
        /// 报出模型变更——已开窗口据此重传条目（空订阅时不出声）。
        /// </summary>
        private void Raise_Model_Changed()
        {
            System.Action? handler = Model_Changed;
            if (handler == null)
            {
                return;
            }
            handler();
        }
    }
}
