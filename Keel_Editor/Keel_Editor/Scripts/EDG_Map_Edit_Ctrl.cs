using System;
using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 地图编辑控制器——地形刷一笔的落地出口：按当前笔刷类型取采样集（`ED_Map_Brush.Get_Points`）→ 逐点走原子写面 → 落盘 → 重装 → 视口重建
    /// （口径 → docs/editor.md §14.6 · K124 / K128）。
    /// 落盘粒度 = 一笔一次写盘——CLI 每笔之后从盘上读到的都是最新态。
    /// 三层同形接入：通行子格 · 地形格 · 高度顶点——中心按当前属性层解释（口径 → docs/editor.md §14.2）。
    /// </summary>
    public sealed class EDG_Map_Edit_Ctrl
    {
        /// <summary>
        /// 地图可写副本——三层写面的唯一落点。
        /// </summary>
        private ED_Map_Edit_Model _model = null!;

        /// <summary>
        /// 属性状态——当前属性层与三层的目标值（K123）。
        /// </summary>
        private ED_Map_Prop _prop = null!;

        /// <summary>
        /// 视口——落盘成功后只重建地图面。
        /// </summary>
        private EDG_World _world = null!;

        /// <summary>
        /// 工作区——地图路径与文件 IO 通道。
        /// </summary>
        private ED_Workspace _workspace = null!;

        /// <summary>
        /// 状态栏——落盘失败写错误位。
        /// </summary>
        private EDG_Region_Status _status = null!;

        /// <summary>
        /// 编辑态开关——关时笔刷不落盘（与实体编辑同一门禁）。
        /// </summary>
        private bool _enabled;

        /// <summary>
        /// 结论后备字段——属性写入的唯一落点。
        /// </summary>
        private string _message_value = string.Empty;

        /// <summary>
        /// 已成功落盘的笔数——冒烟判据「拖拽 N 笔 → 落盘 N 次」读它。
        /// </summary>
        private int _save_count;

        /// <summary>
        /// 最近一次笔刷结论——成功与拒绝都写，不静默；写入即同步进界面日志（失败 / 拒绝记 WARN，其余 INFO）。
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
                if (value.Contains("失败", StringComparison.Ordinal) == true
                    || value.Contains("拒绝", StringComparison.Ordinal) == true)
                {
                    EDG_Log.Add(EDG_Log.Level_Warn, value);
                    return;
                }
                EDG_Log.Add(EDG_Log.Level_Info, value);
            }
        }

        /// <summary>
        /// 装配控制器——模型、属性状态、视口、工作区、状态栏各注入一份；重载数据集时重注入。
        /// </summary>
        /// <param name="model">地图可写副本。</param>
        /// <param name="prop">属性状态。</param>
        /// <param name="world">视口。</param>
        /// <param name="workspace">工作区（取其地图路径与 IO 通道）。</param>
        /// <param name="status">状态栏。</param>
        public void Configure(ED_Map_Edit_Model model, ED_Map_Prop prop, EDG_World world, ED_Workspace workspace, EDG_Region_Status status)
        {
            _model = model;
            _prop = prop;
            _world = world;
            _workspace = workspace;
            _status = status;
        }

        /// <summary>
        /// 开 / 关编辑态——笔刷落盘与实体编辑走同一门禁。
        /// </summary>
        /// <param name="enabled">目标编辑态。</param>
        public void Set_Enabled(bool enabled)
        {
            _enabled = enabled;
        }

        /// <summary>
        /// 当前是否可落盘。
        /// </summary>
        /// <returns>编辑态开返回 true。</returns>
        public bool Get_Enabled()
        {
            return _enabled;
        }

        /// <summary>
        /// 读最近一次笔刷结论。
        /// </summary>
        /// <returns>结论文本。</returns>
        public string Get_Last_Message()
        {
            return _message_value;
        }

        /// <summary>
        /// 读已成功落盘的笔数。
        /// </summary>
        /// <returns>落盘笔数。</returns>
        public int Get_Save_Count()
        {
            return _save_count;
        }

        /// <summary>
        /// 一笔落地——按当前属性层与笔刷类型取采样集（`ED_Map_Brush.Get_Points`）→ 逐点走该层原子写面 → 落盘 → 重装 → 视口地图面重建（K128）。
        /// 三层同形：pass 子格 `Set_Pass_Level` · terrain 格 `Set_Terrain` · height 顶点 `Set_Vertex_Height`。
        /// 拒绝面：编辑态关 · 中心图外（采样集为空）· 写面全拒——一律出声且不落盘。
        /// </summary>
        /// <param name="center_x">采样中心 X（按当前属性层解释：子格 / 格 / 顶点）。</param>
        /// <param name="center_y">采样中心 Y（按当前属性层解释：子格 / 格 / 顶点）。</param>
        public void On_Stroke(int center_x, int center_y)
        {
            if (_enabled == false)
            {
                _last_message = "笔刷拒绝 ｜ 编辑态未开启 ｜ 中心 (" + center_x + "," + center_y + ")";
                return;
            }
            ED_Map_Layer layer = _prop.Get_Layer();
            int value = _prop.Get_Value();
            int size_x = _model.Size_X;
            int size_y = _model.Size_Y;
            int[] points = ED_Map_Brush.Get_Points(layer, _prop.Get_Brush_Type(), center_x, center_y, size_x, size_y);
            if (points.Length == 0)
            {
                _last_message = "笔刷拒绝 ｜ 中心 (" + center_x + "," + center_y + ") 图外或笔刷类型无效";
                return;
            }
            int written = 0;
            for (int i = 0; i < points.Length; i = i + 1)
            {
                if (layer == ED_Map_Layer.Pass)
                {
                    int sub_w = size_x * I_Map.Sub_Per_Cell;
                    int sub_x = points[i] % sub_w;
                    int sub_y = points[i] / sub_w;
                    if (_model.Set_Pass_Level(sub_x, sub_y, (Pass_Level)value) == ED_Map_Edit_Result.Edit_OK)
                    {
                        written = written + 1;
                    }
                }
                else if (layer == ED_Map_Layer.Height)
                {
                    int vertex_w = size_x + 1;
                    int vertex_x = points[i] % vertex_w;
                    int vertex_y = points[i] / vertex_w;
                    if (_model.Set_Vertex_Height(vertex_x, vertex_y, value) == ED_Map_Edit_Result.Edit_OK)
                    {
                        written = written + 1;
                    }
                }
                else
                {
                    int cell_x = points[i] % size_x;
                    int cell_y = points[i] / size_x;
                    if (_model.Set_Terrain(cell_x, cell_y, value) == ED_Map_Edit_Result.Edit_OK)
                    {
                        written = written + 1;
                    }
                }
            }
            if (written == 0)
            {
                _last_message = "笔刷拒绝 ｜ " + _model.Last_Error;
                return;
            }
            string path = _workspace.Data_Dir + "/" + ED_Data_Locator.Map_File_Name;
            string summary;
            string error;
            ED_Map_Edit_Result saved = ED_Map_Writer.Write(_model, path, _workspace.Runtime.File_IO, out summary, out error);
            if (saved != ED_Map_Edit_Result.Save_OK)
            {
                _last_message = "笔刷落盘失败 ｜ " + error;
                _status.Set_Error("地图保存失败 ｜ " + error);
                return;
            }
            _save_count = _save_count + 1;
            if (_workspace.Runtime.Load_Map(path) == false)
            {
                _last_message = "笔刷落盘失败 ｜ 重装失败 ｜ " + _workspace.Runtime.Map_Last_Error;
                _status.Set_Error("地图重装失败 ｜ " + _workspace.Runtime.Map_Last_Error);
                return;
            }
            _world.Rebuild_Map(_workspace.Runtime.Map, layer);
            string layer_label = "地形";
            if (layer == ED_Map_Layer.Pass)
            {
                layer_label = "通行";
            }
            else if (layer == ED_Map_Layer.Height)
            {
                layer_label = "高度";
            }
            _last_message = "笔刷已落盘 ｜ " + layer_label + " ｜ 中心 (" + center_x + "," + center_y + ") ｜ 点 " + written + " ｜ 值 " + value + " ｜ " + summary;
        }
    }
}
