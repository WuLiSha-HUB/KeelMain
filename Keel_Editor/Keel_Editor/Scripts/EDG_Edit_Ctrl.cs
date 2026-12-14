using Godot;
using Keel_Editor_Core;
using Keel_Main;
using Instance_Row = Keel_Editor_Core.ED_Edit_Model.Instance_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑控制器——把视口报来的格坐标翻成编辑动作（放置 / 选中 / 移动 / 删除 / 撤销 / 保存）。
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
        /// 类型面板——编辑后实例计数与列表要重建。
        /// </summary>
        private EDG_Region_Types _types = null!;

        /// <summary>
        /// 状态栏——实例数要跟着编辑变。
        /// </summary>
        private EDG_Region_Status _status = null!;

        /// <summary>
        /// 当前选中类型号（0 = 无）——非 0 即放置意图。
        /// </summary>
        private int _selected_type;

        /// <summary>
        /// 当前选中实例序号（-1 = 无）。
        /// </summary>
        private int _selected_instance = -1;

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
        /// 装配控制器——模型、视口、面板、工作区各注入一份，此后不换。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="world">视口。</param>
        /// <param name="workspace">工作区（取其地图与保存通道）。</param>
        /// <param name="types">类型面板。</param>
        /// <param name="status">状态栏。</param>
        public void Configure(ED_Edit_Model model, EDG_World world, ED_Workspace workspace, EDG_Region_Types types, EDG_Region_Status status)
        {
            _model = model;
            _world = world;
            _workspace = workspace;
            _map = workspace.Runtime.Map;
            _types = types;
            _status = status;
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
        /// 当前选中实例序号（-1 = 无）。
        /// </summary>
        /// <returns>实例序号。</returns>
        public int Get_Selected_Instance()
        {
            return _selected_instance;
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
        /// 格点击——有实例即选中；无实例且有放置意图即放置；否则取消选中。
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
            int found = Find_Instance_At(grid_x, grid_y);
            if (found >= 0)
            {
                Select_Instance(found);
                return;
            }
            if (_selected_instance >= 0)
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
            if (_selected_instance < 0)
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
        /// 选中指定格上的实例——同格多实例取绘制序最后一条。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>命中返回 true。</returns>
        public bool Select_Instance_At(int grid_x, int grid_y)
        {
            int found = Find_Instance_At(grid_x, grid_y);
            if (found < 0)
            {
                _last_message = "选中失败 ｜ 该格无实例 ｜ (" + grid_x + "," + grid_y + ")";
                GD.PushWarning(_last_message);
                return false;
            }
            Select_Instance(found);
            return true;
        }

        /// <summary>
        /// 移动选中实例到指定格——Z 按新格重取（口径 → docs/asset-spec.md §三「坐标已吸附地面」）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Move_Selected(int grid_x, int grid_y)
        {
            if (_selected_instance < 0)
            {
                _last_message = "移动失败 ｜ 无选中实例";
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
            ED_Edit_Result result = _model.Move_Instance(_selected_instance, x, y, z);
            if (result != ED_Edit_Result.Edit_OK)
            {
                _last_message = _model.Last_Error;
                GD.PushWarning("移动失败 ｜ " + _last_message);
                return result;
            }
            _last_message = "已移动 ｜ 实例 " + _selected_instance + " ｜ 格 (" + grid_x + "," + grid_y + ") ｜ Z " + z;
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
            if (_selected_instance < 0)
            {
                _last_message = "删除失败 ｜ 无选中实例";
                GD.PushWarning(_last_message);
                return ED_Edit_Result.Edit_Rejected;
            }
            int index = _selected_instance;
            ED_Edit_Result result = _model.Remove_Instance(index);
            if (result != ED_Edit_Result.Edit_OK)
            {
                _last_message = _model.Last_Error;
                GD.PushWarning("删除失败 ｜ " + _last_message);
                return result;
            }
            _selected_instance = -1;
            _last_message = "已删除 ｜ 实例序号 " + index + " ｜ 余 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return result;
        }

        /// <summary>
        /// 撤销一步——栈空时出声（不静默无效）。
        /// </summary>
        /// <returns>撤销成功返回 true。</returns>
        public bool Undo_Edit()
        {
            if (_enabled == false)
            {
                _last_message = "撤销无效 ｜ 编辑态未开启";
                GD.PushWarning(_last_message);
                return false;
            }
            if (_model.Can_Undo == false)
            {
                _last_message = "撤销无效 ｜ 撤销栈为空";
                GD.PushWarning(_last_message);
                return false;
            }
            _model.Undo();
            _selected_instance = -1;
            _last_message = "已撤销 ｜ 实例 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return true;
        }

        /// <summary>
        /// 清空选中——类型与实例一并清（Esc 与点击空白格走同一出口）。
        /// </summary>
        public void Clear_Selection()
        {
            _selected_type = 0;
            Clear_Instance_Selection();
            _types.Select_Type(0);
            _last_message = "已清空选中";
            GD.Print(_last_message);
        }

        /// <summary>
        /// 保存两包——先实体后装饰物（后者实例类型号依赖前者类型表），任一失败即中止并出声。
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
            _model.Clear_Undo();
            _model.Clear_Dirty();
            _last_message = "已保存两包 ｜ 类型 " + _model.Type_Count + " ｜ 资产 " + _model.Asset_Count
                + " ｜ 实例 " + _model.Instance_Count;
            GD.Print(_last_message);
            Refresh_All();
            return ED_Edit_Result.Save_OK;
        }

        /// <summary>
        /// 选中一个实例——同时清掉放置意图（单选模型二选一），并让类型面板取消选中。
        /// </summary>
        /// <param name="index">模型实例序号。</param>
        private void Select_Instance(int index)
        {
            _selected_instance = index;
            _selected_type = 0;
            _types.Select_Type(0);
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
            if (_selected_instance < 0)
            {
                return;
            }
            _selected_instance = -1;
            _world.Clear_Selected_Instance();
        }

        /// <summary>
        /// 找某格上的实例——取绘制序最后一条（视觉上盖在最上层的那条）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>实例序号；无命中返回 -1。</returns>
        private int Find_Instance_At(int grid_x, int grid_y)
        {
            if (_model == null || _map == null)
            {
                return -1;
            }
            int cell = _map.Cell_Size;
            if (cell <= 0)
            {
                return -1;
            }
            long low_x = (long)grid_x * cell;
            long low_y = (long)grid_y * cell;
            int found = -1;
            for (int i = 0; i < _model.Instance_Count; i = i + 1)
            {
                Instance_Row? probe = _model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                if (probe.X < low_x || probe.X >= low_x + cell)
                {
                    continue;
                }
                if (probe.Y < low_y || probe.Y >= low_y + cell)
                {
                    continue;
                }
                found = i;
            }
            return found;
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
        /// 编辑后统一刷新——视口重放选中、面板与状态栏重算，三面同源不各算一份。
        /// </summary>
        private void Refresh_All()
        {
            _world.Set_Selected_Instance(_selected_instance);
            _world.Refresh_Decos(_model);
            _types.Refresh();
            _status.Refresh();
        }
    }
}
