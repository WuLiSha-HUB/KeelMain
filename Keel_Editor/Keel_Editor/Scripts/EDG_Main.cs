using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Keel_Godot;
using Keel_Main;
using Type_Row = Keel_Editor_Core.ED_Edit_Model.Type_Row;
using Instance_Row = Keel_Editor_Core.ED_Edit_Model.Instance_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑器界面根节点——装载三包、把工作区分发给各区域、把区域事件转给视口。
    /// 节点树由 Main.tscn 声明，本脚本不建树，只做装载与接线。
    /// </summary>
    public partial class EDG_Main : Control
    {
        /// <summary>
        /// 编辑器工作区——三包装载结果，区域 / 状态栏 / 视口共用这一份。
        /// </summary>
        public ED_Workspace? Workspace
        {
            get;
            private set;
        }

        /// <summary>
        /// 视口——高亮与后续镜头、拾取都转给它。
        /// </summary>
        private EDG_World _world = null!;

        /// <summary>
        /// 视口输入路由——左键按模式 Input_Key 分派（K111）。
        /// </summary>
        private EDG_View_Input_Router _router = null!;

        /// <summary>
        /// 笔刷预览浮层——地形刷 hover 高亮的贴地格面（K112），冒烟受控入口读它。
        /// </summary>
        private EDG_View_Brush_Overlay _brush_overlay = null!;
        /// <summary>
        /// 地形刷一笔提交回调的累计次数——冒烟与处理器笔数对账（落盘次数 == 笔数 · K114）。
        /// </summary>
        private int _stroke_committed_count;

        /// <summary>
        /// 地形刷属性状态——当前属性层 + 三层各自保留的目标值（K123）。
        /// </summary>
        private ED_Map_Prop? _map_prop;

        /// <summary>
        /// 地图可写副本——地形刷写面的内存模型（K124）。
        /// </summary>
        private ED_Map_Edit_Model? _map_model;

        /// <summary>
        /// 地图编辑控制器——一笔 → 落盘 → 视口重建的唯一出口（K124）。
        /// </summary>
        private EDG_Map_Edit_Ctrl _map_edit = null!;

        /// <summary>
        /// 轨道相机——手势与四参状态归它，冒烟断言经它读数（K95）。
        /// </summary>
        private EDG_Camera_Orbit _orbit = null!;

        /// <summary>
        /// 最近一次高亮的命中实例数（0 = 无高亮）——冒烟断言读它，与面板统计独立计算。
        /// </summary>
        private int _last_highlight_count;
        /// <summary>
        /// 视口下缘勾选条——五层勾选的唯一界面入口，变更经本类转给视口（K96）。
        /// </summary>
        private EDG_View_Toggle_Bar _toggle_bar = null!;
        /// <summary>
        /// 视口上缘模式条——按模式注册表列按钮，点击切换模式（K96）。
        /// </summary>
        private EDG_View_Mode_Bar _mode_bar = null!;
        /// <summary>
        /// 模式注册表——实体编辑与 RTS 两条（K96）。
        /// </summary>
        private ED_Mode_Registry _mode_registry = null!;
        /// <summary>
        /// 自绘浮层——勾选项悬停说明的显示面（K96）。
        /// </summary>
        private EDG_Tip _tip = null!;
        /// <summary>
        /// 模式功能窗——实体编辑模式显示相机四参并复位（K96）。
        /// </summary>
        private EDG_Page_Mode _page_mode = null!;
        /// <summary>
        /// 编辑模型——GUI 侧唯一可写副本，三个读面都以它为准。
        /// </summary>
        private ED_Edit_Model _model = null!;
        /// <summary>
        /// 编辑控制器——放置 / 删除 / 移动 / 保存的唯一动作面。
        /// </summary>
        private EDG_Edit_Ctrl _edit = null!;
        /// <summary>
        /// 左列按钮列——8 钮各开一个独立窗口（K93）。
        /// </summary>
        private EDG_Left_Column _left = null!;
        /// <summary>
        /// 状态栏——编辑后实例数要跟着刷新。
        /// </summary>
        private EDG_Region_Status _status = null!;
        /// <summary>
        /// Log 页——过程与缺失的留痕（装载 / 缺失资产 / 编辑动作 / 保存）；页签默认激活「模式」页。
        /// </summary>
        private EDG_Page_Log _log = null!;
        /// <summary>
        /// 右侧页签容器——Log / 模式两页的显隐与角标（K97）。
        /// </summary>
        private EDG_Right_Tabs _right_tabs = null!;

        /// <summary>
        /// 窗口注册表——无限窗口的唯一入口（K92）。
        /// </summary>
        private EDG_Window_Registry _windows = null!;

        /// <summary>
        /// 引擎就绪——装载工作区 → 配置视口 → 接线类型面板 → 按需跑冒烟。
        /// 装载失败不静默：摘要末行标「未就绪」，同时出 ERROR 级日志。
        /// </summary>
        public override void _Ready()
        {
            GD.Print("keel_editor " + ED_App_Info.Get_Version());
            _world = GetNode<EDG_World>("EDG_World");
            _router = GetNode<EDG_View_Input_Router>("EDG_Frame/EDG_Frame_View/EDG_View_Input_Router");
            _brush_overlay = GetNode<EDG_View_Brush_Overlay>("EDG_World/EDG_World_Brush_Overlay");
            _orbit = GetNode<EDG_Camera_Orbit>("EDG_World/EDG_World_Camera");
            _left = GetNode<EDG_Left_Column>("EDG_Frame/EDG_Frame_Left/EDG_Left_Column");
            _left.Category_Pressed += On_Category_Pressed;
            _pick = GetNode<EDG_Region_Pick>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Pick");
            _pick.Bind_World(_world);
            _status = GetNode<EDG_Region_Status>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Status");
            _mode_bar = GetNode<EDG_View_Mode_Bar>("EDG_Frame/EDG_Frame_View/EDG_View_Mode_Bar");
            _mode_registry = ED_Mode_Registry.Create_Default();
            _mode_bar.Bind_Registry(_mode_registry);
            _mode_bar.Mode_Selected += On_Mode_Selected;
            _toggle_bar = GetNode<EDG_View_Toggle_Bar>("EDG_Frame/EDG_Frame_View/EDG_View_Toggle_Bar");
            _toggle_bar.Layers_Changed += On_Debug_Layers_Changed;
            _tip = GetNode<EDG_Tip>("EDG_Tip");
            _toggle_bar.Tip = _tip;
            _page_mode = GetNode<EDG_Page_Mode>("EDG_Frame/EDG_Frame_Right/EDG_Page_Mode");
            _page_mode.Bind_Camera(_orbit);
            On_Mode_Selected("entity_change");
            _edit = new EDG_Edit_Ctrl();
            _edit.Model_Changed += On_Model_Changed;
            _map_edit = new EDG_Map_Edit_Ctrl();
            _router.Cell_Clicked += On_Cell_Clicked;
            _router.Instance_Clicked += On_Instance_Clicked;
            _router.Cell_Drag_End += On_Cell_Drag_End;
            _router.Box_Selected += On_Box_Selected;
            _router.Stroke_Committed += On_Stroke_Committed;
            _top_bar = GetNode<EDG_Top_Bar>("EDG_Frame/EDG_Frame_Top/EDG_Top_Bar");
            _top_bar.Save_Pressed += On_Save_Pressed;
            _top_bar.Edit_Toggled += On_Edit_Toggled;
            _top_bar.Reload_Pressed += On_Reload_Pressed;
            _log = GetNode<EDG_Page_Log>("EDG_Frame/EDG_Frame_Right/EDG_Page_Log");
            _right_tabs = GetNode<EDG_Right_Tabs>("EDG_Frame/EDG_Frame_Right/EDG_Right_Tabs");
            _right_tabs.Page_Selected += On_Page_Selected;
            _right_tabs.Set_Active("mode");
            _windows = GetNode<EDG_Window_Registry>("EDG_Window_Registry");
            Reload_Data();
            _edit.Set_Enabled(true);
            _map_edit.Set_Enabled(true);
            _top_bar.Set_Edit_Enabled(true);
            if (Has_User_Arg("--editor-debug") == true)
            {
                _toggle_bar.Set_Layers(true, true, true);
                On_Debug_Layers_Changed();
            }
            if (Has_User_Arg("--editor-log-open") == true)
            {
                _right_tabs.Set_Active("log");
            }
            if (Has_User_Arg("--editor-probe") == true)
            {
                Run_Probe();
                return;
            }
            if (Has_User_Arg("--editor-smoke") == true)
            {
                Run_Smoke(_pick, _status);
            }
        }
        /// <summary>
        /// 装载链——装载三包并按新工作区重建全部数据面（启动装载与「重载数据集」共用这一条链）。
        /// 重载失败不换当前工作区：出声 + 底栏错误位、旧态保留；成功即换新工作区、模型、
        /// 视口、状态栏、Log 页与窗口面全部重建（已开窗口清空），debug 勾选态按界面重放。
        /// </summary>
        private void Reload_Data()
        {
            bool reload = Workspace != null;
            ED_Workspace workspace = ED_Workspace.Load_Default();
            if (workspace.Loaded == false && reload == true)
            {
                string refused = "重载未就绪 ｜ " + workspace.Last_Error;
                GD.PushError(refused);
                EDG_Log.Add(EDG_Log.Level_Err, refused);
                _status.Set_Error("装载失败 ｜ " + workspace.Last_Error);
                return;
            }
            if (reload == true && _model.Dirty == true)
            {
                GD.PushWarning("重载数据集 ｜ 丢弃未保存修改");
                EDG_Log.Add(EDG_Log.Level_Warn, "重载数据集 ｜ 丢弃未保存修改");
            }
            Workspace = workspace;
            GD.Print(workspace.Get_Summary());
            if (workspace.Loaded == false)
            {
                GD.PushError("编辑器装载未就绪 ｜ " + workspace.Last_Error);
                EDG_Log.Add(EDG_Log.Level_Err, "装载未就绪 ｜ " + workspace.Last_Error);
            }
            else if (reload == true)
            {
                EDG_Log.Add(EDG_Log.Level_Info, "重载就绪 ｜ 包 " + workspace.Runtime.Map.Name);
            }
            else
            {
                EDG_Log.Add(EDG_Log.Level_Info, "装载就绪 ｜ 包 " + workspace.Runtime.Map.Name);
            }
            _model = ED_Edit_Model.From(workspace.Runtime.Entity_Set, workspace.Runtime.Deco_Set);
            _windows.Clear_Windows();
            _world.Configure(Workspace, _model);
            _status.Bind_Data(Workspace, _model);
            if (Workspace.Loaded == false)
            {
                _status.Set_Error("装载失败 ｜ " + Workspace.Last_Error);
            }
            _edit.Configure(_model, _world, Workspace, _status);
            _map_model = ED_Map_Edit_Model.From(Workspace.Runtime.Map);
            _map_prop = new ED_Map_Prop(Workspace.Runtime.Map.Terrain_Count);
            _page_mode.Bind_Prop(_map_prop, Workspace.Runtime.Map);
            _router.Bind_Prop(_map_prop);
            _map_edit.Configure(_map_model, _map_prop, _world, Workspace, _status);
            _log.Bind_Data(Workspace, _model);
            On_Debug_Layers_Changed();
        }
        /// <summary>
        /// 重载数据集钮——重走装载链（K100）：三包只读重装、不写盘，界面随新工作区重建。
        /// </summary>
        private void On_Reload_Pressed()
        {
            Reload_Data();
        }

        /// <summary>
        /// 选中类型事件——0 表示取消选择；无摆放实例的类型出声且不改画面（不假装成功）。
        /// </summary>
        /// <param name="type_id">类型号（0 = 取消）。</param>
        public void On_Type_Selected(int type_id)
        {
            _edit.Set_Selected_Type(type_id);
            if (type_id == 0)
            {
                _world.Clear_Highlight();
                _last_highlight_count = 0;
                GD.Print("类型高亮 ｜ 已取消");
                return;
            }
            int count = _world.Set_Highlight_Type(type_id);
            _last_highlight_count = count;
            if (count == 0)
            {
                GD.PushWarning("类型高亮 ｜ 类型号 " + type_id + " 无摆放实例");
                return;
            }
            GD.Print("类型高亮 ｜ 类型号 " + type_id + " ｜ 实例 " + count + " ｜ 点击空地即放置");
        }

        /// <summary>
        /// 冒烟（`--editor-smoke`）——本轮覆盖类型面板与高亮：选 deco 类型 → 数一致；选非 deco 类型 → 0；
        /// 取消 → 0。判据用两条独立通路（面板统计 vs 视口命中数）交叉，不靠单侧自述。
        /// </summary>
        /// <param name="types">已绑定的类型面板。</param>
        /// <param name="pick">已绑定视口的拾取读数区。</param>
        /// <param name="status">已绑定工作区的状态栏。</param>
        private async void Run_Smoke(EDG_Region_Pick pick, EDG_Region_Status status)
        {
            // 容器排序在首帧延迟执行——等两帧再判，布局类断言才读得到真实位形
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (Workspace == null)
            {
                Fail_Smoke("工作区缺失");
                return;
            }
            I_Entity_Set entities = Workspace.Runtime.Entity_Set;
            I_Map map = Workspace.Runtime.Map;
            int deco_type = 0;
            int other_type = 0;
            int next_id = entities.Next_Type_Id;
            for (int type_id = 1; type_id < next_id; type_id = type_id + 1)
            {
                if (entities.Get_Type_Key(type_id).Length == 0)
                {
                    continue;
                }
                bool is_deco = entities.Get_Category(type_id) == Entity_Category.Deco;
                if (is_deco == true && deco_type == 0 && Count_Instances(type_id) > 0)
                {
                    deco_type = type_id;
                }
                if (is_deco == false && other_type == 0)
                {
                    other_type = type_id;
                }
            }
            if (deco_type == 0)
            {
                // 数据集中装饰物实例可为空——冒烟自放一条作断言样本（只改内存模型，不写盘）
                for (int type_id = 1; type_id < next_id; type_id = type_id + 1)
                {
                    if (entities.Get_Type_Key(type_id).Length == 0)
                    {
                        continue;
                    }
                    if (entities.Get_Category(type_id) == Entity_Category.Deco)
                    {
                        deco_type = type_id;
                        break;
                    }
                }
                if (deco_type != 0)
                {
                    if (_edit.Place_At(map.Size_X / 2, map.Size_Y / 2, deco_type) != ED_Edit_Result.Edit_OK)
                    {
                        Fail_Smoke("冒烟样本放置被拒 ｜ " + _edit.Get_Last_Message());
                        return;
                    }
                }
            }
            if (deco_type == 0 || other_type == 0)
            {
                Fail_Smoke("类型表缺少可断言的样本 ｜ deco=" + deco_type + " ｜ other=" + other_type);
                return;
            }
            bool pass = true;
            string detail = string.Empty;
            int expected = Count_Instances(deco_type);
            On_Type_Selected(deco_type);
            if (_last_highlight_count != expected)
            {
                pass = false;
                detail = detail + " ｜ 高亮数不符 " + _last_highlight_count + "/" + expected;
            }
            On_Type_Selected(other_type);
            if (_last_highlight_count != 0)
            {
                pass = false;
                detail = detail + " ｜ 非 deco 类型高亮 " + _last_highlight_count;
            }
            On_Type_Selected(0);
            if (_last_highlight_count != 0)
            {
                pass = false;
                detail = detail + " ｜ 取消后仍有高亮 " + _last_highlight_count;
            }
            Vector3 origin = _orbit.Get_Camera_Position();
            KGV_Camera_State state_before = _orbit.Get_State();
            _orbit.Begin_Drag(MouseButton.Right, false);
            _orbit.Drag(new Vector2(20.0f, 0.0f));
            _orbit.End_Drag();
            KGV_Camera_State state_pan = _orbit.Get_State();
            if (state_pan.Focus_X == state_before.Focus_X && state_pan.Focus_Y == state_before.Focus_Y)
            {
                pass = false;
                detail = detail + " ｜ 右键平移未移动焦点";
            }
            Vector3 after_pan = _orbit.Get_Camera_Position();
            float pan_moved = after_pan.DistanceTo(origin);
            if (pan_moved <= 0.0001f)
            {
                pass = false;
                detail = detail + " ｜ 右键平移未移动相机";
            }
            _orbit.Zoom_By_Wheel(1);
            KGV_Camera_State state_zoom = _orbit.Get_State();
            if (state_zoom.Distance >= state_pan.Distance)
            {
                pass = false;
                detail = detail + " ｜ 滚轮未拉近";
            }
            Vector3 after_zoom = _orbit.Get_Camera_Position();
            float zoom_moved = after_zoom.DistanceTo(after_pan);
            if (zoom_moved <= 0.0001f)
            {
                pass = false;
                detail = detail + " ｜ 滚轮缩放未移动相机";
            }
            _orbit.Begin_Drag(MouseButton.Right, true);
            _orbit.Drag(new Vector2(10.0f, 0.0f));
            _orbit.End_Drag();
            KGV_Camera_State state_rotate = _orbit.Get_State();
            int yaw_delta = state_rotate.Yaw - state_zoom.Yaw;
            if (yaw_delta > KGV_Camera_State.Yaw_Full / 2)
            {
                yaw_delta = yaw_delta - KGV_Camera_State.Yaw_Full;
            }
            if (yaw_delta == 0)
            {
                pass = false;
                detail = detail + " ｜ 旋转未改偏航";
            }
            else if (yaw_delta > 0)
            {
                pass = false;
                detail = detail + " ｜ 横向旋转方向与拖动相反";
            }
            _orbit.Begin_Drag(MouseButton.Right, true);
            _orbit.Drag(new Vector2(0.0f, 10.0f));
            _orbit.End_Drag();
            KGV_Camera_State state_tilt = _orbit.Get_State();
            if (state_tilt.Pitch <= state_rotate.Pitch)
            {
                pass = false;
                detail = detail + " ｜ 纵向旋转方向与拖动相反";
            }
            KGV_Camera_State clamped = KGV_Camera_State.Create_Default(0, 0);
            clamped.Pitch = KGV_Camera_State.Pitch_Max + 1;
            _orbit.Set_State(clamped);
            if (_orbit.Get_State().Pitch != KGV_Camera_State.Pitch_Max)
            {
                pass = false;
                detail = detail + " ｜ 俯仰未钳制";
            }
            _orbit.Set_State(KGV_Camera_State.Create_Default(0, 0));
            int target_x = map.Size_X / 2;
            int target_y = map.Size_Y / 2;
            Vector2 target_screen = _world.Get_Screen_Position(_world.Get_World_Of_Cell(target_x, target_y));
            KGV_Grid_Pick_Result center_pick = pick.Refresh_Pick(target_screen);
            string pick_text = "未命中";
            if (center_pick.Hit == false)
            {
                pass = false;
                detail = detail + " ｜ 拾取未命中中心格";
            }
            else
            {
                if (System.Math.Abs(center_pick.Grid_X - target_x) > 1 || System.Math.Abs(center_pick.Grid_Y - target_y) > 1)
                {
                    pass = false;
                    detail = detail + " ｜ 格坐标往返偏移 (" + center_pick.Grid_X + "," + center_pick.Grid_Y + ")";
                }
                if (center_pick.Terrain_Id != map.Get_Terrain(center_pick.Grid_X, center_pick.Grid_Y))
                {
                    pass = false;
                    detail = detail + " ｜ 地形号与地图不符";
                }
                if (center_pick.Pass != (int)map.Get_Pass_Level(center_pick.Sub_X, center_pick.Sub_Y))
                {
                    pass = false;
                    detail = detail + " ｜ 通行等级与地图不符";
                }
                if (center_pick.Vertex_Height != map.Get_Vertex_Height(center_pick.Grid_X, center_pick.Grid_Y))
                {
                    pass = false;
                    detail = detail + " ｜ 高度与地图不符";
                }
                float hit_height = _world.Get_Visual_Height(center_pick.World_Position.X, center_pick.World_Position.Z);
                float read_height = (float)center_pick.Vertex_Height / EDG_World.Fixed_Per_Unit * EDG_World.Height_Visual_Scale;
                if (System.Math.Abs(hit_height - read_height) > 0.5f)
                {
                    pass = false;
                    detail = detail + " ｜ 命中点与读数格不一致 " + hit_height.ToString("0.###") + "/" + read_height.ToString("0.###");
                }
                pick_text = "(" + center_pick.Grid_X + "," + center_pick.Grid_Y + ") 地形 " + center_pick.Terrain_Id
                    + " 高度 " + center_pick.Vertex_Height;
            }
            Vector2 other_screen = _world.Get_Screen_Position(_world.Get_World_Of_Cell(target_x + 200, target_y));
            KGV_Grid_Pick_Result other_pick = pick.Refresh_Pick(other_screen);
            if (other_pick.Hit == false)
            {
                pass = false;
                detail = detail + " ｜ 拾取未命中偏移格";
            }
            if (other_pick.Hit == true && center_pick.Hit == true)
            {
                if (other_pick.Grid_X == center_pick.Grid_X && other_pick.Grid_Y == center_pick.Grid_Y)
                {
                    pass = false;
                    detail = detail + " ｜ 两个不同屏幕点拾取到同一格";
                }
            }
            string status_line = status.Get_Status_Line();
            if (status_line.Contains(map.Hash, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 状态栏缺地图指纹";
            }
            if (status_line.Contains("类型 " + _model.Type_Count, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 状态栏类型数不符";
            }
            if (status_line.Contains("装饰物实例 " + _model.Instance_Count, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 状态栏实例数不符";
            }
            if (map.Hash.Length != 16)
            {
                pass = false;
                detail = detail + " ｜ 地图指纹形态非法 ｜ 长度 " + map.Hash.Length;
            }
            if (string.Equals(map.Hash, entities.Hash, System.StringComparison.Ordinal) == true)
            {
                pass = false;
                detail = detail + " ｜ 两包指纹相同（疑似串用）";
            }
            (bool db0, bool dr0, bool dh0, bool dp0, bool dt0, bool dd0) = _world.Get_Debug_Visible();
            if (db0 == true || dr0 == true || dh0 == true || dp0 == true || dt0 == true || dd0 == true)
            {
                pass = false;
                detail = detail + " ｜ 渲染层默认应为关";
            }
            _toggle_bar.Set_Layers(true, true, true);
            On_Debug_Layers_Changed();
            (bool db1, bool dr1, bool dh1, bool dp1, bool dt1, bool dd1) = _world.Get_Debug_Visible();
            if (db1 == false || dr1 == false || dh1 == false || dp1 == false || dt1 == false || dd1 == false)
            {
                pass = false;
                detail = detail + " ｜ 渲染六层未全开";
            }
            (int debug_blocks, int debug_radii, int debug_heights, int debug_pick_box, int debug_pick_cylinder) = _world.Get_Debug_Counts();
            if (debug_blocks <= 0)
            {
                pass = false;
                detail = detail + " ｜ 阻挡格零实例";
            }
            if (debug_radii <= 0 || debug_radii > _model.Instance_Count)
            {
                pass = false;
                detail = detail + " ｜ 半径层实例数异常 " + debug_radii;
            }
            if (debug_heights <= 0 || debug_heights > _model.Instance_Count)
            {
                pass = false;
                detail = detail + " ｜ 高度层实例数异常 " + debug_heights;
            }
            int debug_picks = debug_pick_box + debug_pick_cylinder;
            if (debug_picks <= 0 || debug_picks > _model.Instance_Count)
            {
                pass = false;
                detail = detail + " ｜ 点击盒层实例数异常 " + debug_picks;
            }
            if (_world.Get_Terrain_Grid_Segments() <= 0)
            {
                pass = false;
                detail = detail + " ｜ 地形网格零线段";
            }
            Color block_color = Read_Layer_Color("EDG_World_Blocks");
            Color radius_color = Read_Layer_Color("EDG_World_Radii");
            Color height_color = Read_Layer_Color("EDG_World_Heights");
            Color pick_color = Read_Layer_Color("EDG_World_Picks_Cylinder");
            Color terrain_color = Read_Layer_Color("EDG_World_Terrain_Grid");
            if (Is_Same_Rgb(block_color, EDG_Colors.Debug_Block) == false)
            {
                pass = false;
                detail = detail + " ｜ 阻挡层色不符";
            }
            if (Is_Same_Rgb(terrain_color, EDG_Colors.Debug_Terrain) == false)
            {
                pass = false;
                detail = detail + " ｜ 地形网格层色不符（应为黄）";
            }
            if (Is_Same_Rgb(radius_color, EDG_Colors.Debug_Radius) == false)
            {
                pass = false;
                detail = detail + " ｜ 半径层色不符（应为硬对照色）";
            }
            if (Is_Same_Rgb(height_color, EDG_Colors.Debug_Height) == false)
            {
                pass = false;
                detail = detail + " ｜ 高度层色不符（应为软对照色）";
            }
            if (Is_Same_Rgb(pick_color, EDG_Colors.Debug_Pick) == false)
            {
                pass = false;
                detail = detail + " ｜ 点击盒层色不符（应为红）得 " + pick_color.ToString();
            }
            if (Is_Same_Rgb(radius_color, height_color) == true)
            {
                pass = false;
                detail = detail + " ｜ 半径与高度同色（软硬未分色）";
            }
            _toggle_bar.Set_Layers(false, true, false);
            On_Debug_Layers_Changed();
            (bool db2, bool dr2, bool dh2, bool dp2, bool dt2, bool dd2) = _world.Get_Debug_Visible();
            if (db2 == false || dr2 == true || dh2 == true || dp2 == true || dt2 == true || dd2 == true)
            {
                pass = false;
                detail = detail + " ｜ 分组开关不独立";
            }
            _toggle_bar.Set_Layers(false, false, false);
            On_Debug_Layers_Changed();
            (bool db3, bool dr3, bool dh3, bool dp3, bool dt3, bool dd3) = _world.Get_Debug_Visible();
            if (db3 == true || dr3 == true || dh3 == true || dp3 == true || dt3 == true || dd3 == true)
            {
                pass = false;
                detail = detail + " ｜ 全关后仍有层可见";
            }
            (bool ut4, bool ub4, bool un4) = _toggle_bar.Get_Layers();
            if (ut4 == true || ub4 == true || un4 == true)
            {
                pass = false;
                detail = detail + " ｜ 界面勾选未随视口复位";
            }
            bool body_pass = pass;
            string assembly = string.Empty;
            int seg_total = 0;
            int seg_pass = 0;
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "镜头拾取", body_pass);
            bool seg_bar = Run_Smoke_Bar(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "按钮栏", seg_bar);
            if (seg_bar == false)
            {
                pass = false;
                detail = detail + " ｜ 按钮栏段未通过";
            }
            bool seg_edit = Run_Smoke_Edit(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "编辑", seg_edit);
            if (seg_edit == false)
            {
                pass = false;
                detail = detail + " ｜ 编辑段未通过";
            }
            bool seg_box = Run_Smoke_Box(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "框选", seg_box);
            if (seg_box == false)
            {
                pass = false;
                detail = detail + " ｜ 框选段未通过";
            }
            bool seg_route = Run_Smoke_Input_Route(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "输入路由", seg_route);
            if (seg_route == false)
            {
                pass = false;
                detail = detail + " ｜ 输入路由段未通过";
            }
            bool seg_overlay = Run_Smoke_Brush_Overlay(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "笔刷浮层", seg_overlay);
            if (seg_overlay == false)
            {
                pass = false;
                detail = detail + " ｜ 笔刷浮层段未通过";
            }
            bool seg_brush_input = Run_Smoke_Brush_Input(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "笔刷输入", seg_brush_input);
            if (seg_brush_input == false)
            {
                pass = false;
                detail = detail + " ｜ 笔刷输入段未通过";
            }
            bool seg_brush_prop = Run_Smoke_Brush_Prop(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "笔刷属性", seg_brush_prop);
            if (seg_brush_prop == false)
            {
                pass = false;
                detail = detail + " ｜ 笔刷属性段未通过";
            }
            bool seg_brush_preview = Run_Smoke_Brush_Preview(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "笔刷预览", seg_brush_preview);
            if (seg_brush_preview == false)
            {
                pass = false;
                detail = detail + " ｜ 笔刷预览段未通过";
            }
            bool seg_brush_apply = Run_Smoke_Brush_Apply(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "笔刷落盘", seg_brush_apply);
            if (seg_brush_apply == false)
            {
                pass = false;
                detail = detail + " ｜ 笔刷落盘段未通过";
            }
            bool seg_render_groups = Run_Smoke_Render_Groups(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "渲染分组", seg_render_groups);
            if (seg_render_groups == false)
            {
                pass = false;
                detail = detail + " ｜ 渲染分组段未通过";
            }
            bool seg_terrain_surface = Run_Smoke_Terrain_Surface(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "地形贴图", seg_terrain_surface);
            if (seg_terrain_surface == false)
            {
                pass = false;
                detail = detail + " ｜ 地形贴图段未通过";
            }
            bool seg_terrain_lighting = Run_Smoke_Terrain_Lighting(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "地形受光", seg_terrain_lighting);
            if (seg_terrain_lighting == false)
            {
                pass = false;
                detail = detail + " ｜ 地形受光段未通过";
            }
            bool seg_chunk_cull = Run_Smoke_Chunk_Cull(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "块裁切", seg_chunk_cull);
            if (seg_chunk_cull == false)
            {
                pass = false;
                detail = detail + " ｜ 块裁切段未通过";
            }
            bool seg_palette = Run_Smoke_Palette(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "色号表", seg_palette);
            if (seg_palette == false)
            {
                pass = false;
                detail = detail + " ｜ 色号表段未通过";
            }
            bool seg_deco_color = Run_Smoke_Deco_Color(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "装饰物上色", seg_deco_color);
            if (seg_deco_color == false)
            {
                pass = false;
                detail = detail + " ｜ 装饰物上色段未通过";
            }
            bool seg_frame = Run_Smoke_Frame(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "五区", seg_frame);
            if (seg_frame == false)
            {
                pass = false;
                detail = detail + " ｜ 骨架段未通过";
            }
            bool seg_window = Run_Smoke_Window(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "窗口", seg_window);
            if (seg_window == false)
            {
                pass = false;
                detail = detail + " ｜ 窗口段未通过";
            }
            bool seg_left = Run_Smoke_Left(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "左列", seg_left);
            if (seg_left == false)
            {
                pass = false;
                detail = detail + " ｜ 左列段未通过";
            }
            bool seg_param = Run_Smoke_Param(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "参数", seg_param);
            if (seg_param == false)
            {
                pass = false;
                detail = detail + " ｜ 参数段未通过";
            }
            bool seg_bars = Run_Smoke_View_Bars(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "视口条", seg_bars);
            if (seg_bars == false)
            {
                pass = false;
                detail = detail + " ｜ 视口条段未通过";
            }
            bool seg_tabs = Run_Smoke_Tabs(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "页签", seg_tabs);
            if (seg_tabs == false)
            {
                pass = false;
                detail = detail + " ｜ 页签段未通过";
            }
            bool seg_reload = Run_Smoke_Reload(ref detail);
            Append_Assembly(ref assembly, ref seg_total, ref seg_pass, "重载", seg_reload);
            if (seg_reload == false)
            {
                pass = false;
                detail = detail + " ｜ 重载段未通过";
            }
            string assembly_verdict = "FAIL";
            if (seg_pass == seg_total)
            {
                assembly_verdict = "PASS";
            }
            GD.Print("editor_smoke_assembly ｜ " + assembly + " ｜ " + seg_pass + "/" + seg_total + " " + assembly_verdict);
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke ｜ 面板 + 镜头 + 拾取 " + verdict + " ｜ deco 类型 " + deco_type + " 实例 " + expected
                + " ｜ 非 deco 类型 " + other_type + " 实例 0 ｜ 取消 0"
                + " ｜ 平移位移 " + pan_moved.ToString("0.###")
                + " ｜ 缩放位移 " + zoom_moved.ToString("0.###")
                + " ｜ 偏航 " + state_rotate.Yaw
                + " ｜ 拾取 " + pick_text
                + " ｜ 状态 " + status_line
                + " ｜ debug 阻挡 " + debug_blocks + " 半径 " + debug_radii + " 高度 " + debug_heights
                + " 点击盒 方柱 " + debug_pick_box + " 圆柱 " + debug_pick_cylinder + detail);
            ProcessMode = ProcessModeEnum.Disabled;
            if (pass == true)
            {
                GetTree().Quit(0);
                return;
            }
            GetTree().Quit(1);
        }
        /// <summary>冒烟·视口条段——模式条按注册表列钮且切模式即换功能窗 · 地形刷模式在列可切（K113）· 勾选条默认全不勾 · 浮层两态（K96）。</summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_View_Bars(ref string detail)
        {
            bool pass = true;
            if (_mode_bar.Is_Wired() == false || _toggle_bar.Is_Wired() == false)
            {
                pass = false;
                detail = detail + " ｜ 视口条未接线";
            }
            int button_count = _mode_bar.GetChildCount();
            if (button_count != _mode_registry.Count)
            {
                pass = false;
                detail = detail + " ｜ 模式钮数不符 " + button_count + "/" + _mode_registry.Count;
            }
            if (string.Equals(_mode_bar.Get_Active(), "entity_change", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 模式条未高亮实体编辑";
            }
            if (string.Equals(_page_mode.Get_Mode(), "entity_change", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 功能窗未在实体编辑模式";
            }
            _page_mode.Set_Mode("place");
            if (string.Equals(_page_mode.Get_Mode(), "place", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 切模式未换功能窗";
            }
            On_Mode_Selected("entity_change");
            if (string.Equals(_page_mode.Get_Mode(), "entity_change", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 回实体编辑模式失败";
            }
            ED_Mode? brush_mode = _mode_registry.Find("brush");
            if (brush_mode == null)
            {
                pass = false;
                detail = detail + " ｜ 注册表缺地形刷模式";
            }
            else if (string.Equals(brush_mode.Name, "地形刷", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 地形刷显示名不符 " + brush_mode.Name;
            }
            bool brush_button = false;
            for (int i = 0; i < _mode_bar.GetChildCount(); i = i + 1)
            {
                Button? child_button = _mode_bar.GetChild(i) as Button;
                if (child_button != null && string.Equals(child_button.Text, "地形刷", System.StringComparison.Ordinal) == true)
                {
                    brush_button = true;
                }
            }
            if (brush_button == false)
            {
                pass = false;
                detail = detail + " ｜ 模式条缺地形刷钮";
            }
            On_Mode_Selected("brush");
            if (string.Equals(_mode_bar.Get_Active(), "brush", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 模式条未切到地形刷";
            }
            if (string.Equals(_page_mode.Get_Mode(), "brush", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 功能窗未切到地形刷";
            }
            if (string.Equals(_router.Get_Input_Key(), "brush", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 地形刷未把输入键设给路由器";
            }
            On_Mode_Selected("entity_change");
            (bool tb, bool tr, bool th) = _toggle_bar.Get_Layers();
            if (tb == true || tr == true || th == true)
            {
                pass = false;
                detail = detail + " ｜ 勾选条默认应为全不勾";
            }
            _tip.Show_Tip("冒烟", new Vector2(0.0f, 0.0f));
            if (_tip.Is_Shown() == false)
            {
                pass = false;
                detail = detail + " ｜ 浮层未显示";
            }
            _tip.Hide_Tip();
            if (_tip.Is_Shown() == true)
            {
                pass = false;
                detail = detail + " ｜ 浮层未收起";
            }
            Control view = GetNode<Control>("EDG_Frame/EDG_Frame_View");
            Rect2 view_rect = view.GetGlobalRect();
            float view_center_x = view_rect.Position.X + view_rect.Size.X * 0.5f;
            Control[] bars = new Control[] { _mode_bar, _toggle_bar };
            string[] bar_names = new string[] { "模式条", "勾选条" };
            for (int i = 0; i < bars.Length; i = i + 1)
            {
                Rect2 bar_rect = bars[i].GetGlobalRect();
                float bar_center_x = bar_rect.Position.X + bar_rect.Size.X * 0.5f;
                if (System.Math.Abs(bar_center_x - view_center_x) > 0.5f)
                {
                    pass = false;
                    detail = detail + " ｜ " + bar_names[i] + "未左右居中 " + bar_center_x.ToString("0.###") + "/" + view_center_x.ToString("0.###");
                }
                float bar_min_x = bars[i].GetCombinedMinimumSize().X;
                if (System.Math.Abs(bar_rect.Size.X - bar_min_x) > 0.5f)
                {
                    pass = false;
                    detail = detail + " ｜ " + bar_names[i] + "未按内容宽度 " + bar_rect.Size.X.ToString("0.###") + "/" + bar_min_x.ToString("0.###");
                }
            }
            GD.Print("editor_smoke_bars ｜ 模式 " + _mode_registry.Count + " ｜ 钮 " + button_count
                + " ｜ 激活 " + _mode_bar.Get_Active()
                + " ｜ 功能窗 " + _page_mode.Get_Mode()
                + " ｜ " + (pass == true ? "PASS" : "FAIL")
                + (pass == true ? string.Empty : detail));
            return pass;
        }
        /// <summary>
        /// 装配层摘要累加——逐项记名与去留，最后由汇总行一次打印（分层判据 · K98）。
        /// </summary>
        /// <param name="assembly">累加串（就地改写）。</param>
        /// <param name="total">项数（就地改写）。</param>
        /// <param name="passed">通过项数（就地改写）。</param>
        /// <param name="name">判据项名。</param>
        /// <param name="ok">该项是否通过。</param>
        private static void Append_Assembly(ref string assembly, ref int total, ref int passed, string name, bool ok)
        {
            if (total > 0)
            {
                assembly = assembly + " ｜ ";
            }
            string state = " FAIL";
            if (ok == true)
            {
                state = " PASS";
                passed = passed + 1;
            }
            assembly = assembly + name + state;
            total = total + 1;
        }
        /// <summary>
        /// 冒烟·骨架段——五区节点齐备、尺寸非零、互不重叠（K91 界面基线 v2 验收面）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Frame(ref string detail)
        {
            string[] names = new string[]
            {
                        "EDG_Frame/EDG_Frame_Top",
                        "EDG_Frame/EDG_Frame_Bottom",
                        "EDG_Frame/EDG_Frame_Left",
                        "EDG_Frame/EDG_Frame_Right",
                        "EDG_Frame/EDG_Frame_View"
            };
            Rect2[] rects = new Rect2[names.Length];
            bool pass = true;
            for (int i = 0; i < names.Length; i = i + 1)
            {
                if (HasNode(names[i]) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 骨架缺节点 " + names[i];
                    continue;
                }
                Control node = GetNode<Control>(names[i]);
                rects[i] = node.GetGlobalRect();
                if (rects[i].Size.X <= 0.0f || rects[i].Size.Y <= 0.0f)
                {
                    pass = false;
                    detail = detail + " ｜ 骨架节点无尺寸 " + names[i] + " " + rects[i].Size.ToString();
                }
            }
            if (pass == true)
            {
                for (int i = 0; i < rects.Length; i = i + 1)
                {
                    for (int j = i + 1; j < rects.Length; j = j + 1)
                    {
                        if (rects[i].Intersects(rects[j]) == true)
                        {
                            pass = false;
                            detail = detail + " ｜ 骨架重叠 " + names[i] + " × " + names[j];
                        }
                    }
                }
            }
            if (System.Math.Abs(rects[0].Size.Y - 30.0f) > 0.01f)
            {
                pass = false;
                detail = detail + " ｜ 顶栏高 " + rects[0].Size.Y.ToString("0") + "/30";
            }
            if (System.Math.Abs(rects[1].Size.Y - 30.0f) > 0.01f)
            {
                pass = false;
                detail = detail + " ｜ 底栏高 " + rects[1].Size.Y.ToString("0") + "/30";
            }
            ColorRect? bottom_bg = GetNodeOrNull<ColorRect>("EDG_Frame/EDG_Frame_Bottom/EDG_Bottom_Bg");
            if (bottom_bg == null)
            {
                pass = false;
                detail = detail + " ｜ 底栏黑底节点缺失";
            }
            else
            {
                Rect2 bg_rect = bottom_bg.GetGlobalRect();
                if (System.Math.Abs(bg_rect.Position.X - rects[1].Position.X) > 0.5f
                    || System.Math.Abs(bg_rect.Position.Y - rects[1].Position.Y) > 0.5f
                    || System.Math.Abs(bg_rect.Size.X - rects[1].Size.X) > 0.5f
                    || System.Math.Abs(bg_rect.Size.Y - rects[1].Size.Y) > 0.5f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏黑底未铺满";
                }
                if (bottom_bg.Color.A < 0.999f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏黑底透明";
                }
            }
            string[] bottom_regions = new string[]
            {
                        "EDG_Frame/EDG_Frame_Bottom/EDG_Region_Pick",
                        "EDG_Frame/EDG_Frame_Bottom/EDG_Region_Status"
            };
            for (int i = 0; i < bottom_regions.Length; i = i + 1)
            {
                Control? region_panel = GetNodeOrNull<Control>(bottom_regions[i]);
                if (region_panel == null)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏区域节点缺失 " + bottom_regions[i];
                    continue;
                }
                StyleBoxFlat? region_style = region_panel.GetThemeStylebox("panel") as StyleBoxFlat;
                if (region_style == null || region_style.BgColor.A > 0.0f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏区域面板非透明 " + bottom_regions[i];
                }
            }
            Control top_bar = GetNode<Control>("EDG_Frame/EDG_Frame_Top/EDG_Top_Bar");
            StyleBoxFlat? top_style = top_bar.GetThemeStylebox("panel") as StyleBoxFlat;
            if (top_style == null)
            {
                pass = false;
                detail = detail + " ｜ 顶栏面板样式缺失";
            }
            else
            {
                if (System.Math.Abs(top_style.GetMargin(Side.Left) - 10.0f) > 0.01f
                    || System.Math.Abs(top_style.GetMargin(Side.Right) - 10.0f) > 0.01f)
                {
                    pass = false;
                    detail = detail + " ｜ 顶栏内容横向边距变了 " + top_style.GetMargin(Side.Left).ToString("0.###");
                }
            }
            Control top_box = GetNode<Control>("EDG_Frame/EDG_Frame_Top/EDG_Top_Bar/Top_Bar_Box");
            float top_need = top_box.GetCombinedMinimumSize().Y;
            if (top_style != null)
            {
                top_need = top_need + top_style.GetMargin(Side.Top) + top_style.GetMargin(Side.Bottom);
            }
            if (top_need > rects[0].Size.Y + 0.01f)
            {
                pass = false;
                detail = detail + " ｜ 顶栏内容溢出 " + top_need.ToString("0.###") + "/" + rects[0].Size.Y.ToString("0");
            }
            Control pick_region = GetNode<Control>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Pick");
            StyleBoxFlat? pick_style = pick_region.GetThemeStylebox("panel") as StyleBoxFlat;
            Label pick_text = GetNode<Label>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Pick/EDG_Pick_Text");
            if (pick_style == null)
            {
                pass = false;
                detail = detail + " ｜ 拾取区面板样式缺失";
            }
            else
            {
                if (System.Math.Abs(pick_style.GetMargin(Side.Left) - 10.0f) > 0.01f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏拾取文本左边距变了 " + pick_style.GetMargin(Side.Left).ToString("0.###");
                }
                float pick_need = pick_text.GetCombinedMinimumSize().Y + pick_style.GetMargin(Side.Top) + pick_style.GetMargin(Side.Bottom);
                if (pick_need > rects[1].Size.Y + 0.01f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏拾取文本溢出 " + pick_need.ToString("0.###") + "/" + rects[1].Size.Y.ToString("0");
                }
            }
            Control status_region = GetNode<Control>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Status");
            StyleBoxFlat? status_style = status_region.GetThemeStylebox("panel") as StyleBoxFlat;
            Control status_box = GetNode<Control>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Status/Status_Box");
            if (status_style == null)
            {
                pass = false;
                detail = detail + " ｜ 状态区面板样式缺失";
            }
            else
            {
                if (System.Math.Abs(status_style.GetMargin(Side.Right) - 10.0f) > 0.01f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏状态右边距变了 " + status_style.GetMargin(Side.Right).ToString("0.###");
                }
                float status_need = status_box.GetCombinedMinimumSize().Y + status_style.GetMargin(Side.Top) + status_style.GetMargin(Side.Bottom);
                if (status_need > rects[1].Size.Y + 0.01f)
                {
                    pass = false;
                    detail = detail + " ｜ 底栏状态文本溢出 " + status_need.ToString("0.###") + "/" + rects[1].Size.Y.ToString("0");
                }
            }
            GD.Print("editor_smoke_frame ｜ 五区 " + names.Length
                + " ｜ 顶 " + rects[0].Size.Y.ToString("0")
                + " ｜ 底 " + rects[1].Size.Y.ToString("0")
                + " ｜ 左 " + rects[2].Size.X.ToString("0")
                + " ｜ 右 " + rects[3].Size.X.ToString("0")
                + " ｜ 视口 " + rects[4].Size.X.ToString("0") + "x" + rects[4].Size.Y.ToString("0")
                + " ｜ " + (pass == true ? "PASS" : "FAIL")
                + (pass == true ? string.Empty : detail));
            return pass;
        }
        /// <summary>
        /// 左列类别键表——7 大类（与 <see cref="EDG_Left_Column.Button_Keys"/> 前 7 项一致）。
        /// </summary>
        private static readonly string[] Left_Category_Keys = { "breakable", "deco", "pawn", "projectile", "item", "skill", "buff" };

        /// <summary>
        /// 全部窗口键——8 钮各对应一个（7 大类 + setting）。
        /// </summary>
        private static readonly string[] All_Window_Keys = { "cat.breakable", "cat.deco", "cat.pawn", "cat.projectile", "cat.item", "cat.skill", "cat.buff", "setting" };

        /// <summary>
        /// 类别窗口键前缀。
        /// </summary>
        private const string Window_Key_Prefix = "cat.";

        /// <summary>
        /// 类型条目键前缀。
        /// </summary>
        private const string Type_Item_Prefix = "type.";

        /// <summary>
        /// setting 窗口键。
        /// </summary>
        private const string Setting_Window_Key = "setting";

        /// <summary>
        /// 窗口尺寸初值宽。
        /// </summary>
        private const int Window_Default_Width = 300;

        /// <summary>
        /// 窗口尺寸初值高。
        /// </summary>
        private const int Window_Default_Height = 380;

        /// <summary>
        /// 参数窗口键前缀——`param.&lt;类型号&gt;`。
        /// </summary>
        private const string Param_Window_Prefix = "param.";

        /// <summary>
        /// 参数窗口尺寸初值宽。
        /// </summary>
        private const int Param_Window_Default_Width = 320;

        /// <summary>
        /// 参数窗口尺寸初值高。
        /// </summary>
        private const int Param_Window_Default_Height = 400;

        /// <summary>
        /// 左列按钮被按下——按类别键打开对应窗口（同键再按=前置，归注册表）。
        /// </summary>
        /// <param name="key">类别键（7 大类 + setting）。</param>
        private void On_Category_Pressed(string key)
        {
            if (key == Setting_Window_Key)
            {
                Open_Setting_Window();
                return;
            }
            Entity_Category category;
            if (Try_Get_Category(key, out category) == false)
            {
                GD.PushWarning("左列按钮 ｜ 未登记的类别键 ｜ " + key);
                return;
            }
            _windows.Open_Window(Build_Category_Spec(key, category));
        }

        /// <summary>
        /// 类别键 → 实体类别；未登记返回 false。
        /// </summary>
        /// <param name="key">类别键。</param>
        /// <param name="category">输出——类别。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Try_Get_Category(string key, out Entity_Category category)
        {
            category = Entity_Category.Deco;
            if (key == "breakable")
            {
                category = Entity_Category.Breakable;
                return true;
            }
            if (key == "deco")
            {
                category = Entity_Category.Deco;
                return true;
            }
            if (key == "pawn")
            {
                category = Entity_Category.Pawn;
                return true;
            }
            if (key == "projectile")
            {
                category = Entity_Category.Projectile;
                return true;
            }
            if (key == "item")
            {
                category = Entity_Category.Item;
                return true;
            }
            if (key == "skill")
            {
                category = Entity_Category.Skill;
                return true;
            }
            if (key == "buff")
            {
                category = Entity_Category.Buff;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 构造类别窗口规格——键 `cat.&lt;类别键&gt;`，条目 = 该类别全部类型。
        /// </summary>
        /// <param name="key">类别键。</param>
        /// <param name="category">实体类别。</param>
        /// <returns>窗口规格。</returns>
        private ED_Window_Spec Build_Category_Spec(string key, Entity_Category category)
        {
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = Window_Key_Prefix + key;
            spec.Title = EDG_Text.Get_Category_Name(category);
            spec.Width = Window_Default_Width;
            spec.Height = Window_Default_Height;
            spec.Items = Build_Category_Items(category);
            return spec;
        }

        /// <summary>
        /// 构造类别条目——该类别全部类型，点击回调走选中类型出口。
        /// </summary>
        /// <param name="category">实体类别。</param>
        /// <returns>条目数组。</returns>
        private ED_Window_Item[] Build_Category_Items(Entity_Category category)
        {
            System.Collections.Generic.List<ED_Window_Item> items = new System.Collections.Generic.List<ED_Window_Item>();
            for (int index = 0; index < _model.Type_Count; index = index + 1)
            {
                Type_Row? row = _model.Get_Type_At(index);
                if (row == null)
                {
                    continue;
                }
                if (row.Category != category)
                {
                    continue;
                }
                ED_Window_Item item = new ED_Window_Item();
                item.Key = Type_Item_Prefix + row.Type_Id;
                item.Text = row.Type_Id + " · " + row.Type_Key + " · 实例 " + Count_Instances(row.Type_Id);
                item.Enabled = true;
                item.Command = On_Window_Type_Item;
                items.Add(item);
            }
            return items.ToArray();
        }

        /// <summary>
        /// 类型条目被点击——解析 `type.&lt;类型号&gt;` 后走选中类型出口。
        /// </summary>
        /// <param name="key">条目键。</param>
        private void On_Window_Type_Item(string key)
        {
            if (key.StartsWith(Type_Item_Prefix, System.StringComparison.Ordinal) == false)
            {
                GD.PushWarning("类型条目 ｜ 键形态非法 ｜ " + key);
                return;
            }
            int type_id;
            if (int.TryParse(key.Substring(Type_Item_Prefix.Length), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out type_id) == false)
            {
                GD.PushWarning("类型条目 ｜ 类型号非法 ｜ " + key);
                return;
            }
            On_Type_Selected(type_id);
            Open_Param_Window(type_id);
        }

        /// <summary>
        /// 打开类型参数窗口——次级窗口（键 `param.&lt;类型号&gt;`），内容为 <see cref="EDG_Param_Editor"/>。
        /// 同键已开即前置（内容保留，不重建）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        private void Open_Param_Window(int type_id)
        {
            Type_Row? row = _model.Get_Type(type_id);
            if (row == null)
            {
                GD.PushWarning("参数窗口 ｜ 类型号未登记 ｜ " + type_id);
                return;
            }
            string key = Param_Window_Prefix + type_id;
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = key;
            spec.Title = "参数 · " + row.Type_Key;
            spec.Width = Param_Window_Default_Width;
            spec.Height = Param_Window_Default_Height;
            spec.Items = System.Array.Empty<ED_Window_Item>();
            EDG_Window? window = _windows.Open_Window(spec);
            if (window == null)
            {
                return;
            }
            string content_path = "EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items/EDG_Param_Editor";
            if (window.HasNode(content_path) == true)
            {
                return;
            }
            EDG_Param_Editor editor = new EDG_Param_Editor();
            editor.Name = "EDG_Param_Editor";
            editor.Configure(_model, type_id, _edit);
            window.Set_Content(editor);
        }

        /// <summary>
        /// 统计某类型的摆放实例数——条目文本与冒烟共用同一份口径。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>实例数。</returns>
        private int Count_Instances(int type_id)
        {
            int count = 0;
            for (int index = 0; index < _model.Instance_Count; index = index + 1)
            {
                Instance_Row? probe = _model.Get_Instance(index);
                if (probe == null)
                {
                    continue;
                }
                if (probe.Type_Id == type_id)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 数模型里某类别的类型条数——冒烟期望值的独立算法。
        /// </summary>
        /// <param name="category">实体类别。</param>
        /// <returns>类型条数。</returns>
        private int Count_Type_Rows(Entity_Category category)
        {
            int count = 0;
            for (int index = 0; index < _model.Type_Count; index = index + 1)
            {
                Type_Row? row = _model.Get_Type_At(index);
                if (row != null && row.Category == category)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 编辑模型变化——重传已开的类别窗口条目（壳不重建）。
        /// </summary>
        private void On_Model_Changed()
        {
            for (int i = 0; i < Left_Category_Keys.Length; i = i + 1)
            {
                string window_key = Window_Key_Prefix + Left_Category_Keys[i];
                if (_windows.Has_Window(window_key) == false)
                {
                    continue;
                }
                Entity_Category category;
                if (Try_Get_Category(Left_Category_Keys[i], out category) == false)
                {
                    continue;
                }
                _windows.Update_Window_Items(window_key, Build_Category_Items(category));
            }
        }

        /// <summary>
        /// 打开 setting 窗口——配置项条目（初始位形 / 主题 / 相机默认）。
        /// </summary>
        private void Open_Setting_Window()
        {
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = Setting_Window_Key;
            spec.Title = "设置";
            spec.Width = Window_Default_Width;
            spec.Height = Window_Default_Height;
            ED_Window_Item[] items = new ED_Window_Item[4];
            items[0] = Build_Setting_Item("initial_state", "初始位形：默认", null);
            items[1] = Build_Setting_Item("theme", "主题：ch4-dark", null);
            items[2] = Build_Setting_Item("camera_default", "相机默认：距离 500 · 俯仰 30° · 偏航 0°", null);
            items[3] = Build_Setting_Item("cull_distance", "镜头裁剪距离：" + (KGV_Camera_State.View_Distance_Default / 1000) + " m", null);
            spec.Items = items;
            _windows.Open_Window(spec);
        }

        /// <summary>
        /// 构造一个配置条目。
        /// </summary>
        /// <param name="key">条目键。</param>
        /// <param name="text">显示文本。</param>
        /// <param name="command">点击回调（null = 只读展示，点击无动作）。</param>
        /// <returns>条目。</returns>
        private static ED_Window_Item Build_Setting_Item(string key, string text, ED_Window_Content_Delegate? command)
        {
            ED_Window_Item item = new ED_Window_Item();
            item.Key = key;
            item.Text = text;
            item.Enabled = true;
            item.Command = command;
            return item;
        }

        /// <summary>
        /// 冒烟·左列段——8 钮可开 · 类别窗口条目与该类别类型数一致 · 合计等于类型总数 ·
        /// setting 窗 3 条 · 弹出左上角 = 鼠标点（同键再开重定 · K105 验收面）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Left(ref string detail)
        {
            ED_Workspace? workspace = Workspace;
            if (workspace == null)
            {
                detail = detail + " ｜ 左列段工作区缺失";
                return false;
            }
            bool pass = true;
            if (_left.Is_Wired() == false)
            {
                pass = false;
                detail = detail + " ｜ 左列未接线";
            }
            // [段1] 8 钮逐个按下 → 8 个窗口全开 + 类别条目数一致 + 弹出左上角 = 鼠标点
            Vector2I mouse = DisplayServer.MouseGetPosition();
            int total_items = 0;
            for (int i = 0; i < EDG_Left_Column.Button_Keys.Length; i = i + 1)
            {
                string key = EDG_Left_Column.Button_Keys[i];
                string window_key = Window_Key_Prefix + key;
                if (key == Setting_Window_Key)
                {
                    window_key = Setting_Window_Key;
                }
                Button button = _left.GetNode<Button>("EDG_Left_Btn_" + key);
                button.EmitSignal(BaseButton.SignalName.Pressed);
                if (_windows.Has_Window(window_key) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 按钮未开窗 " + key;
                    continue;
                }
                EDG_Window? window = _windows.Get_Window(window_key);
                if (window == null)
                {
                    pass = false;
                    detail = detail + " ｜ 窗口实例缺失 " + window_key;
                    continue;
                }
                ED_Window_Rect placed = window.Get_Window_Rect();
                if (placed.X != mouse.X || placed.Y != mouse.Y)
                {
                    pass = false;
                    detail = detail + " ｜ 弹出位置非鼠标点 " + window_key + " (" + placed.X + "," + placed.Y + ")";
                }
                VBoxContainer box = window.GetNode<VBoxContainer>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items");
                int listed = box.GetChildCount();
                if (key == Setting_Window_Key)
                {
                    if (listed != 4)
                    {
                        pass = false;
                        detail = detail + " ｜ 设置窗条目 " + listed + "/4";
                    }
                    continue;
                }
                Entity_Category category;
                if (Try_Get_Category(key, out category) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 类别键未登记 " + key;
                    continue;
                }
                int expected = Count_Type_Rows(category);
                if (listed != expected)
                {
                    pass = false;
                    detail = detail + " ｜ " + key + " 条目 " + listed + "/" + expected;
                }
                total_items = total_items + listed;
            }
            if (total_items != _model.Type_Count)
            {
                pass = false;
                detail = detail + " ｜ 类型合计 " + total_items + "/" + _model.Type_Count;
            }
            // [段2] 同键再开——挪位并收起后按钮 → 同一实例 · 已显示 · 左上角回鼠标点 · 尺寸不变
            EDG_Window? reopened = _windows.Get_Window("cat.breakable");
            if (reopened == null)
            {
                pass = false;
                detail = detail + " ｜ breakable 窗缺失";
            }
            else
            {
                ED_Window_Rect before = reopened.Get_Window_Rect();
                ED_Window_Rect moved = new ED_Window_Rect();
                moved.X = 500;
                moved.Y = 200;
                moved.Width = before.Width;
                moved.Height = before.Height;
                reopened.Set_Window_Rect(moved);
                _windows.Close_Window("cat.breakable");
                if (reopened.Visible == true)
                {
                    pass = false;
                    detail = detail + " ｜ 关窗后仍可见";
                }
                Button breakable_button = _left.GetNode<Button>("EDG_Left_Btn_breakable");
                breakable_button.EmitSignal(BaseButton.SignalName.Pressed);
                EDG_Window? again = _windows.Get_Window("cat.breakable");
                if (again != reopened)
                {
                    pass = false;
                    detail = detail + " ｜ 同键再开不是同一实例";
                }
                if (reopened.Visible == false)
                {
                    pass = false;
                    detail = detail + " ｜ 同键再开未显示";
                }
                ED_Window_Rect got = reopened.Get_Window_Rect();
                if (got.X != mouse.X || got.Y != mouse.Y)
                {
                    pass = false;
                    detail = detail + " ｜ 再开位置非鼠标点 (" + got.X + "," + got.Y + ")";
                }
                if (got.Width != before.Width || got.Height != before.Height)
                {
                    pass = false;
                    detail = detail + " ｜ 再开尺寸变了 " + got.Width + "x" + got.Height + "/" + before.Width + "x" + before.Height;
                }
            }
            // [段3] 左列位形——8 钮宽 100（列宽约 1/3）· 靠左 · 整列上下居中
            Control left_frame = GetNode<Control>("EDG_Frame/EDG_Frame_Left");
            Rect2 left_rect = left_frame.GetGlobalRect();
            float stack_top = float.MaxValue;
            float stack_bottom = float.MinValue;
            for (int i = 0; i < EDG_Left_Column.Button_Keys.Length; i = i + 1)
            {
                string probe_key = EDG_Left_Column.Button_Keys[i];
                Button probe_button = _left.GetNode<Button>("EDG_Left_Btn_" + probe_key);
                Rect2 button_rect = probe_button.GetGlobalRect();
                if (System.Math.Abs(button_rect.Size.X - 100.0f) > 1.0f)
                {
                    pass = false;
                    detail = detail + " ｜ 左钮宽 " + button_rect.Size.X.ToString("0.###") + "/100 " + probe_key;
                }
                if (System.Math.Abs(button_rect.Position.X - left_rect.Position.X) > 0.5f)
                {
                    pass = false;
                    detail = detail + " ｜ 左钮未靠左 " + probe_key;
                }
                if (button_rect.Position.Y < stack_top)
                {
                    stack_top = button_rect.Position.Y;
                }
                float button_bottom = button_rect.Position.Y + button_rect.Size.Y;
                if (button_bottom > stack_bottom)
                {
                    stack_bottom = button_bottom;
                }
            }
            float left_center_y = left_rect.Position.Y + left_rect.Size.Y * 0.5f;
            float stack_center_y = (stack_top + stack_bottom) * 0.5f;
            if (System.Math.Abs(stack_center_y - left_center_y) > 1.0f)
            {
                pass = false;
                detail = detail + " ｜ 左列未上下居中 " + stack_center_y.ToString("0.###") + "/" + left_center_y.ToString("0.###");
            }
            GD.Print("editor_smoke_left ｜ 钮 " + EDG_Left_Column.Button_Keys.Length
                + " ｜ 窗口 " + All_Window_Keys.Length
                + " ｜ 条目 " + total_items
                + " ｜ 设置 4 ｜ 弹位 " + mouse.X + "," + mouse.Y
                + " ｜ " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }

        /// <summary>
        /// 冒烟·参数段（K94）——类别窗口条目开参数窗口 · 行数 == 参数数 · 三形态齐备 ·
        /// 保留字符录入即拒 · 临时副本上应用（不经编辑态）→ 重装读回往返一致。
        /// 用独立冒烟配置路径与临时副本目录，不碰用户真实配置与仓库数据。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Param(ref string detail)
        {
            ED_Workspace? workspace = Workspace;
            if (workspace == null)
            {
                detail = detail + " ｜ 参数段工作区缺失";
                return false;
            }
            bool pass = true;
            // [段1] 找一个四种类型字符齐备的类型（l / i / b / s）
            int target_id = 0;
            Entity_Category target_category = Entity_Category.Deco;
            for (int index = 0; index < _model.Type_Count; index = index + 1)
            {
                Type_Row? probe = _model.Get_Type_At(index);
                if (probe == null)
                {
                    continue;
                }
                bool has_l = false;
                bool has_i = false;
                bool has_b = false;
                bool has_s = false;
                for (int k = 0; k < probe.Params.Count; k = k + 1)
                {
                    string kind = probe.Params[k].Kind;
                    if (string.Equals(kind, "l", System.StringComparison.Ordinal) == true)
                    {
                        has_l = true;
                    }
                    if (string.Equals(kind, "i", System.StringComparison.Ordinal) == true)
                    {
                        has_i = true;
                    }
                    if (string.Equals(kind, "b", System.StringComparison.Ordinal) == true)
                    {
                        has_b = true;
                    }
                    if (string.Equals(kind, "s", System.StringComparison.Ordinal) == true)
                    {
                        has_s = true;
                    }
                }
                if (has_l == true && has_i == true && has_b == true && has_s == true)
                {
                    target_id = probe.Type_Id;
                    target_category = probe.Category;
                    break;
                }
            }
            string category_key = string.Empty;
            for (int i = 0; i < Left_Category_Keys.Length; i = i + 1)
            {
                Entity_Category probe_category;
                if (Try_Get_Category(Left_Category_Keys[i], out probe_category) == true && probe_category == target_category)
                {
                    category_key = Left_Category_Keys[i];
                    break;
                }
            }
            if (target_id == 0 || category_key.Length == 0)
            {
                detail = detail + " ｜ 找不到四种类型字符齐备的类型";
                return false;
            }
            I_File_IO io = workspace.Runtime.File_IO;
            // [段2] 左列类别钮 → 类别窗口 → 类型条目 → 参数窗口
            Button left_button = _left.GetNode<Button>("EDG_Left_Btn_" + category_key);
            left_button.EmitSignal(BaseButton.SignalName.Pressed);
            EDG_Window? category_window = _windows.Get_Window(Window_Key_Prefix + category_key);
            int rows_expected = 0;
            Type_Row? type_row = _model.Get_Type(target_id);
            if (type_row != null)
            {
                rows_expected = type_row.Params.Count;
            }
            if (category_window == null)
            {
                pass = false;
                detail = detail + " ｜ 类别窗口未打开 " + category_key;
            }
            else
            {
                VBoxContainer category_items = category_window.GetNode<VBoxContainer>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items");
                string item_prefix = target_id + " · ";
                bool clicked = false;
                for (int i = 0; i < category_items.GetChildCount(); i = i + 1)
                {
                    Button item_button = category_items.GetChild<Button>(i);
                    if (item_button.Text.StartsWith(item_prefix, System.StringComparison.Ordinal) == false)
                    {
                        continue;
                    }
                    item_button.EmitSignal(BaseButton.SignalName.Pressed);
                    clicked = true;
                    break;
                }
                if (clicked == false)
                {
                    pass = false;
                    detail = detail + " ｜ 类别窗口找不到类型条目 " + target_id;
                }
            }
            EDG_Param_Editor? editor = null;
            EDG_Window? param_window = _windows.Get_Window(Param_Window_Prefix + target_id);
            if (param_window == null)
            {
                pass = false;
                detail = detail + " ｜ 参数窗口未打开 " + target_id;
            }
            else
            {
                editor = param_window.GetNodeOrNull<EDG_Param_Editor>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items/EDG_Param_Editor");
                if (editor == null)
                {
                    pass = false;
                    detail = detail + " ｜ 参数编辑器缺失";
                }
                else if (editor.Get_Row_Count() != rows_expected)
                {
                    pass = false;
                    detail = detail + " ｜ 参数行 " + editor.Get_Row_Count() + "/" + rows_expected;
                }
            }
            // [段3] 三形态 + 录入即拒
            int numeric_rows = 0;
            int bool_rows = 0;
            int text_rows = 0;
            int form_bad = 0;
            EDG_Param_Row? text_row = null;
            if (editor != null)
            {
                for (int i = 0; i < editor.Get_Row_Count(); i = i + 1)
                {
                    EDG_Param_Row? row = editor.Get_Row(i);
                    if (row == null)
                    {
                        continue;
                    }
                    string kind = row.Get_Param_Kind();
                    if (string.Equals(kind, "b", System.StringComparison.Ordinal) == true)
                    {
                        bool_rows = bool_rows + 1;
                        if (row.GetNodeOrNull<CheckBox>("EDG_Param_Input") == null)
                        {
                            form_bad = form_bad + 1;
                        }
                        continue;
                    }
                    if (row.GetNodeOrNull<LineEdit>("EDG_Param_Input") == null)
                    {
                        form_bad = form_bad + 1;
                    }
                    if (string.Equals(kind, "s", System.StringComparison.Ordinal) == true)
                    {
                        text_rows = text_rows + 1;
                        if (text_row == null)
                        {
                            text_row = row;
                        }
                        continue;
                    }
                    numeric_rows = numeric_rows + 1;
                }
                if (form_bad > 0)
                {
                    pass = false;
                    detail = detail + " ｜ 形态不符 " + form_bad;
                }
                if (numeric_rows == 0 || bool_rows == 0 || text_rows == 0)
                {
                    pass = false;
                    detail = detail + " ｜ 三形态不齐 数值 " + numeric_rows + " 布尔 " + bool_rows + " 文本 " + text_rows;
                }
            }
            if (text_row != null)
            {
                string before = text_row.Get_Value_Text();
                LineEdit? input = text_row.GetNodeOrNull<LineEdit>("EDG_Param_Input");
                if (input == null)
                {
                    pass = false;
                    detail = detail + " ｜ 文本行缺输入框";
                }
                else
                {
                    input.EmitSignal(LineEdit.SignalName.TextChanged, "bad:value");
                    if (string.Equals(text_row.Get_Value_Text(), before, System.StringComparison.Ordinal) == false)
                    {
                        pass = false;
                        detail = detail + " ｜ 保留字符未被拒";
                    }
                    if (string.Equals(input.Text, before, System.StringComparison.Ordinal) == false)
                    {
                        pass = false;
                        detail = detail + " ｜ 输入框未回滚";
                    }
                }
            }
            else if (editor != null)
            {
                pass = false;
                detail = detail + " ｜ 缺文本行";
            }
            // [段4] 临时副本应用——数据编辑不经编辑态；往返读回
            string copy_dir = System.IO.Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, "keel_editor", "smoke_data");
            io.Create_Directory(copy_dir);
            string entity_copy = copy_dir + "/" + ED_Data_Locator.Entity_File_Name;
            string deco_copy = copy_dir + "/" + ED_Data_Locator.Deco_File_Name;
            io.Write_Durable(entity_copy, io.Read_Bytes(workspace.Data_Dir + "/" + ED_Data_Locator.Entity_File_Name));
            io.Write_Durable(deco_copy, io.Read_Bytes(workspace.Data_Dir + "/" + ED_Data_Locator.Deco_File_Name));
            // 地图是装载三包之一——不全拷会得到「地图不存在」的假失败
            string map_copy = copy_dir + "/" + ED_Data_Locator.Map_File_Name;
            io.Write_Durable(map_copy, io.Read_Bytes(workspace.Data_Dir + "/" + ED_Data_Locator.Map_File_Name));
            ED_Workspace copy_workspace = ED_Workspace.Load_From(copy_dir);
            if (copy_workspace.Loaded == false)
            {
                pass = false;
                detail = detail + " ｜ 副本装载失败 ｜ " + copy_workspace.Last_Error;
            }
            else
            {
                ED_Edit_Model copy_model = ED_Edit_Model.From(copy_workspace.Runtime.Entity_Set, copy_workspace.Runtime.Deco_Set);
                EDG_Edit_Ctrl copy_edit = new EDG_Edit_Ctrl();
                copy_edit.Configure(copy_model, _world, copy_workspace, _status);
                string edit_key = string.Empty;
                string edit_old = string.Empty;
                Type_Row? copy_type = copy_model.Get_Type(target_id);
                if (copy_type != null)
                {
                    for (int i = 0; i < copy_type.Params.Count; i = i + 1)
                    {
                        if (string.Equals(copy_type.Params[i].Kind, "l", System.StringComparison.Ordinal) == true)
                        {
                            edit_key = copy_type.Params[i].Key;
                            edit_old = copy_type.Params[i].Value_Text;
                            break;
                        }
                    }
                }
                long old_number = 0;
                long.TryParse(edit_old, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out old_number);
                long after_number = old_number + 1;
                string new_value = after_number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if (edit_key.Length == 0)
                {
                    pass = false;
                    detail = detail + " ｜ 副本找不到可改的 l 类参数";
                }
                else if (copy_edit.Get_Enabled() == true)
                {
                    pass = false;
                    detail = detail + " ｜ 副本控制器不应处于编辑态";
                }
                else
                {
                    ED_Edit_Result applied = copy_edit.Apply_Params(target_id, new string[] { edit_key }, new string[] { new_value });
                    if (applied != ED_Edit_Result.Save_OK)
                    {
                        pass = false;
                        detail = detail + " ｜ 应用失败 ｜ " + copy_edit.Get_Last_Message();
                    }
                    else
                    {
                        ED_Workspace reloaded = ED_Workspace.Load_From(copy_dir);
                        if (reloaded.Loaded == false)
                        {
                            pass = false;
                            detail = detail + " ｜ 重装失败 ｜ " + reloaded.Last_Error;
                        }
                        else
                        {
                            long got = reloaded.Runtime.Entity_Set.Get_Long(target_id, edit_key);
                            if (got != after_number)
                            {
                                pass = false;
                                detail = detail + " ｜ 重装读回 " + got + " / " + after_number;
                            }
                            string[] base_lines = ED_Set_Dump.Render(workspace).Split('\n');
                            string[] new_lines = ED_Set_Dump.Render(reloaded).Split('\n');
                            if (base_lines.Length != new_lines.Length)
                            {
                                pass = false;
                                detail = detail + " ｜ 往返行数不符 " + new_lines.Length + "/" + base_lines.Length;
                            }
                            else
                            {
                                int diff_lines = 0;
                                for (int i = 0; i < base_lines.Length; i = i + 1)
                                {
                                    if (string.Equals(base_lines[i], new_lines[i], System.StringComparison.Ordinal) == false)
                                    {
                                        diff_lines = diff_lines + 1;
                                    }
                                }
                                if (diff_lines != 1)
                                {
                                    pass = false;
                                    detail = detail + " ｜ 往返差异行数 " + diff_lines;
                                }
                            }
                        }
                        ED_Edit_Result rejected = copy_edit.Apply_Params(target_id, new string[] { edit_key }, new string[] { "abc" });
                        if (rejected == ED_Edit_Result.Save_OK)
                        {
                            pass = false;
                            detail = detail + " ｜ 非法值未被拒";
                        }
                        ED_Workspace after_negative = ED_Workspace.Load_From(copy_dir);
                        if (after_negative.Loaded == true && after_negative.Runtime.Entity_Set.Get_Long(target_id, edit_key) != after_number)
                        {
                            pass = false;
                            detail = detail + " ｜ 负例后值被改";
                        }
                    }
                }
                // 复原主视口（副本 Refresh_All 冲过世界）
                _world.Set_Selected_Instance(_edit.Get_Selected_Instance());
                _world.Refresh_Decos(_model);
                _status.Refresh();
            }
            if (io.Directory_Exists(copy_dir) == true)
            {
                io.Delete_Directory(copy_dir);
            }
            GD.Print("editor_smoke_param ｜ 类型 " + target_id
                + " ｜ 行 " + rows_expected
                + " ｜ 数值 " + numeric_rows + " 布尔 " + bool_rows + " 文本 " + text_rows
                + " ｜ 录入即拒 / 往返 " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·窗口段——无限窗口机制验收面：同键单例 · 条目条数一致 · 回调挂接 · 关闭隐藏不销毁 ·
        /// 弹出左上角 = 鼠标点（同键再开重定 · K105 验收面）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Window(ref string detail)
        {
            if (Workspace == null)
            {
                detail = detail + " ｜ 工作区缺失";
                return false;
            }
            bool pass = true;
            Vector2I mouse = DisplayServer.MouseGetPosition();
            string key = "smoke.window";
            bool clicked = false;
            ED_Window_Item first = new ED_Window_Item();
            first.Key = "first";
            first.Text = "第一项";
            first.Command = delegate (string item_key) { clicked = item_key == "first"; };
            ED_Window_Item second = new ED_Window_Item();
            second.Key = "second";
            second.Text = "第二项";
            second.Enabled = false;
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = key;
            spec.Title = "冒烟窗口";
            spec.Width = 320;
            spec.Height = 400;
            spec.Items = new ED_Window_Item[] { first, second };
            // [段1] 打开 + 同键单例 + 条目条数一致 + 回调挂接
            EDG_Window? opened = _windows.Open_Window(spec);
            if (opened == null)
            {
                detail = detail + " ｜ 窗口未打开";
                return false;
            }
            if (opened.AlwaysOnTop == false)
            {
                pass = false;
                detail = detail + " ｜ 弹窗未设 always_on_top（会被主窗压住）";
            }
            if (_windows.Get_Window_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 首开窗口数 " + _windows.Get_Window_Count();
            }
            ED_Window_Rect placed = opened.Get_Window_Rect();
            if (placed.X != mouse.X || placed.Y != mouse.Y)
            {
                pass = false;
                detail = detail + " ｜ 弹出位置非鼠标点 (" + placed.X + "," + placed.Y + ")";
            }
            if (placed.Width != spec.Width || placed.Height != spec.Height)
            {
                pass = false;
                detail = detail + " ｜ 尺寸 " + placed.Width + "x" + placed.Height + "/" + spec.Width + "x" + spec.Height;
            }
            EDG_Window? again = _windows.Open_Window(spec);
            if (again != opened)
            {
                pass = false;
                detail = detail + " ｜ 同键再开不是同一实例";
            }
            if (_windows.Get_Window_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 同键再开后窗口数 " + _windows.Get_Window_Count();
            }
            VBoxContainer items_box = opened.GetNode<VBoxContainer>("EDG_Window_Body/EDG_Window_Layout/EDG_Window_Items");
            if (items_box.GetChildCount() != spec.Items.Length)
            {
                pass = false;
                detail = detail + " ｜ 条目条数 " + items_box.GetChildCount() + "/" + spec.Items.Length;
            }
            if (items_box.GetChildCount() > 0)
            {
                Button first_button = items_box.GetChild<Button>(0);
                first_button.EmitSignal(Button.SignalName.Pressed);
            }
            if (clicked == false)
            {
                pass = false;
                detail = detail + " ｜ 条目回调未触发";
            }
            // [段2] 改位置 → 关闭（隐藏不销毁）→ 同键再开 → 左上角回鼠标点
            ED_Window_Rect moved = new ED_Window_Rect();
            moved.X = 210;
            moved.Y = 230;
            moved.Width = 360;
            moved.Height = 440;
            opened.Set_Window_Rect(moved);
            _windows.Close_Window(key);
            if (opened.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 关闭后仍可见";
            }
            if (_windows.Get_Window_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 关闭后窗口数 " + _windows.Get_Window_Count();
            }
            again = _windows.Open_Window(spec);
            if (again != opened)
            {
                pass = false;
                detail = detail + " ｜ 同键再开不是同一实例";
            }
            if (opened.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 同键再开未显示";
            }
            ED_Window_Rect back = opened.Get_Window_Rect();
            if (back.X != mouse.X || back.Y != mouse.Y)
            {
                pass = false;
                detail = detail + " ｜ 再开位置非鼠标点 (" + back.X + "," + back.Y + ")";
            }
            GD.Print("editor_smoke_window ｜ 窗口 " + _windows.Get_Window_Count()
                + " ｜ 条目 " + items_box.GetChildCount()
                + " ｜ 弹位 " + back.X + "," + back.Y
                + " ｜ " + (pass == true ? "PASS" : "FAIL")
                + (pass == true ? string.Empty : detail));
            return pass;
        }
        /// <summary>
        /// 模式切换——模式条高亮、功能窗换内容、视口左键按 Input_Key 换处理器（相机手势全模式常开，不随模式开关）。
        /// </summary>
        /// <param name="key">模式键。</param>
        private void On_Mode_Selected(string key)
        {
            ED_Mode? mode = _mode_registry.Find(key);
            if (mode == null)
            {
                GD.PushWarning("模式切换 ｜ 未登记的模式键 ｜ " + key);
                return;
            }
            _mode_bar.Set_Active(key);
            _page_mode.Set_Mode(key);
            _router.Set_Input_Key(mode.Input_Key);
            Apply_Mode_Render_Defaults(key);
            GD.Print("模式切换 ｜ " + key + " ｜ 交互 " + mode.Input_Key);
        }
        /// <summary>
        /// 切模式重置渲染开关为该模式默认（口径 → docs/editor-ui.md §六 · K137）：
        /// 实体编辑 / RTS 全不勾；地形刷＝地形网格 + 阻挡格（非地形总开关关）。
        /// </summary>
        /// <param name="key">模式键。</param>
        private void Apply_Mode_Render_Defaults(string key)
        {
            bool terrain = false;
            bool blocks = false;
            bool non_terrain = false;
            if (string.Equals(key, "brush", System.StringComparison.Ordinal) == true)
            {
                terrain = true;
                blocks = true;
            }
            _toggle_bar.Set_Layers(terrain, blocks, non_terrain);
            On_Debug_Layers_Changed();
        }
        /// <summary>
        /// 地形刷一笔——笔提交回调的唯一消费方：计数与留痕，并转地图编辑控制器落地（K114 · K124）；中心按当前属性层解释。
        /// </summary>
        /// <param name="sample_x">采样中心 X（按当前属性层解释：子格 / 格 / 顶点）。</param>
        /// <param name="sample_y">采样中心 Y（按当前属性层解释：子格 / 格 / 顶点）。</param>
        private void On_Stroke_Committed(int sample_x, int sample_y)
        {
            _stroke_committed_count = _stroke_committed_count + 1;
            GD.Print("地形刷 笔 ｜ 中心 (" + sample_x + "," + sample_y + ")");
            _map_edit.On_Stroke(sample_x, sample_y);
        }
        /// <summary>渲染开关变更——界面是唯一入口，视口只认这里转过去的最终状态（命令行初态与切模式默认走同一出口）；非地形总开关同开同关装饰物实例 + 半径 + 高度 + 点击盒（K137）。</summary>
        private void On_Debug_Layers_Changed()
        {
            (bool terrain, bool blocks, bool non_terrain) = _toggle_bar.Get_Layers();
            _world.Set_Debug_Layers(blocks, non_terrain, non_terrain, non_terrain, terrain, non_terrain);
            GD.Print("渲染开关 ｜ 地形网格 " + Debug_State_Text(terrain)
                + " ｜ 阻挡格 " + Debug_State_Text(blocks)
                + " ｜ 非地形 " + Debug_State_Text(non_terrain));
        }
        /// <summary>
        /// 开关态文本——日志与冒烟共用同一写法。
        /// </summary>
        /// <param name="value">勾选态。</param>
        /// <returns>「开」或「关」。</returns>
        private static string Debug_State_Text(bool value)
        {
            if (value == true)
            {
                return "开";
            }
            return "关";
        }
        /// <summary>
        /// 读对照层实际提交的材质色——从节点 Multimesh 的网格材质取，读的是真提交数据；着色器材质（地形网格）取其 `line_color` 参数。
        /// </summary>
        /// <param name="node_name">世界节点名（EDG_World 子节点）。</param>
        /// <returns>反照率色；链路缺失时返回全零（会被判据判红）。</returns>
        private Color Read_Layer_Color(string node_name)
        {
            Node node = _world.GetNode(node_name);
            Mesh? shape = null;
            MeshInstance3D? single = node as MeshInstance3D;
            if (single != null)
            {
                shape = single.Mesh;
            }
            if (shape == null)
            {
                for (int child = 0; child < node.GetChildCount(); child = child + 1)
                {
                    MeshInstance3D? chunk = node.GetChild(child) as MeshInstance3D;
                    if (chunk != null && chunk.Mesh != null)
                    {
                        shape = chunk.Mesh;
                        break;
                    }
                }
            }
            MultiMeshInstance3D? multi = node as MultiMeshInstance3D;
            if (multi != null)
            {
                MultiMesh? multimesh = multi.Multimesh;
                if (multimesh != null)
                {
                    shape = multimesh.Mesh;
                }
            }
            if (shape == null)
            {
                return new Color(0.0f, 0.0f, 0.0f, 0.0f);
            }
            PrimitiveMesh? primitive = shape as PrimitiveMesh;
            if (primitive != null)
            {
                StandardMaterial3D? material = primitive.Material as StandardMaterial3D;
                if (material == null)
                {
                    return new Color(0.0f, 0.0f, 0.0f, 0.0f);
                }
                return material.AlbedoColor;
            }
            ShaderMaterial? shader_material = shape.SurfaceGetMaterial(0) as ShaderMaterial;
            if (shader_material != null)
            {
                Variant line_color = shader_material.GetShaderParameter("line_color");
                if (line_color.VariantType == Variant.Type.Color)
                {
                    return line_color.AsColor();
                }
                return new Color(0.0f, 0.0f, 0.0f, 0.0f);
            }
            StandardMaterial3D? surface_material = shape.SurfaceGetMaterial(0) as StandardMaterial3D;
            if (surface_material == null)
            {
                return new Color(0.0f, 0.0f, 0.0f, 0.0f);
            }
            return surface_material.AlbedoColor;
        }
        /// <summary>
        /// 比两色 RGB（忽略 alpha）——影子淡入淡出的透明度不影响分色判据。
        /// </summary>
        /// <param name="left">左色。</param>
        /// <param name="right">右色。</param>
        /// <returns>RGB 相同返回 true。</returns>
        private static bool Is_Same_Rgb(Color left, Color right)
        {
            float dr = System.Math.Abs(left.R - right.R);
            float dg = System.Math.Abs(left.G - right.G);
            float db = System.Math.Abs(left.B - right.B);
            if (dr > 0.01f || dg > 0.01f || db > 0.01f)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 取类型的点击盒半径（引擎单位）——冒烟判别用（模型里存的是千分位定点）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>半径（引擎单位）；未登记或不可解析返回 0。</returns>
        private float Get_Pick_Radius_Engine(int type_id)
        {
            Type_Row? type = _model.Get_Type(type_id);
            if (type == null)
            {
                return 0.0f;
            }
            for (int i = 0; i < type.Params.Count; i = i + 1)
            {
                if (string.Equals(type.Params[i].Key, "pick_radius", System.StringComparison.Ordinal) == false)
                {
                    continue;
                }
                long value = 0;
                if (long.TryParse(type.Params[i].Value_Text, out value) == false)
                {
                    return 0.0f;
                }
                return (float)value / EDG_World.Fixed_Per_Unit;
            }
            return 0.0f;
        }

        /// <summary>
        /// 冒烟失败出口——出声后停帧再退（Godot 的 Quit 是延迟动作，当前帧仍会跑完）。
        /// </summary>
        /// <param name="reason">失败原因。</param>
        private void Fail_Smoke(string reason)
        {
            GD.PushError("editor_smoke ｜ FAIL ｜ " + reason);
            ProcessMode = ProcessModeEnum.Disabled;
            GetTree().Quit(1);
        }

        /// <summary>
        /// 判命令行用户参数是否包含指定开关——参数取 `--` 之后的部分（与 TG 侧同口径）。
        /// </summary>
        /// <param name="name">参数名（含前导 `--`）。</param>
        /// <returns>包含返回 true。</returns>
        private static bool Has_User_Arg(string name)
        {
            string[] args = OS.GetCmdlineUserArgs();
            for (int i = 0; i < args.Length; i = i + 1)
            {
                if (string.Equals(args[i], name, System.StringComparison.Ordinal) == true)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 视口格点击——转给编辑控制器（编辑态关闭时控制器自身返回，不做事）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        public void On_Cell_Clicked(int grid_x, int grid_y)
        {
            _edit.On_Cell_Clicked(grid_x, grid_y);
        }
        /// <summary>
        /// 视口实例点击——命中点击盒的实例交给编辑控制器选中。
        /// </summary>
        /// <param name="instance_index">模型实例序号。</param>
        public void On_Instance_Clicked(int instance_index)
        {
            _edit.On_Instance_Clicked(instance_index);
        }
        /// <summary>
        /// 视口框选结果——命中实例序号数组交给编辑控制器（空数组 = 清空选中）。
        /// </summary>
        /// <param name="instance_indices">命中的模型实例序号数组。</param>
        public void On_Box_Selected(int[] instance_indices)
        {
            _edit.On_Box_Selected(instance_indices);
        }
        /// <summary>
        /// 视口格拖拽结束——转给编辑控制器。
        /// </summary>
        /// <param name="grid_x">落点格 X。</param>
        /// <param name="grid_y">落点格 Y。</param>
        public void On_Cell_Drag_End(int grid_x, int grid_y)
        {
            _edit.On_Cell_Drag_End(grid_x, grid_y);
        }
        /// <summary>
        /// 快捷键——Ctrl+S 保存 / Delete 删除选中 / Esc 清选中。
        /// 走 _Input 而不走 _UnhandledInput：视口也重写了后者，键盘在根节点一处收口更稳。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _Input(InputEvent @event)
        {
            InputEventKey? key = @event as InputEventKey;
            if (key == null)
            {
                return;
            }
            if (key.Pressed == false)
            {
                return;
            }
            if (key.Echo == true)
            {
                return;
            }
            if (key.Keycode == Key.S && key.CtrlPressed == true)
            {
                _edit.Save_Model();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Delete)
            {
                _edit.Delete_Selected();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode == Key.Escape)
            {
                _edit.Clear_Selection();
                GetViewport().SetInputAsHandled();
            }
        }
        /// <summary>
        /// 某格上是否已有实例——放置前挑空格用，与控制器同一口径（格内半开区间）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>有实例返回 true。</returns>
        private bool Has_Instance_At(int grid_x, int grid_y)
        {
            if (Workspace == null)
            {
                return false;
            }
            int cell = Workspace.Runtime.Map.Cell_Size;
            if (cell <= 0)
            {
                return false;
            }
            long low_x = (long)grid_x * cell;
            long low_y = (long)grid_y * cell;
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
                return true;
            }
            return false;
        }
        /// <summary>
        /// 从起点格向外找第一个空格——冒烟用它构造「落在空地上」的编辑动作。
        /// </summary>
        /// <param name="start_x">起点格 X。</param>
        /// <param name="start_y">起点格 Y。</param>
        /// <param name="grid_x">输出——空格 X。</param>
        /// <param name="grid_y">输出——空格 Y。</param>
        /// <returns>找到返回 true。</returns>
        private bool Find_Free_Cell(int start_x, int start_y, out int grid_x, out int grid_y)
        {
            grid_x = 0;
            grid_y = 0;
            if (Workspace == null)
            {
                return false;
            }
            I_Map map = Workspace.Runtime.Map;
            for (int dy = 0; dy < 128; dy = dy + 1)
            {
                for (int dx = 0; dx < 128; dx = dx + 1)
                {
                    int candidate_x = start_x + dx;
                    int candidate_y = start_y + dy;
                    if (map.Is_In_Grid(candidate_x, candidate_y) == false)
                    {
                        continue;
                    }
                    if (Has_Instance_At(candidate_x, candidate_y) == true)
                    {
                        continue;
                    }
                    grid_x = candidate_x;
                    grid_y = candidate_y;
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 冒烟·编辑段——放置 → 选中 → 移动 → 删除 → 非法类型拒绝，判据交叉模型与渲染两面。
        /// 本段不写盘：保存链路属 E2 验收（K81），冒烟只验内存链不被静默破坏。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Edit(ref string detail)
        {
            _edit.Set_Enabled(true);
            int deco_type = 0;
            int other_type = 0;
            for (int index = 0; index < _model.Type_Count; index = index + 1)
            {
                Type_Row? probe = _model.Get_Type_At(index);
                if (probe == null)
                {
                    continue;
                }
                if (probe.Category == Entity_Category.Deco && deco_type == 0)
                {
                    deco_type = probe.Type_Id;
                }
                if (probe.Category != Entity_Category.Deco && other_type == 0)
                {
                    other_type = probe.Type_Id;
                }
            }
            if (deco_type == 0 || other_type == 0)
            {
                detail = detail + " ｜ 编辑段缺样本 deco=" + deco_type + " other=" + other_type;
                return false;
            }
            bool pass = true;
            int before = _model.Instance_Count;
            int grid_x = 0;
            int grid_y = 0;
            int new_instance = -1;
            if (Workspace == null)
            {
                detail = detail + " ｜ 工作区未就绪";
                return false;
            }
            I_Map smoke_map = Workspace.Runtime.Map;
            float pick_radius = Get_Pick_Radius_Engine(deco_type);
            for (int attempt = 0; attempt < 24 && new_instance < 0; attempt = attempt + 1)
            {
                if (Find_Free_Cell(smoke_map.Size_X / 2 + attempt * 64, smoke_map.Size_Y / 2, out grid_x, out grid_y) == false)
                {
                    continue;
                }
                if (_edit.Place_At(grid_x, grid_y, deco_type) != ED_Edit_Result.Edit_OK)
                {
                    detail = detail + " ｜ 放置被拒 ｜ " + _edit.Get_Last_Message();
                    return false;
                }
                int candidate = _model.Instance_Count - 1;
                int probe_center = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(candidate, 0.0f));
                int probe_near = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(candidate, pick_radius * 0.5f));
                int probe_far = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(candidate, pick_radius * 1.5f));
                if (probe_center == candidate && probe_near == candidate && probe_far == -1)
                {
                    new_instance = candidate;
                    break;
                }
                // 该落点被别的点击盒挡住射线——撤掉本次放置换点重放（冒烟只认「三点判定自洽」的落点）
                _model.Remove_Instance(_model.Instance_Count - 1);
            }
            if (new_instance < 0)
            {
                detail = detail + " ｜ 找不到可被盒判命中的空格用于放置";
                return false;
            }
            if (_model.Instance_Count != before + 1)
            {
                pass = false;
                detail = detail + " ｜ 放置后模型实例数 " + _model.Instance_Count + "/" + (before + 1);
            }
            if (_world.Get_Instance_Count() != before + 1)
            {
                pass = false;
                detail = detail + " ｜ 放置后渲染数 " + _world.Get_Instance_Count() + "/" + (before + 1);
            }
            int center_hit = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(new_instance, 0.0f));
            if (center_hit != new_instance)
            {
                pass = false;
                detail = detail + " ｜ 盒判中心未命中 ｜ 得 " + center_hit + " / 期 " + new_instance;
            }
            int near_hit = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(new_instance, pick_radius * 0.5f));
            if (near_hit != new_instance)
            {
                pass = false;
                detail = detail + " ｜ 盒判 0.5r 未命中（应超出所在格仍中）｜ 得 " + near_hit;
            }
            int far_hit = _world.Pick_Instance_At(_world.Screen_Point_Of_Instance(new_instance, pick_radius * 1.5f));
            if (far_hit != -1)
            {
                pass = false;
                detail = detail + " ｜ 盒判 1.5r 仍命中 ｜ 得 " + far_hit;
            }
            _world.Set_Hover_Instance(center_hit);
            if (_world.Get_Hover_Instance() != center_hit)
            {
                pass = false;
                detail = detail + " ｜ 预选态未生效";
            }
            _world.Set_Hover_Instance(-1);
            Vector2 box_center = _world.Screen_Point_Of_Instance(new_instance, 0.0f);
            Rect2 box_rect = new Rect2(box_center - new Vector2(2.0f, 2.0f), new Vector2(4.0f, 4.0f));
            int[] box_buffer = new int[64];
            int box_count = _world.Box_Select_At(box_rect, box_buffer);
            bool box_hit = false;
            for (int i = 0; i < box_count; i = i + 1)
            {
                if (box_buffer[i] == new_instance)
                {
                    box_hit = true;
                }
            }
            if (box_hit == false)
            {
                pass = false;
                detail = detail + " ｜ 框选未命中盒底中心 ｜ 得 " + box_count;
            }
            if (_world.Box_Select_At(new Rect2(-9999.0f, -9999.0f, 1.0f, 1.0f), box_buffer) != 0)
            {
                pass = false;
                detail = detail + " ｜ 框选空矩形命中非 0";
            }
            _edit.On_Box_Selected(new int[] { new_instance });
            if (_edit.Get_Selected_Instances().Length != 1)
            {
                pass = false;
                detail = detail + " ｜ 框选命中未入选中集";
            }
            _edit.On_Box_Selected(new int[0]);
            if (_edit.Get_Selected_Instances().Length != 0)
            {
                pass = false;
                detail = detail + " ｜ 空框未清空选中";
            }
            _edit.On_Instance_Clicked(center_hit);
            if (_edit.Get_Selected_Instance() != new_instance)
            {
                pass = false;
                detail = detail + " ｜ 新实例选不中";
            }
            if (_world.Get_Selected_Instance() != _edit.Get_Selected_Instance())
            {
                pass = false;
                detail = detail + " ｜ 选中态与视口不一致";
            }
            int old_x = 0;
            Instance_Row? selected_row = _model.Get_Instance(_edit.Get_Selected_Instance());
            if (selected_row != null)
            {
                old_x = selected_row.X;
            }
            int move_x = 0;
            int move_y = 0;
            if (Find_Free_Cell(grid_x + 1, grid_y, out move_x, out move_y) == false)
            {
                pass = false;
                detail = detail + " ｜ 找不到目标空格用于移动";
            }
            else
            {
                if (_edit.Move_Selected(move_x, move_y) != ED_Edit_Result.Edit_OK)
                {
                    pass = false;
                    detail = detail + " ｜ 移动被拒 ｜ " + _edit.Get_Last_Message();
                }
                Instance_Row? moved_row = _model.Get_Instance(_edit.Get_Selected_Instance());
                if (moved_row == null)
                {
                    pass = false;
                    detail = detail + " ｜ 移动后实例丢失";
                }
                else
                {
                    if (moved_row.X == old_x)
                    {
                        pass = false;
                        detail = detail + " ｜ 移动后坐标未变";
                    }
                }
            }
            if (_edit.Place_At(grid_x, grid_y, other_type) != ED_Edit_Result.Edit_Rejected)
            {
                pass = false;
                detail = detail + " ｜ 非 deco 类型放置未被拒";
            }
            if (_model.Instance_Count != before + 1)
            {
                pass = false;
                detail = detail + " ｜ 拒绝后实例数被改 " + _model.Instance_Count;
            }
            if (_edit.Delete_Selected() != ED_Edit_Result.Edit_OK)
            {
                pass = false;
                detail = detail + " ｜ 删除被拒 ｜ " + _edit.Get_Last_Message();
            }
            if (_model.Instance_Count != before)
            {
                pass = false;
                detail = detail + " ｜ 删除后实例数 " + _model.Instance_Count + "/" + before;
            }
            if (_world.Get_Selected_Instance() != -1)
            {
                pass = false;
                detail = detail + " ｜ 删除后选中未清";
            }
            _edit.Set_Enabled(false);
            string edit_verdict = "FAIL";
            if (pass == true)
            {
                edit_verdict = "PASS";
            }
            GD.Print("editor_smoke_edit ｜ 放置 / 选中 / 移动 / 删除 / 非法拒绝 " + edit_verdict
                + " ｜ 实例 " + _model.Instance_Count + " ｜ 渲染 " + _world.Get_Instance_Count());
            return pass;
        }
        /// <summary>
        /// 冒烟·框选段——实体编辑 / RTS 两模式长按都可框选；按下点在已选中点击盒上时长按不转框选（K108）。
        /// 走处理器 On_Left_Press / On_Tick / On_Left_Release 三个受控时刻入口，不经真实鼠标。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Box(ref string detail)
        {
            bool pass = true;
            int sample = -1;
            Vector2 center = Vector2.Zero;
            for (int i = 0; i < _model.Instance_Count && sample < 0; i = i + 1)
            {
                Vector2 point = _world.Screen_Point_Of_Instance(i, 0.0f);
                if (_world.Pick_Instance_At(point) == i)
                {
                    sample = i;
                    center = point;
                }
            }
            if (sample < 0)
            {
                detail = detail + " ｜ 框选段找不到可命中的实例样本";
                return false;
            }
            On_Mode_Selected("entity_change");
            EDG_View_Input_Handler? entity_handler = _router.Get_Handler();
            if (entity_handler == null)
            {
                detail = detail + " ｜ 实体编辑模式未挂左键处理器";
                return false;
            }
            _edit.Set_Enabled(true);
            _edit.Clear_Selection();
            entity_handler.On_Left_Press(center, 1000);
            entity_handler.On_Tick(1250);
            if (entity_handler.Get_Box_Dragging() == false)
            {
                pass = false;
                detail = detail + " ｜ 实体编辑长按未进拉框";
            }
            entity_handler.On_Left_Release(new Vector2(center.X + 20.0f, center.Y + 20.0f), 1300);
            if (entity_handler.Get_Box_Dragging() == true)
            {
                pass = false;
                detail = detail + " ｜ 实体编辑框选松手后拉框态未清";
            }
            if (Contains_Selected_Instance(_edit.Get_Selected_Instances(), sample) == false)
            {
                pass = false;
                detail = detail + " ｜ 实体编辑框选未命中样本实例";
            }
            entity_handler.On_Left_Press(center, 2000);
            if (entity_handler.Get_Box_Blocked() == false)
            {
                pass = false;
                detail = detail + " ｜ 按下已选中点击盒未出门禁";
            }
            entity_handler.On_Tick(2300);
            if (entity_handler.Get_Box_Dragging() == true)
            {
                pass = false;
                detail = detail + " ｜ 门禁成立仍进了拉框";
            }
            _edit.Set_Enabled(false);
            entity_handler.On_Left_Release(center, 2400);
            On_Mode_Selected("rts");
            EDG_View_Input_Handler? rts_handler = _router.Get_Handler();
            if (rts_handler == null)
            {
                detail = detail + " ｜ RTS 模式未挂左键处理器";
                return false;
            }
            _edit.Set_Enabled(true);
            _edit.Clear_Selection();
            rts_handler.On_Left_Press(center, 3000);
            rts_handler.On_Tick(3250);
            if (rts_handler.Get_Box_Dragging() == false)
            {
                pass = false;
                detail = detail + " ｜ RTS 模式长按未进拉框";
            }
            rts_handler.On_Left_Release(new Vector2(center.X + 20.0f, center.Y + 20.0f), 3300);
            if (Contains_Selected_Instance(_edit.Get_Selected_Instances(), sample) == false)
            {
                pass = false;
                detail = detail + " ｜ RTS 模式框选未命中样本实例";
            }
            On_Mode_Selected("entity_change");
            _edit.Clear_Selection();
            _edit.Set_Enabled(false);
            GD.Print("editor_smoke_box ｜ 实体编辑 / RTS 框选 + 已选中点击盒门禁 " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·输入路由段——切模式即换左键处理器（K111）：两模式各有处理器 · 未登记输入键出声且不挂处理器。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Input_Route(ref string detail)
        {
            bool pass = true;
            On_Mode_Selected("entity_change");
            if (string.Equals(_router.Get_Input_Key(), "entity_change", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 实体编辑未把输入键设给路由器";
            }
            EDG_View_Input_Handler? entity_handler = _router.Get_Handler();
            if (_router.Has_Handler() == false || (entity_handler is EDG_View_Input_Entity_Change) == false)
            {
                pass = false;
                detail = detail + " ｜ 切到实体编辑未换到实体编辑处理器";
            }
            On_Mode_Selected("rts");
            EDG_View_Input_Handler? rts_handler = _router.Get_Handler();
            if (_router.Has_Handler() == false || (rts_handler is EDG_View_Input_Rts) == false)
            {
                pass = false;
                detail = detail + " ｜ 切到 RTS 未换到 RTS 处理器";
            }
            if (entity_handler == rts_handler)
            {
                pass = false;
                detail = detail + " ｜ 两模式指向同一处理器实例";
            }
            _router.Set_Input_Key("未登记的输入键");
            if (_router.Has_Handler() == true)
            {
                pass = false;
                detail = detail + " ｜ 未登记输入键仍挂着处理器";
            }
            On_Mode_Selected("entity_change");
            if (_router.Has_Handler() == false)
            {
                pass = false;
                detail = detail + " ｜ 回实体编辑模式未恢复处理器";
            }
            GD.Print("editor_smoke_input_route ｜ 输入键 " + _router.Get_Input_Key()
                + " ｜ 有处理器 " + _router.Has_Handler()
                + " ｜ " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·笔刷浮层段——受控入口给三层采样集 → 高亮数 == 采样数 · 越界样本拒绝 · 清空归零（K112 · 三层同形）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Brush_Overlay(ref string detail)
        {
            bool pass = true;
            if (_brush_overlay.Get_Sample_Count() != 0)
            {
                pass = false;
                detail = detail + " ｜ 浮层初态非空";
            }
            I_Map? map = _world.Map;
            if (map == null)
            {
                detail = detail + " ｜ 地图未装载，笔刷浮层段无法断言";
                return false;
            }
            int size_x = map.Size_X;
            int size_y = map.Size_Y;

            // [段1] 地形层——整格口径
            int total = size_x * size_y;
            int cell_a = (size_x / 2) + (size_y / 2) * size_x;
            int cell_b = cell_a + 1;
            _brush_overlay.Set_Samples(ED_Map_Layer.Terrain, new int[] { cell_a, cell_b });
            if (_brush_overlay.Get_Sample_Count() != 2 || _brush_overlay.Get_Layer() != ED_Map_Layer.Terrain)
            {
                pass = false;
                detail = detail + " ｜ 地形层高亮数不符 " + _brush_overlay.Get_Sample_Count();
            }
            if (_brush_overlay.Mesh == null)
            {
                pass = false;
                detail = detail + " ｜ 地形层高亮集未出网格";
            }
            _brush_overlay.Set_Samples(ED_Map_Layer.Terrain, new int[] { cell_a, -1, total + 5 });
            if (_brush_overlay.Get_Sample_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 地形层越界格未被拒 " + _brush_overlay.Get_Sample_Count();
            }
            _brush_overlay.Clear_Cells();
            if (_brush_overlay.Get_Sample_Count() != 0 || _brush_overlay.Mesh != null)
            {
                pass = false;
                detail = detail + " ｜ 清空未归零";
            }

            // [段2] 通行层——子格口径（总点数 = Size_X×4 × Size_Y×4）
            int sub_w = size_x * I_Map.Sub_Per_Cell;
            int sub_total = sub_w * (size_y * I_Map.Sub_Per_Cell);
            int sub_a = sub_w + 1;
            _brush_overlay.Set_Samples(ED_Map_Layer.Pass, new int[] { sub_a, sub_a + 1 });
            if (_brush_overlay.Get_Sample_Count() != 2 || _brush_overlay.Get_Layer() != ED_Map_Layer.Pass)
            {
                pass = false;
                detail = detail + " ｜ 通行层高亮数不符 " + _brush_overlay.Get_Sample_Count();
            }
            if (_brush_overlay.Mesh == null)
            {
                pass = false;
                detail = detail + " ｜ 通行层高亮集未出网格";
            }
            _brush_overlay.Set_Samples(ED_Map_Layer.Pass, new int[] { sub_a, sub_total + 1 });
            if (_brush_overlay.Get_Sample_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 通行层越界子格未被拒 " + _brush_overlay.Get_Sample_Count();
            }
            _brush_overlay.Clear_Cells();

            // [段3] 高度层——顶点口径（总点数 = (Size_X+1) × (Size_Y+1)）
            int vertex_w = size_x + 1;
            int vertex_total = vertex_w * (size_y + 1);
            int vertex_a = vertex_w + 1;
            _brush_overlay.Set_Samples(ED_Map_Layer.Height, new int[] { vertex_a, vertex_a + 1 });
            if (_brush_overlay.Get_Sample_Count() != 2 || _brush_overlay.Get_Layer() != ED_Map_Layer.Height)
            {
                pass = false;
                detail = detail + " ｜ 高度层高亮数不符 " + _brush_overlay.Get_Sample_Count();
            }
            if (_brush_overlay.Mesh == null)
            {
                pass = false;
                detail = detail + " ｜ 高度层高亮集未出网格";
            }
            _brush_overlay.Set_Samples(ED_Map_Layer.Height, new int[] { vertex_a, vertex_total + 3 });
            if (_brush_overlay.Get_Sample_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 高度层越界顶点未被拒 " + _brush_overlay.Get_Sample_Count();
            }
            _brush_overlay.Clear_Cells();
            if (_brush_overlay.Get_Sample_Count() != 0 || _brush_overlay.Mesh != null)
            {
                pass = false;
                detail = detail + " ｜ 清空未归零（末段）";
            }
            GD.Print("editor_smoke_brush_overlay ｜ 三层 高亮 2 → 越界拒 1 → 清空 0 ｜ " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·笔刷输入段——地形刷左键单击一笔（K128）· 拖拽不成笔（K128 莎裁）· 松手不补写 · hover 一格 · 落盘次数 == 笔数。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Brush_Input(ref string detail)
        {
            bool pass = true;
            I_Map? map = _world.Map;
            if (map == null)
            {
                detail = detail + " ｜ 地图未装载，笔刷输入段无法断言";
                return false;
            }
            On_Mode_Selected("brush");
            EDG_View_Input_Handler? handler = _router.Get_Handler();
            EDG_View_Input_Brush? brush_handler = handler as EDG_View_Input_Brush;
            if (_router.Has_Handler() == false || brush_handler == null)
            {
                detail = detail + " ｜ 地形刷模式未挂地形刷处理器";
                return false;
            }
            if (string.Equals(_router.Get_Input_Key(), "brush", System.StringComparison.Ordinal) == false)
            {
                detail = detail + " ｜ 地形刷未把输入键设给路由器";
                return false;
            }
            int stroke_before = brush_handler.Get_Stroke_Count();
            int committed_before = _stroke_committed_count;
            // 冒烟输入段不落盘（K124 起一笔即写盘）——临时关编辑态门禁，段末恢复
            _map_edit.Set_Enabled(false);
            int center_x = map.Size_X / 2;
            int center_y = map.Size_Y / 2;
            Vector2 a = _world.Get_Screen_Position(_world.Get_World_Of_Cell(center_x, center_y));
            Vector2 b = _world.Get_Screen_Position(_world.Get_World_Of_Cell(center_x + 2, center_y));
            Vector2 c = _world.Get_Screen_Position(_world.Get_World_Of_Cell(center_x + 4, center_y));
            brush_handler.On_Left_Press(a, 5000);
            if (brush_handler.Get_Stroke_Count() - stroke_before != 1)
            {
                pass = false;
                detail = detail + " ｜ 左键按下未成笔";
            }
            if (_brush_overlay.Get_Sample_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 按下后高亮格数非 1 ｜ " + _brush_overlay.Get_Sample_Count();
            }
            brush_handler.On_Mouse_Move(a);
            brush_handler.On_Mouse_Move(b);
            brush_handler.On_Mouse_Move(c);
            if (brush_handler.Get_Stroke_Count() - stroke_before != 1)
            {
                pass = false;
                detail = detail + " ｜ 拖拽连续已成笔（K128 只做单击）｜ 笔 " + (brush_handler.Get_Stroke_Count() - stroke_before);
            }
            brush_handler.On_Left_Release(c, 5200);
            if (brush_handler.Get_Stroke_Count() - stroke_before != 1)
            {
                pass = false;
                detail = detail + " ｜ 松手补写了笔";
            }
            brush_handler.On_Mouse_Move(a);
            if (brush_handler.Get_Stroke_Count() - stroke_before != 1)
            {
                pass = false;
                detail = detail + " ｜ 未按下时移动成笔";
            }
            int stroke_delta = brush_handler.Get_Stroke_Count() - stroke_before;
            int committed_delta = _stroke_committed_count - committed_before;
            if (committed_delta != stroke_delta)
            {
                pass = false;
                detail = detail + " ｜ 落盘次数与笔数不符 " + committed_delta + "/" + stroke_delta;
            }
            if (stroke_delta != 1)
            {
                pass = false;
                detail = detail + " ｜ 笔数不符 ｜ " + stroke_delta;
            }
            _map_edit.Set_Enabled(true);
            On_Mode_Selected("entity_change");
            if (_brush_overlay.Get_Sample_Count() != 0)
            {
                pass = false;
                detail = detail + " ｜ 失活未清高亮";
            }
            if ((_router.Get_Handler() is EDG_View_Input_Entity_Change) == false)
            {
                pass = false;
                detail = detail + " ｜ 回实体编辑未恢复处理器";
            }
            GD.Print("editor_smoke_brush_input ｜ 笔 " + stroke_delta + " ｜ 提交 " + committed_delta
                + " ｜ " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·笔刷属性段（K123）——三面各可改 · 切层回显各层存值 · 值域外拒绝并回滚 · 回显与存储值一致。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Brush_Prop(ref string detail)
        {
            bool pass = true;
            ED_Map_Prop? prop = _map_prop;
            if (prop == null)
            {
                GD.Print("editor_smoke_brush_prop ｜ 属性未绑定 ｜ FAIL" + detail);
                return false;
            }
            Control prop_box = _page_mode.GetNode<Control>("EDG_Mode_Box/EDG_Mode_Prop");
            Button pass_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Pass");
            Button terrain_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Terrain");
            Button height_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Height");
            LineEdit value_input = _page_mode.GetNode<LineEdit>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Value");
            Label echo = _page_mode.GetNode<Label>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Echo");
            I_Map? map = _world.Map;
            string terrain_2_key = string.Empty;
            if (map != null)
            {
                terrain_2_key = map.Get_Terrain_Key(2);
            }
            string expected_terrain = "地形 ｜ 2（" + terrain_2_key + "）";
            int rejected = 0;

            // [段1] 属性区显隐随模式
            On_Mode_Selected("entity_change");
            if (prop_box.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 非地形刷模式属性区不应显示";
            }
            On_Mode_Selected("brush");
            if (prop_box.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 地形刷模式属性区未显示";
            }

            // [段2] 默认层 = 地形；值写入并回显
            if (prop.Get_Layer() != ED_Map_Layer.Terrain)
            {
                pass = false;
                detail = detail + " ｜ 默认属性层应为地形";
            }
            if (string.Equals(echo.Text, "地形 ｜ " + prop.Get_Value() + "（未铺设）", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 地形默认回显不符 ｜ " + echo.Text;
            }
            value_input.EmitSignal(LineEdit.SignalName.TextChanged, "2");
            if (prop.Get_Value() != 2 || string.Equals(echo.Text, expected_terrain, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 地形值写入或回显不符 ｜ " + echo.Text;
            }

            // [段3] 切通行层——各自保留 + 独占高亮 + 值可改
            pass_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (prop.Get_Layer() != ED_Map_Layer.Pass)
            {
                pass = false;
                detail = detail + " ｜ 通行层未切到";
            }
            if (pass_button.ButtonPressed == false || terrain_button.ButtonPressed == true)
            {
                pass = false;
                detail = detail + " ｜ 通行钮未独占高亮";
            }
            if (string.Equals(echo.Text, "通行 ｜ 0（自由）", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 通行默认回显不符 ｜ " + echo.Text;
            }
            value_input.EmitSignal(LineEdit.SignalName.TextChanged, "3");
            if (prop.Get_Value() != 3 || string.Equals(echo.Text, "通行 ｜ 3（不可存在）", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 通行值写入或回显不符 ｜ " + echo.Text;
            }

            // [段4] 切高度层——值可改
            height_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (prop.Get_Layer() != ED_Map_Layer.Height)
            {
                pass = false;
                detail = detail + " ｜ 高度层未切到";
            }
            if (height_button.ButtonPressed == false || pass_button.ButtonPressed == true)
            {
                pass = false;
                detail = detail + " ｜ 高度钮未独占高亮";
            }
            value_input.EmitSignal(LineEdit.SignalName.TextChanged, "1250");
            if (prop.Get_Value() != 1250 || string.Equals(echo.Text, "高度 ｜ 1250", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 高度值写入或回显不符 ｜ " + echo.Text;
            }

            // [段5] 切回地形层——保留值回显
            terrain_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (prop.Get_Layer() != ED_Map_Layer.Terrain)
            {
                pass = false;
                detail = detail + " ｜ 未切回地形层";
            }
            if (prop.Get_Value() != 2 || string.Equals(echo.Text, expected_terrain, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 三层值未各自保留 ｜ " + echo.Text;
            }
            if (string.Equals(value_input.Text, "2", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 切层后输入框未回填 ｜ " + value_input.Text;
            }

            // [段6] 值域外与非整数输入被拒并回滚
            value_input.EmitSignal(LineEdit.SignalName.TextChanged, "99");
            if (prop.Get_Value() != 2 || string.Equals(value_input.Text, "2", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 值域外输入未被拒 ｜ " + value_input.Text;
            }
            else
            {
                rejected = rejected + 1;
            }
            value_input.EmitSignal(LineEdit.SignalName.TextChanged, "abc");
            if (prop.Get_Value() != 2 || string.Equals(value_input.Text, "2", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 非整数输入未被拒 ｜ " + value_input.Text;
            }
            else
            {
                rejected = rejected + 1;
            }

            // [段7] 收尾——回实体编辑，属性区隐藏
            On_Mode_Selected("entity_change");
            if (prop_box.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 切回实体编辑后属性区未隐藏";
            }
            GD.Print("editor_smoke_brush_prop ｜ 层 3 ｜ 值 3 ｜ 拒绝 " + rejected + " ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·笔刷预览段（K127）——16 钮齐备 · 按类型钮换状态并独占高亮 · 回显一致 ·
        /// hover 浮层格集 == `ED_Map_Brush.Get_Points` 同参采样集（圆2 / 矩形3×5 / 贴边跳过 / 单点）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Brush_Preview(ref string detail)
        {
            bool pass = true;
            I_Map? map = _world.Map;
            ED_Map_Prop? prop = _map_prop;
            if (map == null || prop == null)
            {
                detail = detail + " ｜ 地图或属性未就绪，笔刷预览段无法断言";
                return false;
            }
            GridContainer brush_box = _page_mode.GetNode<GridContainer>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush");
            if (brush_box.GetChildCount() != 16)
            {
                pass = false;
                detail = detail + " ｜ 笔刷钮数不符 " + brush_box.GetChildCount();
            }
            Label brush_echo = _page_mode.GetNode<Label>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush_Echo");
            Button point_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush/EDG_Mode_Prop_Brush_Point");
            Button circle_2_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush/EDG_Mode_Prop_Brush_Circle_2");
            Button rect_3_5_button = _page_mode.GetNode<Button>("EDG_Mode_Box/EDG_Mode_Prop/EDG_Mode_Prop_Brush/EDG_Mode_Prop_Brush_Rect_3_5");
            On_Mode_Selected("brush");
            EDG_View_Input_Handler? handler = _router.Get_Handler();
            EDG_View_Input_Brush? brush = handler as EDG_View_Input_Brush;
            if (brush == null)
            {
                detail = detail + " ｜ 地形刷模式未挂地形刷处理器";
                return false;
            }
            prop.Set_Layer(ED_Map_Layer.Terrain);
            int center_x = map.Size_X / 2;
            int center_y = map.Size_Y / 2;
            Vector2 center_screen = _world.Get_Screen_Position(_world.Get_World_Of_Cell(center_x, center_y));
            int preview_matches = 0;

            // [段1] 默认单点；按「圆2」钮 → 类型切换 + 独占高亮 + 回显
            if (prop.Get_Brush_Type() != ED_Map_Brush_Type.Point)
            {
                pass = false;
                detail = detail + " ｜ 默认笔刷类型应为点";
            }
            circle_2_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (prop.Get_Brush_Type() != ED_Map_Brush_Type.Circle_2)
            {
                pass = false;
                detail = detail + " ｜ 圆2钮未切入笔刷类型";
            }
            if (circle_2_button.ButtonPressed == false || point_button.ButtonPressed == true)
            {
                pass = false;
                detail = detail + " ｜ 笔刷钮未独占高亮";
            }
            if (string.Equals(brush_echo.Text, "圆 ｜ 半径 2", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 圆2回显不符 ｜ " + brush_echo.Text;
            }

            // [段2] hover → 浮层格集 == 采样集（圆2）
            brush.On_Mouse_Move(center_screen);
            int[] expect_circle = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Circle_2, center_x, center_y, map.Size_X, map.Size_Y);
            if (Same_Points(_brush_overlay.Get_Samples(), expect_circle) == false)
            {
                pass = false;
                detail = detail + " ｜ 圆2预览集与采样集不符 ｜ 浮层 " + _brush_overlay.Get_Sample_Count() + " / 期望 " + expect_circle.Length;
            }
            else
            {
                preview_matches = preview_matches + 1;
            }

            // [段3] 换「矩形 3×5」→ 集随之换
            rect_3_5_button.EmitSignal(BaseButton.SignalName.Pressed);
            int[] expect_rect = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Rect_3_5, center_x, center_y, map.Size_X, map.Size_Y);
            brush.On_Mouse_Move(center_screen);
            if (Same_Points(_brush_overlay.Get_Samples(), expect_rect) == false)
            {
                pass = false;
                detail = detail + " ｜ 矩形3×5预览集与采样集不符 ｜ 浮层 " + _brush_overlay.Get_Sample_Count() + " / 期望 " + expect_rect.Length;
            }
            else
            {
                preview_matches = preview_matches + 1;
            }

            // [段4] 贴边（0,0）→ 出图点跳过与采样集一致
            Vector2 corner_screen = _world.Get_Screen_Position(_world.Get_World_Of_Cell(0, 0));
            brush.On_Mouse_Move(corner_screen);
            int[] expect_corner = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Rect_3_5, 0, 0, map.Size_X, map.Size_Y);
            if (expect_corner.Length >= expect_rect.Length)
            {
                pass = false;
                detail = detail + " ｜ 贴边负例不成立（图内命中未缩水）";
            }
            else if (Same_Points(_brush_overlay.Get_Samples(), expect_corner) == false)
            {
                pass = false;
                detail = detail + " ｜ 贴边预览集与采样集不符 ｜ 浮层 " + _brush_overlay.Get_Sample_Count() + " / 期望 " + expect_corner.Length;
            }
            else
            {
                preview_matches = preview_matches + 1;
            }

            // [段5] 切回单点 → 单格
            point_button.EmitSignal(BaseButton.SignalName.Pressed);
            brush.On_Mouse_Move(center_screen);
            int[] expect_point = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Point, center_x, center_y, map.Size_X, map.Size_Y);
            if (Same_Points(_brush_overlay.Get_Samples(), expect_point) == false)
            {
                pass = false;
                detail = detail + " ｜ 切回单点后预览未回单格";
            }
            else
            {
                preview_matches = preview_matches + 1;
            }

            // [段6] 通行层——hover 采样中心按子格，预览集 == 采样集（三层同形接入）
            prop.Set_Layer(ED_Map_Layer.Pass);
            prop.Set_Brush_Type(ED_Map_Brush_Type.Circle_2);
            brush.On_Mouse_Move(center_screen);
            int sub_sample_x = 0;
            int sub_sample_y = 0;
            if (_world.Pick_Sample_At(center_screen, ED_Map_Layer.Pass, out sub_sample_x, out sub_sample_y) == false)
            {
                pass = false;
                detail = detail + " ｜ 通行层 hover 拾取未命中";
            }
            else
            {
                int[] expect_pass = ED_Map_Brush.Get_Points(ED_Map_Layer.Pass, ED_Map_Brush_Type.Circle_2, sub_sample_x, sub_sample_y, map.Size_X, map.Size_Y);
                if (_brush_overlay.Get_Layer() != ED_Map_Layer.Pass || Same_Points(_brush_overlay.Get_Samples(), expect_pass) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 通行层预览集与采样集不符 ｜ 浮层 " + _brush_overlay.Get_Sample_Count() + " / 期望 " + expect_pass.Length;
                }
                else
                {
                    preview_matches = preview_matches + 1;
                }
            }

            // [段7] 高度层——hover 采样中心按最近顶点，预览集 == 采样集
            prop.Set_Layer(ED_Map_Layer.Height);
            prop.Set_Brush_Type(ED_Map_Brush_Type.Circle_1);
            brush.On_Mouse_Move(center_screen);
            int vertex_sample_x = 0;
            int vertex_sample_y = 0;
            if (_world.Pick_Sample_At(center_screen, ED_Map_Layer.Height, out vertex_sample_x, out vertex_sample_y) == false)
            {
                pass = false;
                detail = detail + " ｜ 高度层 hover 拾取未命中";
            }
            else
            {
                int[] expect_height = ED_Map_Brush.Get_Points(ED_Map_Layer.Height, ED_Map_Brush_Type.Circle_1, vertex_sample_x, vertex_sample_y, map.Size_X, map.Size_Y);
                if (_brush_overlay.Get_Layer() != ED_Map_Layer.Height || Same_Points(_brush_overlay.Get_Samples(), expect_height) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 高度层预览集与采样集不符 ｜ 浮层 " + _brush_overlay.Get_Sample_Count() + " / 期望 " + expect_height.Length;
                }
                else
                {
                    preview_matches = preview_matches + 1;
                }
            }
            prop.Set_Layer(ED_Map_Layer.Terrain);
            prop.Set_Brush_Type(ED_Map_Brush_Type.Point);
            brush.On_Mouse_Move(center_screen);

            On_Mode_Selected("entity_change");
            GD.Print("editor_smoke_brush_preview ｜ 钮 16 ｜ 预览集一致 " + preview_matches + "/6 ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 格索引序列逐位相等——冒烟做集合级比对用（两侧均为行主序数组）。
        /// </summary>
        /// <param name="left">数组一。</param>
        /// <param name="right">数组二。</param>
        /// <returns>长度与逐位均相等返回 true。</returns>
        private static bool Same_Points(int[] left, int[] right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }
            for (int i = 0; i < left.Length; i = i + 1)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }
            return true;
        }
        /// <summary>
        /// 冒烟·笔刷落盘段（K124 / K128）——一笔 → 三层写面 → 落盘 → 重装 → 视口重建；
        /// 编辑态关 · 图外两面拒绝且不落盘；N 笔 → 落盘 N 次；笔刷类型一击 → 采样集全写；三层（pass / terrain / height）各自写面 + 邻槽位不动 + 重装读回。
        /// 跑在临时副本上（仓库 Data/ 不写入）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Brush_Apply(ref string detail)
        {
            bool pass = true;
            ED_Workspace? live = Workspace;
            if (live == null)
            {
                detail = detail + " ｜ 工作区为空，笔刷落盘段无法断言";
                return false;
            }
            I_File_IO io = live.Runtime.File_IO;
            string copy_dir = System.IO.Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, "keel_editor", "smoke_brush");
            if (io.Directory_Exists(copy_dir) == true)
            {
                io.Delete_Directory(copy_dir);
            }
            io.Create_Directory(copy_dir);
            io.Write_Durable(copy_dir + "/" + ED_Data_Locator.Entity_File_Name, io.Read_Bytes(live.Data_Dir + "/" + ED_Data_Locator.Entity_File_Name));
            io.Write_Durable(copy_dir + "/" + ED_Data_Locator.Deco_File_Name, io.Read_Bytes(live.Data_Dir + "/" + ED_Data_Locator.Deco_File_Name));
            io.Write_Durable(copy_dir + "/" + ED_Data_Locator.Map_File_Name, io.Read_Bytes(live.Data_Dir + "/" + ED_Data_Locator.Map_File_Name));
            ED_Workspace copy_workspace = ED_Workspace.Load_From(copy_dir);
            if (copy_workspace.Loaded == false)
            {
                detail = detail + " ｜ 副本装载失败 ｜ " + copy_workspace.Last_Error;
                return false;
            }
            ED_Map_Edit_Model copy_model = ED_Map_Edit_Model.From(copy_workspace.Runtime.Map);
            ED_Map_Prop copy_prop = new ED_Map_Prop(copy_workspace.Runtime.Map.Terrain_Count);
            EDG_Map_Edit_Ctrl copy_edit = new EDG_Map_Edit_Ctrl();
            copy_edit.Configure(copy_model, copy_prop, _world, copy_workspace, _status);
            string copy_map_path = copy_dir + "/" + ED_Data_Locator.Map_File_Name;
            int center_x = copy_model.Size_X / 2;
            int center_y = copy_model.Size_Y / 2;
            int before = copy_model.Get_Terrain(center_x, center_y);
            int neighbor_before = copy_model.Get_Terrain(center_x + 1, center_y);
            long file_size_before = io.Read_Bytes(copy_map_path).LongLength;
            int rejected = 0;

            // [段1] 编辑态关 → 拒绝不落盘
            copy_edit.Set_Enabled(false);
            copy_edit.On_Stroke(center_x, center_y);
            if (copy_edit.Get_Save_Count() != 0 || copy_model.Get_Terrain(center_x, center_y) != before)
            {
                pass = false;
                detail = detail + " ｜ 编辑态关时笔刷仍写模型或落盘";
            }
            else
            {
                rejected = rejected + 1;
            }
            copy_edit.Set_Enabled(true);

            // [段2] 通行层一笔 → 子格写面 + 落盘 + 重装读回 + 邻子格不动（三层同形接入）
            copy_prop.Set_Layer(ED_Map_Layer.Pass);
            int sub_w = copy_model.Size_X * I_Map.Sub_Per_Cell;
            int sub_center_x = sub_w / 2;
            int sub_center_y = (copy_model.Size_Y * I_Map.Sub_Per_Cell) / 2;
            Pass_Level sub_before = copy_workspace.Runtime.Map.Get_Pass_Level(sub_center_x, sub_center_y);
            Pass_Level sub_neighbor_before = copy_workspace.Runtime.Map.Get_Pass_Level(sub_center_x + 1, sub_center_y);
            int sub_value = 2;
            if (sub_before == Pass_Level.Block_Fly)
            {
                sub_value = 3;
            }
            copy_prop.Set_Value(sub_value);
            copy_edit.On_Stroke(sub_center_x, sub_center_y);
            if (copy_edit.Get_Save_Count() != 1 || copy_model.Get_Pass_Level(sub_center_x, sub_center_y) != (Pass_Level)sub_value)
            {
                pass = false;
                detail = detail + " ｜ 通行层一笔未落盘或模型值不符 ｜ " + copy_edit.Get_Last_Message();
            }
            if (copy_model.Get_Pass_Level(sub_center_x + 1, sub_center_y) != sub_neighbor_before)
            {
                pass = false;
                detail = detail + " ｜ 邻子格通行被改";
            }
            if (io.Read_Bytes(copy_map_path).LongLength != file_size_before)
            {
                pass = false;
                detail = detail + " ｜ 通行层写盘后文件长度变化";
            }
            ED_Workspace pass_reloaded = ED_Workspace.Load_From(copy_dir);
            if (pass_reloaded.Loaded == false || pass_reloaded.Runtime.Map.Get_Pass_Level(sub_center_x, sub_center_y) != (Pass_Level)sub_value)
            {
                pass = false;
                detail = detail + " ｜ 通行层落盘后重装读回不符";
            }
            copy_prop.Set_Layer(ED_Map_Layer.Terrain);

            // [段3] 图外 → 写面拒绝不落盘
            copy_edit.On_Stroke(-1, 0);
            if (copy_edit.Get_Save_Count() != 1)
            {
                pass = false;
                detail = detail + " ｜ 图外笔刷仍落盘";
            }
            else
            {
                rejected = rejected + 1;
            }

            // [段4] 地形层一笔 → 写面 + 落盘 + 重装 + 视图重建
            int value = 2;
            if (before == 2)
            {
                value = 1;
            }
            copy_prop.Set_Value(value);
            copy_edit.On_Stroke(center_x, center_y);
            if (copy_edit.Get_Save_Count() != 2 || copy_model.Get_Terrain(center_x, center_y) != value)
            {
                pass = false;
                detail = detail + " ｜ 一笔未落盘或模型值不符 ｜ " + copy_edit.Get_Last_Message();
            }
            if (io.Read_Bytes(copy_map_path).LongLength != file_size_before)
            {
                pass = false;
                detail = detail + " ｜ 写盘后文件长度变化";
            }
            if (copy_model.Get_Terrain(center_x + 1, center_y) != neighbor_before)
            {
                pass = false;
                detail = detail + " ｜ 邻格地形被改";
            }
            I_Map? world_map = _world.Map;
            if (world_map == null || world_map.Get_Terrain(center_x, center_y) != value)
            {
                pass = false;
                detail = detail + " ｜ 视口地图面未重建";
            }
            ED_Workspace reloaded = ED_Workspace.Load_From(copy_dir);
            if (reloaded.Loaded == false)
            {
                pass = false;
                detail = detail + " ｜ 落盘后重装失败 ｜ " + reloaded.Last_Error;
            }
            else if (reloaded.Runtime.Map.Get_Terrain(center_x, center_y) != value)
            {
                pass = false;
                detail = detail + " ｜ 落盘后重装读回不符";
            }

            // [段5] 连续 N 笔 → 落盘 N 次（一次一笔）
            copy_edit.On_Stroke(center_x + 2, center_y);
            copy_edit.On_Stroke(center_x + 4, center_y);
            if (copy_edit.Get_Save_Count() != 4)
            {
                pass = false;
                detail = detail + " ｜ 落盘次数与笔数不符 ｜ " + copy_edit.Get_Save_Count();
            }

            // [段6] 笔刷类型一击（圆2）→ 采样集全写 + 一次落盘（K128）
            copy_prop.Set_Brush_Type(ED_Map_Brush_Type.Circle_2);
            int shape_value = 1;
            if (value == 1)
            {
                shape_value = 2;
            }
            copy_prop.Set_Value(shape_value);
            int shape_x = center_x + 2;
            int[] shape_points = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Circle_2, shape_x, center_y, copy_model.Size_X, copy_model.Size_Y);
            copy_edit.On_Stroke(shape_x, center_y);
            if (copy_edit.Get_Save_Count() != 5)
            {
                pass = false;
                detail = detail + " ｜ 笔刷形状一笔落盘次数不符 ｜ " + copy_edit.Get_Save_Count();
            }
            int shape_hit = 0;
            for (int i = 0; i < shape_points.Length; i = i + 1)
            {
                int cell_x = shape_points[i] % copy_model.Size_X;
                int cell_y = shape_points[i] / copy_model.Size_X;
                if (copy_model.Get_Terrain(cell_x, cell_y) == shape_value)
                {
                    shape_hit = shape_hit + 1;
                }
            }
            if (shape_points.Length != 13 || shape_hit != 13)
            {
                pass = false;
                detail = detail + " ｜ 笔刷类型采样集未全写 ｜ " + shape_hit + "/" + shape_points.Length + " ｜ " + copy_edit.Get_Last_Message();
            }
            if (io.Read_Bytes(copy_map_path).LongLength != file_size_before)
            {
                pass = false;
                detail = detail + " ｜ 形状笔后文件长度变化";
            }
            ED_Workspace shape_reloaded = ED_Workspace.Load_From(copy_dir);
            if (shape_reloaded.Loaded == false)
            {
                pass = false;
                detail = detail + " ｜ 形状笔后重装失败 ｜ " + shape_reloaded.Last_Error;
            }
            else
            {
                int shape_readback = 0;
                for (int i = 0; i < shape_points.Length; i = i + 1)
                {
                    int cell_x = shape_points[i] % copy_model.Size_X;
                    int cell_y = shape_points[i] / copy_model.Size_X;
                    if (shape_reloaded.Runtime.Map.Get_Terrain(cell_x, cell_y) == shape_value)
                    {
                        shape_readback = shape_readback + 1;
                    }
                }
                if (shape_readback != shape_points.Length)
                {
                    pass = false;
                    detail = detail + " ｜ 形状笔重装读回不符 ｜ " + shape_readback + "/" + shape_points.Length;
                }
            }
            copy_prop.Set_Brush_Type(ED_Map_Brush_Type.Point);

            // [段7] 高度层一笔 → 顶点写面 + 落盘 + 重装读回 + 邻顶点不动（三层同形接入）
            copy_prop.Set_Layer(ED_Map_Layer.Height);
            int vertex_w = copy_model.Size_X + 1;
            int vertex_center_x = vertex_w / 2;
            int vertex_center_y = copy_model.Size_Y / 2;
            int vertex_before = copy_model.Get_Vertex_Height(vertex_center_x, vertex_center_y);
            int vertex_neighbor_before = copy_model.Get_Vertex_Height(vertex_center_x + 1, vertex_center_y);
            int height_value = 500000;
            if (vertex_before == 500000)
            {
                height_value = 600000;
            }
            copy_prop.Set_Value(height_value);
            copy_edit.On_Stroke(vertex_center_x, vertex_center_y);
            if (copy_edit.Get_Save_Count() != 6 || copy_model.Get_Vertex_Height(vertex_center_x, vertex_center_y) != height_value)
            {
                pass = false;
                detail = detail + " ｜ 高度层一笔未落盘或模型值不符 ｜ " + copy_edit.Get_Last_Message();
            }
            if (copy_model.Get_Vertex_Height(vertex_center_x + 1, vertex_center_y) != vertex_neighbor_before)
            {
                pass = false;
                detail = detail + " ｜ 邻顶点高度被改";
            }
            Node3D height_surface = _world.GetNode<Node3D>("EDG_World_Terrain_Surface");
            float expected_top = (float)height_value / EDG_World.Fixed_Per_Unit * EDG_World.Height_Visual_Scale;
            float height_surface_top = float.MinValue;
            bool height_surface_any = false;
            for (int child = 0; child < height_surface.GetChildCount(); child = child + 1)
            {
                MeshInstance3D? chunk = height_surface.GetChild(child) as MeshInstance3D;
                if (chunk == null || chunk.Mesh == null)
                {
                    continue;
                }
                height_surface_any = true;
                float top = chunk.Mesh.GetAabb().End.Y;
                if (top > height_surface_top)
                {
                    height_surface_top = top;
                }
            }
            if (height_surface_any == false || height_surface_top + 0.001f < expected_top)
            {
                pass = false;
                detail = detail + " ｜ 高度层落盘后地形贴图面未跟随顶点高度";
            }
            ED_Workspace height_reloaded = ED_Workspace.Load_From(copy_dir);
            if (height_reloaded.Loaded == false || height_reloaded.Runtime.Map.Get_Vertex_Height(vertex_center_x, vertex_center_y) != height_value)
            {
                pass = false;
                detail = detail + " ｜ 高度层落盘后重装读回不符";
            }
            copy_prop.Set_Layer(ED_Map_Layer.Terrain);

            _world.Rebuild_Map(live.Runtime.Map, ED_Map_Layer.Pass);
            _world.Rebuild_Map(live.Runtime.Map, ED_Map_Layer.Height);
            _world.Rebuild_Map(live.Runtime.Map, ED_Map_Layer.Terrain);
            if (io.Directory_Exists(copy_dir) == true)
            {
                io.Delete_Directory(copy_dir);
            }
            GD.Print("editor_smoke_brush_apply ｜ 落盘 6 ｜ 拒绝 " + rejected + " ｜ 三层往返一致 ｜ 形状 13 ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·渲染分组段——切模式重置为该模式默认（实体编辑 / RTS 全不勾 · 地形刷＝地形网格 + 阻挡格）·
        /// 非地形总开关同开同关装饰物实例 + 半径 + 高度 + 点击盒（K137）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Render_Groups(ref string detail)
        {
            bool pass = true;
            On_Mode_Selected("entity_change");
            (bool et, bool eb, bool en) = _toggle_bar.Get_Layers();
            (bool eb1, bool er1, bool eh1, bool ep1, bool et1, bool ed1) = _world.Get_Debug_Visible();
            if (et == true || eb == true || en == true || eb1 == true || er1 == true || eh1 == true || ep1 == true || et1 == true || ed1 == true)
            {
                pass = false;
                detail = detail + " ｜ 实体编辑默认应为全不勾";
            }
            if (_world.GetNode<Node3D>("EDG_World_Decos").Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 装饰物实例默认应隐藏";
            }
            On_Mode_Selected("rts");
            (bool rt, bool rb, bool rn) = _toggle_bar.Get_Layers();
            if (rt == true || rb == true || rn == true)
            {
                pass = false;
                detail = detail + " ｜ RTS 默认应为全不勾";
            }
            On_Mode_Selected("brush");
            (bool bt, bool bb, bool bn) = _toggle_bar.Get_Layers();
            (bool gb, bool gr, bool gh, bool gp, bool gt, bool gd) = _world.Get_Debug_Visible();
            if (bt == false || bb == false || bn == true)
            {
                pass = false;
                detail = detail + " ｜ 地形刷默认非（地形网格 + 阻挡格）";
            }
            if (gt == false || gb == false || gr == true || gh == true || gp == true || gd == true)
            {
                pass = false;
                detail = detail + " ｜ 地形刷默认未落到视口";
            }
            _toggle_bar.Set_Layers(bt, bb, true);
            On_Debug_Layers_Changed();
            (bool nb, bool nr, bool nh, bool np, bool nt, bool nd) = _world.Get_Debug_Visible();
            if (nr == false || nh == false || np == false || nd == false)
            {
                pass = false;
                detail = detail + " ｜ 非地形总开关未同开四层";
            }
            if (_world.GetNode<Node3D>("EDG_World_Decos").Visible == false
                || _world.GetNode<Node3D>("EDG_World_Radii").Visible == false
                || _world.GetNode<Node3D>("EDG_World_Heights").Visible == false
                || _world.GetNode<Node3D>("EDG_World_Picks_Box").Visible == false
                || _world.GetNode<Node3D>("EDG_World_Picks_Cylinder").Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 非地形四层节点未随总开关显";
            }
            _toggle_bar.Set_Layers(bt, bb, false);
            On_Debug_Layers_Changed();
            (bool fb, bool fr, bool fh, bool fp, bool ft, bool fd) = _world.Get_Debug_Visible();
            if (fr == true || fh == true || fp == true || fd == true)
            {
                pass = false;
                detail = detail + " ｜ 非地形总开关未同关四层";
            }
            if (_world.GetNode<Node3D>("EDG_World_Decos").Visible == true
                || _world.GetNode<Node3D>("EDG_World_Radii").Visible == true
                || _world.GetNode<Node3D>("EDG_World_Heights").Visible == true
                || _world.GetNode<Node3D>("EDG_World_Picks_Box").Visible == true
                || _world.GetNode<Node3D>("EDG_World_Picks_Cylinder").Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 非地形四层节点未随总开关隐";
            }
            _toggle_bar.Set_Layers(false, false, true);
            On_Debug_Layers_Changed();
            On_Mode_Selected("brush");
            (bool mt, bool mb, bool mn) = _toggle_bar.Get_Layers();
            if (mt == false || mb == false || mn == true)
            {
                pass = false;
                detail = detail + " ｜ 切模式未重置为该模式默认";
            }
            On_Mode_Selected("entity_change");
            (bool zt, bool zb, bool zn) = _toggle_bar.Get_Layers();
            if (zt == true || zb == true || zn == true)
            {
                pass = false;
                detail = detail + " ｜ 回实体编辑未重置全不勾";
            }
            GD.Print("editor_smoke_render_groups ｜ 实体编辑 0 ｜ RTS 0 ｜ 地形刷 2 ｜ 非地形四层同开同关 ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·地形贴图段——角形图集贴图面：面片数与地图地形层的独立期望一致 · 曲面数 = 底层 + 叠层各自期望 · 缺贴图 0 ·
        /// 节点可见且网格包围盒与地图世界同宽（逻辑格 1:1）（K106）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Terrain_Surface(ref string detail)
        {
            bool pass = true;
            I_Map? map = _world.Map;
            if (map == null)
            {
                detail = detail + " ｜ 地图为空";
                return false;
            }
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int corner_w = size_x + 1;
            int corner_h = size_y + 1;
            int[] corner = new int[corner_w * corner_h];
            for (int vy = 0; vy < corner_h; vy = vy + 1)
            {
                for (int vx = 0; vx < corner_w; vx = vx + 1)
                {
                    int best = -1;
                    for (int dy = -1; dy <= 0; dy = dy + 1)
                    {
                        for (int dx = -1; dx <= 0; dx = dx + 1)
                        {
                            int cx = vx + dx;
                            int cy = vy + dy;
                            if (cx < 0 || cx >= size_x || cy < 0 || cy >= size_y)
                            {
                                continue;
                            }
                            int terrain_id = map.Get_Terrain(cx, cy);
                            if (terrain_id <= 0)
                            {
                                continue;
                            }
                            int atlas = map.Get_Terrain_Atlas(terrain_id);
                            if (atlas > best)
                            {
                                best = atlas;
                            }
                        }
                    }
                    corner[vy * corner_w + vx] = best;
                }
            }
            int expected_quads = 0;
            bool[] base_seen = new bool[16];
            bool[] overlay_seen = new bool[16];
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int c0 = corner[gy * corner_w + gx];
                    int c1 = corner[gy * corner_w + gx + 1];
                    int c2 = corner[(gy + 1) * corner_w + gx];
                    int c3 = corner[(gy + 1) * corner_w + gx + 1];
                    int lowest = int.MaxValue;
                    if (c0 >= 0 && c0 < lowest)
                    {
                        lowest = c0;
                    }
                    if (c1 >= 0 && c1 < lowest)
                    {
                        lowest = c1;
                    }
                    if (c2 >= 0 && c2 < lowest)
                    {
                        lowest = c2;
                    }
                    if (c3 >= 0 && c3 < lowest)
                    {
                        lowest = c3;
                    }
                    if (lowest == int.MaxValue)
                    {
                        continue;
                    }
                    expected_quads = expected_quads + 1;
                    base_seen[lowest] = true;
                    for (int corner_index = 0; corner_index < 4; corner_index = corner_index + 1)
                    {
                        int layer = c0;
                        if (corner_index == 1)
                        {
                            layer = c1;
                        }
                        else if (corner_index == 2)
                        {
                            layer = c2;
                        }
                        else if (corner_index == 3)
                        {
                            layer = c3;
                        }
                        if (layer <= lowest)
                        {
                            continue;
                        }
                        bool seen = false;
                        for (int earlier = 0; earlier < corner_index; earlier = earlier + 1)
                        {
                            int other = c0;
                            if (earlier == 1)
                            {
                                other = c1;
                            }
                            else if (earlier == 2)
                            {
                                other = c2;
                            }
                            else if (earlier == 3)
                            {
                                other = c3;
                            }
                            if (other == layer)
                            {
                                seen = true;
                                break;
                            }
                        }
                        if (seen == true)
                        {
                            continue;
                        }
                        int mask = 0;
                        if (c0 >= layer)
                        {
                            mask = mask + 1;
                        }
                        if (c1 >= layer)
                        {
                            mask = mask + 2;
                        }
                        if (c2 >= layer)
                        {
                            mask = mask + 4;
                        }
                        if (c3 >= layer)
                        {
                            mask = mask + 8;
                        }
                        if (mask != 0)
                        {
                            expected_quads = expected_quads + 1;
                            overlay_seen[layer] = true;
                        }
                    }
                }
            }
            if (_world.Get_Terrain_Quad_Count() != expected_quads)
            {
                pass = false;
                detail = detail + " ｜ 面片数不符 期望 " + expected_quads + " 实得 " + _world.Get_Terrain_Quad_Count();
            }
            int expected_surfaces = 0;
            for (int seen_layer = 0; seen_layer < 16; seen_layer = seen_layer + 1)
            {
                if (base_seen[seen_layer] == true)
                {
                    expected_surfaces = expected_surfaces + 1;
                }
                if (overlay_seen[seen_layer] == true)
                {
                    expected_surfaces = expected_surfaces + 1;
                }
            }
            if (_world.Get_Terrain_Surface_Count() != expected_surfaces)
            {
                pass = false;
                detail = detail + " ｜ 曲面数不符 期望 " + expected_surfaces + " 实得 " + _world.Get_Terrain_Surface_Count();
            }
            if (_world.Get_Terrain_Texture_Absent_Count() != 0)
            {
                pass = false;
                detail = detail + " ｜ 缺贴图 " + _world.Get_Terrain_Texture_Absent_Count();
            }
            Node3D surface = _world.GetNode<Node3D>("EDG_World_Terrain_Surface");
            if (surface.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 贴图面节点不可见";
            }
            int surface_chunk_count = 0;
            bool has_surface_box = false;
            Aabb box = new Aabb();
            for (int child = 0; child < surface.GetChildCount(); child = child + 1)
            {
                MeshInstance3D? chunk = surface.GetChild(child) as MeshInstance3D;
                if (chunk == null || chunk.Mesh == null)
                {
                    continue;
                }
                surface_chunk_count = surface_chunk_count + 1;
                if (has_surface_box == false)
                {
                    box = chunk.Mesh.GetAabb();
                    has_surface_box = true;
                }
                else
                {
                    box = box.Merge(chunk.Mesh.GetAabb());
                }
            }
            if (surface_chunk_count == 0)
            {
                pass = false;
                detail = detail + " ｜ 贴图面网格为空";
            }
            else
            {
                float world_x = (float)map.Size_X * (float)map.Cell_Size / EDG_World.Fixed_Per_Unit;
                float world_y = (float)map.Size_Y * (float)map.Cell_Size / EDG_World.Fixed_Per_Unit;
                if (Mathf.IsEqualApprox(box.Size.X, world_x) == false || Mathf.IsEqualApprox(box.Size.Z, world_y) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 贴图面包围盒与地图不同宽 ｜ " + box.Size.X.ToString("0.###") + "×" + box.Size.Z.ToString("0.###")
                        + " vs " + world_x.ToString("0.###") + "×" + world_y.ToString("0.###");
                }
            }
            GD.Print("editor_smoke_terrain_surface ｜ 面片 " + _world.Get_Terrain_Quad_Count() + " ｜ 层 " + _world.Get_Terrain_Surface_Count()
                + " ｜ 缺贴图 " + _world.Get_Terrain_Texture_Absent_Count() + " ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·地形受光段——全局光照节点与配置齐备（主光开阴影 + 环境资源非空）· 地形贴图面材质为受光（逐像素）·
        /// 每个 surface 带法线数组 · 法线为单位向量且朝上 · 抽样核对法线 == 格点坡度公式 ·
        /// 九个对照层节点 CastShadow 为 Off（debug 与光照无交互）（K162）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Terrain_Lighting(ref string detail)
        {
            bool pass = true;
            I_Map? map = _world.Map;
            if (map == null)
            {
                detail = detail + " ｜ 地图为空";
                return false;
            }
            DirectionalLight3D? light = _world.GetNodeOrNull<DirectionalLight3D>("EDG_World_Light");
            if (light == null)
            {
                pass = false;
                detail = detail + " ｜ 缺主光节点";
            }
            else if (light.ShadowEnabled == false)
            {
                pass = false;
                detail = detail + " ｜ 主光未开阴影";
            }
            WorldEnvironment? environment = _world.GetNodeOrNull<WorldEnvironment>("EDG_World_Environment");
            if (environment == null || environment.Environment == null)
            {
                pass = false;
                detail = detail + " ｜ 缺环境节点或环境资源";
            }
            string[] no_shadow_names = new string[] { "EDG_World_Terrain_Grid", "EDG_World_Blocks", "EDG_World_Radii", "EDG_World_Heights", "EDG_World_Picks_Box", "EDG_World_Picks_Cylinder", "EDG_World_Pick_Hover_Box", "EDG_World_Pick_Hover_Cylinder", "EDG_World_Brush_Overlay" };
            int shadow_off_count = 0;
            for (int i = 0; i < no_shadow_names.Length; i = i + 1)
            {
                GeometryInstance3D? no_shadow_node = _world.GetNodeOrNull<GeometryInstance3D>(no_shadow_names[i]);
                if (no_shadow_node == null || no_shadow_node.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off)
                {
                    pass = false;
                    detail = detail + " ｜ 对照层仍投影 " + no_shadow_names[i];
                    continue;
                }
                shadow_off_count = shadow_off_count + 1;
            }
            Node3D surface = _world.GetNode<Node3D>("EDG_World_Terrain_Surface");
            List<Mesh> chunk_meshes = new List<Mesh>();
            for (int child = 0; child < surface.GetChildCount(); child = child + 1)
            {
                MeshInstance3D? chunk = surface.GetChild(child) as MeshInstance3D;
                if (chunk != null && chunk.Mesh != null)
                {
                    chunk_meshes.Add(chunk.Mesh);
                }
            }
            if (chunk_meshes.Count == 0)
            {
                detail = detail + " ｜ 贴图面网格为空";
                return false;
            }
            int lit_surfaces = 0;
            int slope_samples = 0;
            float cell = (float)map.Cell_Size / EDG_World.Fixed_Per_Unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            for (int c = 0; c < chunk_meshes.Count; c = c + 1)
            {
                Mesh mesh = chunk_meshes[c];
                for (int s = 0; s < mesh.GetSurfaceCount(); s = s + 1)
                {
                    Material? material = mesh.SurfaceGetMaterial(s);
                    StandardMaterial3D? standard = material as StandardMaterial3D;
                    if (standard == null || standard.ShadingMode == BaseMaterial3D.ShadingModeEnum.Unshaded)
                    {
                        pass = false;
                        detail = detail + " ｜ 地形材质未受光 surface " + s;
                    }
                    else
                    {
                        lit_surfaces = lit_surfaces + 1;
                    }
                    Godot.Collections.Array arrays = mesh.SurfaceGetArrays(s);
                    Variant normal_variant = arrays[(int)Mesh.ArrayType.Normal];
                    if (normal_variant.VariantType == Variant.Type.Nil)
                    {
                        pass = false;
                        detail = detail + " ｜ 缺法线数组 surface " + s;
                        continue;
                    }
                    Vector3[] normals = normal_variant.AsVector3Array();
                    Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    if (normals.Length != vertices.Length || normals.Length == 0)
                    {
                        pass = false;
                        detail = detail + " ｜ 法线数与顶点数不符 surface " + s;
                        continue;
                    }
                    for (int k = 0; k < normals.Length; k = k + 1)
                    {
                        Vector3 n = normals[k];
                        if (Mathf.Abs(n.Length() - 1.0f) > 0.001f || n.Y <= 0.0f)
                        {
                            pass = false;
                            detail = detail + " ｜ 法线非单位或非朝上 surface " + s + " k " + k;
                            break;
                        }
                        if (k % 97 != 0)
                        {
                            continue;
                        }
                        Vector3 p = vertices[k];
                        int vx = (int)Mathf.Round((p.X + half_x) / cell);
                        int vy = (int)Mathf.Round((p.Z + half_y) / cell);
                        long slope_x = 0;
                        long slope_y = 0;
                        map.Get_Vertex_Slope(vx, vy, out slope_x, out slope_y);
                        Vector3 expected = new Vector3(
                            -(float)slope_x * EDG_World.Height_Visual_Scale / 1000.0f,
                            1.0f,
                            -(float)slope_y * EDG_World.Height_Visual_Scale / 1000.0f);
                        expected = expected.Normalized();
                        if (n.DistanceTo(expected) > 0.001f)
                        {
                            pass = false;
                            detail = detail + " ｜ 法线与格点坡度公式不符 surface " + s + " k " + k
                                + " 法线 " + n + " 期望 " + expected;
                            break;
                        }
                        slope_samples = slope_samples + 1;
                    }
                }
            }
            GD.Print("editor_smoke_terrain_lighting ｜ 受光面 " + lit_surfaces
                + " ｜ 坡度抽样 " + slope_samples + " ｜ 对照层无影 " + shadow_off_count + " ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·块裁切段——32 米分块与镜头距离裁切（K150）：块数 == 块网格口径 · 四个块层都挂出块节点 ·
        /// 每块节点 VisibilityRangeEnd == 当前块可见距离 · 可见距离 == 镜头裁剪距离（View_Distance · 绝对距离）·
        /// 改镜头裁剪距离后再跑一帧见距离跟着变 · 逐块包围盒拼起来与地图同宽。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Chunk_Cull(ref string detail)
        {
            bool pass = true;
            I_Map? map = _world.Map;
            if (map == null)
            {
                detail = detail + " ｜ 地图为空";
                return false;
            }
            int count_x = EDG_Chunk_Grid.Get_Count_X(map.Size_X);
            int count_y = EDG_Chunk_Grid.Get_Count_Y(map.Size_Y);
            int expected_chunks = count_x * count_y;
            if (_world.Get_Chunk_Count() != expected_chunks)
            {
                pass = false;
                detail = detail + " ｜ 块数不符 期望 " + expected_chunks + " 实得 " + _world.Get_Chunk_Count();
            }
            string[] layer_names = new string[] { "EDG_World_Terrain_Surface", "EDG_World_Terrain_Grid", "EDG_World_Blocks", "EDG_World_Decos" };
            int chunk_nodes = 0;
            for (int l = 0; l < layer_names.Length; l = l + 1)
            {
                Node layer = _world.GetNode(layer_names[l]);
                if (layer.GetChildCount() == 0)
                {
                    pass = false;
                    detail = detail + " ｜ 块层无子节点 " + layer_names[l];
                }
                chunk_nodes = chunk_nodes + layer.GetChildCount();
            }
            EDG_Camera_Orbit? orbit = _world.GetNodeOrNull<EDG_Camera_Orbit>("EDG_World_Camera");
            if (orbit == null)
            {
                detail = detail + " ｜ 缺相机节点";
                return false;
            }
            KGV_Camera_State state = orbit.Get_State();
            _world._Process(0.0);
            float expected_range = (float)state.View_Distance / 1000.0f;
            if (Mathf.IsEqualApprox(_world.Get_Chunk_Visible_Range(), expected_range) == false)
            {
                pass = false;
                detail = detail + " ｜ 块可见距离与镜头裁剪距离不符 期望 " + expected_range.ToString("0.###")
                    + " 实得 " + _world.Get_Chunk_Visible_Range().ToString("0.###");
            }
            int range_bad = 0;
            for (int l = 0; l < layer_names.Length; l = l + 1)
            {
                Node layer = _world.GetNode(layer_names[l]);
                for (int c = 0; c < layer.GetChildCount(); c = c + 1)
                {
                    GeometryInstance3D? node = layer.GetChild(c) as GeometryInstance3D;
                    if (node == null || Mathf.IsEqualApprox(node.VisibilityRangeEnd, _world.Get_Chunk_Visible_Range()) == false)
                    {
                        range_bad = range_bad + 1;
                    }
                }
            }
            if (range_bad != 0)
            {
                pass = false;
                detail = detail + " ｜ 块节点可见距离未施加 " + range_bad;
            }
            KGV_Camera_State moved = state;
            moved.View_Distance = 1000000;
            orbit.Set_State(moved);
            _world._Process(0.0);
            float moved_range = _world.Get_Chunk_Visible_Range();
            float expected_moved = 1000.0f;
            if (Mathf.IsEqualApprox(moved_range, expected_moved) == false)
            {
                pass = false;
                detail = detail + " ｜ 镜头裁剪距离变更后块可见距离未跟随 期望 " + expected_moved.ToString("0.###")
                    + " 实得 " + moved_range.ToString("0.###");
            }
            orbit.Set_State(state);
            _world._Process(0.0);
            float world_x = (float)map.Size_X * (float)map.Cell_Size / EDG_World.Fixed_Per_Unit;
            float world_y = (float)map.Size_Y * (float)map.Cell_Size / EDG_World.Fixed_Per_Unit;
            float box_sum = 0.0f;
            bool box_bad = false;
            for (int chunk_index = 0; chunk_index < expected_chunks; chunk_index = chunk_index + 1)
            {
                Aabb chunk_box = _world.Get_Chunk_Box(chunk_index);
                if (chunk_box.Size.X <= 0.0f || chunk_box.Size.Z <= 0.0f)
                {
                    box_bad = true;
                    break;
                }
                box_sum = box_sum + chunk_box.Size.X * chunk_box.Size.Z;
            }
            if (box_bad == true || Mathf.IsEqualApprox(box_sum, world_x * world_y) == false)
            {
                pass = false;
                detail = detail + " ｜ 块包围盒未覆盖全图 ｜ 面积 " + box_sum.ToString("0.###") + " vs " + (world_x * world_y).ToString("0.###");
            }
            GD.Print("editor_smoke_chunk_cull ｜ 块 " + expected_chunks + " ｜ 块节点 " + chunk_nodes
                + " ｜ 可见距离 " + _world.Get_Chunk_Visible_Range().ToString("0.###") + " ｜ "
                + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·色号表段——载入 res://Assets/palette.txt：色号 16 条可读（1001–1012 默认 · 2001–2004 占位资产 · 含两条定点取值核对）· 10 槽名逐个命中且色号升序 ·
        /// 未登记槽名回中性灰（K153）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Palette(ref string detail)
        {
            bool pass = true;
            string error = string.Empty;
            KGV_Palette? palette = KGV_Palette.Load(EDG_World.Palette_Path, out error);
            if (palette == null)
            {
                detail = detail + " ｜ 载入失败 ｜ " + error;
                GD.Print("editor_smoke_palette ｜ 色号 0 ｜ 槽名 0 ｜ 未登记灰 0 ｜ FAIL" + detail);
                return false;
            }
            int color_count = palette.Color_Count;
            if (color_count != 16)
            {
                pass = false;
                detail = detail + " ｜ 色号数不符 期望 16 实得 " + color_count;
            }
            int readable = 0;
            for (int palette_id = 1001; palette_id <= 1012; palette_id = palette_id + 1)
            {
                Color color;
                if (palette.Try_Get_Color(palette_id, out color) == true)
                {
                    readable = readable + 1;
                    continue;
                }
                pass = false;
                detail = detail + " ｜ 色号不可读 " + palette_id;
            }
            for (int palette_id = 2001; palette_id <= 2004; palette_id = palette_id + 1)
            {
                Color color;
                if (palette.Try_Get_Color(palette_id, out color) == true)
                {
                    readable = readable + 1;
                    continue;
                }
                pass = false;
                detail = detail + " ｜ 色号不可读 " + palette_id;
            }
            Color first;
            if (palette.Try_Get_Color(1001, out first) == true)
            {
                if (first.IsEqualApprox(new Color(245.0f / 255.0f, 208.0f / 255.0f, 180.0f / 255.0f)) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 1001 色值不符";
                }
            }
            Color last;
            if (palette.Try_Get_Color(1010, out last) == true)
            {
                if (last.IsEqualApprox(new Color(255.0f / 255.0f, 196.0f / 255.0f, 92.0f / 255.0f)) == false)
                {
                    pass = false;
                    detail = detail + " ｜ 1010 色值不符";
                }
            }
            string[] slots = new string[] { "flesh", "hair", "cloth", "leather", "metal", "wood", "foliage", "stone", "glass", "emissive" };
            int slot_hit = 0;
            for (int i = 0; i < slots.Length; i = i + 1)
            {
                int palette_id = 0;
                if (palette.Try_Get_Slot_Id(slots[i], out palette_id) == true && palette_id == 1001 + i)
                {
                    slot_hit = slot_hit + 1;
                    continue;
                }
                pass = false;
                detail = detail + " ｜ 槽名未命中 " + slots[i];
            }
            int neutral = 0;
            Color unknown = palette.Get_Slot_Color("__unregistered__");
            if (unknown.IsEqualApprox(KGV_Palette.Neutral_Color) == true)
            {
                neutral = 1;
            }
            else
            {
                pass = false;
                detail = detail + " ｜ 未登记槽名未回中性灰";
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke_palette ｜ 色号 " + readable + " ｜ 槽名 " + slot_hit + " ｜ 未登记灰 " + neutral + " ｜ " + verdict + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·装饰物上色段——按 (资产, 槽) 拆 MultiMesh（K154 · A 方案）：每槽组单 surface 网格 · 逐实例色 == 色号表槽默认色 ·
        /// 组内实例数 == MultiMesh 实例数 · 类型高亮后每组高亮实例数 ∈ {0, N}（N = 命中实例数）且其余实例仍 == 槽基色 · 取消后全回槽基色。
        /// headless 下 RenderingServer 为 dummy——实例色回读恒黑：色读三检跳过并在摘要行标「色读 跳(headless)」，
        /// 色读由真机探针窗口跑同一段覆盖（不静默）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Deco_Color(ref string detail)
        {
            bool pass = true;
            string error = string.Empty;
            KGV_Palette? palette = KGV_Palette.Load(EDG_World.Palette_Path, out error);
            if (palette == null)
            {
                detail = detail + " ｜ 色号表载入失败 ｜ " + error;
                GD.Print("editor_smoke_deco_color ｜ 组 0 ｜ 槽 0 ｜ 实例 0 ｜ 高亮 0 ｜ 色读 — ｜ FAIL" + detail);
                return false;
            }
            bool color_read = string.Equals(DisplayServer.GetName(), "headless", System.StringComparison.Ordinal) == false;
            Node decos = _world.GetNode<Node3D>("EDG_World_Decos");
            List<MultiMesh> meshes = new List<MultiMesh>();
            List<string> slots = new List<string>();
            List<Color> expected_colors = new List<Color>();
            int surface_bad = 0;
            int count_bad = 0;
            int base_bad = 0;
            for (int child_index = 0; child_index < decos.GetChildCount(); child_index = child_index + 1)
            {
                MultiMeshInstance3D? group_node = decos.GetChild(child_index) as MultiMeshInstance3D;
                if (group_node == null || group_node.Multimesh == null)
                {
                    continue;
                }
                MultiMesh mesh = group_node.Multimesh;
                Mesh? group_mesh = mesh.Mesh;
                string slot = string.Empty;
                if (group_mesh != null && group_mesh.GetSurfaceCount() == 1)
                {
                    Material? material = group_mesh.SurfaceGetMaterial(0);
                    if (material != null)
                    {
                        slot = material.ResourceName;
                    }
                }
                else
                {
                    surface_bad = surface_bad + 1;
                }
                if (mesh.VisibleInstanceCount != mesh.InstanceCount || mesh.VisibleInstanceCount <= 0)
                {
                    count_bad = count_bad + 1;
                }
                Color expected = palette.Get_Slot_Color(slot);
                if (color_read == true)
                {
                    for (int i = 0; i < mesh.VisibleInstanceCount; i = i + 1)
                    {
                        Color actual = mesh.GetInstanceColor(i);
                        if (actual.IsEqualApprox(expected) == false)
                        {
                            base_bad = base_bad + 1;
                            if (base_bad == 1)
                            {
                                detail = detail + " ｜ 首差 槽=" + slot + " 期望=" + expected + " 实得=" + actual;
                            }
                        }
                    }
                }
                meshes.Add(mesh);
                slots.Add(slot);
                expected_colors.Add(expected);
            }
            int group_count = meshes.Count;
            List<string> slot_kinds = new List<string>();
            for (int g = 0; g < group_count; g = g + 1)
            {
                if (slot_kinds.Contains(slots[g]) == false)
                {
                    slot_kinds.Add(slots[g]);
                }
            }
            if (group_count == 0)
            {
                pass = false;
                detail = detail + " ｜ 无槽组节点";
            }
            if (surface_bad != 0)
            {
                pass = false;
                detail = detail + " ｜ 非单 surface 槽组 " + surface_bad;
            }
            if (count_bad != 0)
            {
                pass = false;
                detail = detail + " ｜ 槽组实例数不符 " + count_bad;
            }
            if (base_bad != 0)
            {
                pass = false;
                detail = detail + " ｜ 槽基色不符 " + base_bad;
            }
            if (slot_kinds.Count != 3)
            {
                pass = false;
                detail = detail + " ｜ 槽种数不符 期望 3 实得 " + slot_kinds.Count;
            }
            int rendered = _world.Get_Instance_Count();
            if (rendered != _model.Instance_Count)
            {
                pass = false;
                detail = detail + " ｜ 渲染数不符 " + rendered + "/" + _model.Instance_Count;
            }
            int highlight_type = 0;
            for (int i = 0; i < _model.Instance_Count; i = i + 1)
            {
                Instance_Row? probe = _model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                if (Count_Instances(probe.Type_Id) > 0)
                {
                    highlight_type = probe.Type_Id;
                    break;
                }
            }
            int highlight_total = 0;
            if (highlight_type == 0)
            {
                pass = false;
                detail = detail + " ｜ 无可用高亮类型";
            }
            else
            {
                highlight_total = _world.Set_Highlight_Type(highlight_type);
                if (highlight_total <= 0)
                {
                    pass = false;
                    detail = detail + " ｜ 高亮实例数为 0";
                }
                if (color_read == true)
                {
                    int highlight_seen = 0;
                    int rest_bad = 0;
                    for (int g = 0; g < group_count; g = g + 1)
                    {
                        MultiMesh mesh = meshes[g];
                        for (int i = 0; i < mesh.VisibleInstanceCount; i = i + 1)
                        {
                            Color color = mesh.GetInstanceColor(i);
                            if (color.IsEqualApprox(EDG_Colors.Highlight) == true)
                            {
                                highlight_seen = highlight_seen + 1;
                                continue;
                            }
                            if (color.IsEqualApprox(expected_colors[g]) == false)
                            {
                                rest_bad = rest_bad + 1;
                            }
                        }
                    }
                    if (highlight_seen != highlight_total)
                    {
                        pass = false;
                        detail = detail + " ｜ 高亮数不等于命中数 ｜ 期望 " + highlight_total + " 实得 " + highlight_seen;
                    }
                    if (rest_bad != 0)
                    {
                        pass = false;
                        detail = detail + " ｜ 高亮外实例色被改 " + rest_bad;
                    }
                }
                _world.Set_Highlight_Type(0);
                if (color_read == true)
                {
                    int restore_bad = 0;
                    for (int g = 0; g < group_count; g = g + 1)
                    {
                        MultiMesh mesh = meshes[g];
                        for (int i = 0; i < mesh.VisibleInstanceCount; i = i + 1)
                        {
                            if (mesh.GetInstanceColor(i).IsEqualApprox(expected_colors[g]) == false)
                            {
                                restore_bad = restore_bad + 1;
                            }
                        }
                    }
                    if (restore_bad != 0)
                    {
                        pass = false;
                        detail = detail + " ｜ 取消高亮未复原 " + restore_bad;
                    }
                }
            }
            string color_text = "色读 跳(headless)";
            if (color_read == true)
            {
                color_text = "色读 实";
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke_deco_color ｜ 组 " + group_count + " ｜ 槽 " + slot_kinds.Count + " ｜ 实例 " + rendered
                + " ｜ 高亮 " + highlight_total + " ｜ " + color_text + " ｜ " + verdict + detail);
            return pass;
        }
        /// <summary>
        /// 实例序号数组是否含指定实例——冒烟断言小工具。
        /// </summary>
        /// <param name="list">实例序号数组。</param>
        /// <param name="target">目标实例序号。</param>
        /// <returns>含则 true。</returns>
        private static bool Contains_Selected_Instance(int[] list, int target)
        {
            for (int i = 0; i < list.Length; i = i + 1)
            {
                if (list[i] == target)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 顶部按钮栏——编辑态与保存两钮的唯一界面入口（K80；区域显隐已随五区常驻退役，K98）。
        /// </summary>
        private EDG_Top_Bar _top_bar = null!;
        /// <summary>
        /// 拾取读数区——视口拾取读数的界面面（冒烟与视口绑定都要拿到它）。
        /// </summary>
        private EDG_Region_Pick _pick = null!;
        /// <summary>
        /// 页签被选中——转给页签容器切页（显隐与按下态的唯一出口）。
        /// </summary>
        /// <param name="key">页键（`log` / `mode`）。</param>
        private void On_Page_Selected(string key)
        {
            _right_tabs.Set_Active(key);
            GD.Print("页签切换 ｜ " + key);
        }
        /// <summary>
        /// 保存钮——动作面归控制器（编辑态关闭时控制器自身拒绝并出声，不写盘）。
        /// </summary>
        private void On_Save_Pressed()
        {
            _edit.Save_Model();
        }
        /// <summary>
        /// 编辑态开关——启动参数与按钮走同一出口，界面文字同步。
        /// </summary>
        /// <param name="enabled">目标编辑态。</param>
        private void On_Edit_Toggled(bool enabled)
        {
            _edit.Set_Enabled(enabled);
            _map_edit.Set_Enabled(enabled);
            _top_bar.Set_Edit_Enabled(enabled);
        }
        /// <summary>
        /// 冒烟·按钮栏段——接线齐备、编辑态开关联动、只读态保存被拒（不写盘）。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Bar(ref string detail)
        {
            bool pass = true;
            if (_top_bar.Is_Wired() == false)
            {
                pass = false;
                detail = detail + " ｜ 按钮栏未接线";
            }
            Button edit_button = _top_bar.GetNode<Button>("Top_Bar_Box/EDG_Top_Edit");
            edit_button.EmitSignal(BaseButton.SignalName.Toggled, true);
            if (_edit.Get_Enabled() == false)
            {
                pass = false;
                detail = detail + " ｜ 编辑钮未开启编辑态";
            }
            edit_button.EmitSignal(BaseButton.SignalName.Toggled, false);
            if (_edit.Get_Enabled() == true)
            {
                pass = false;
                detail = detail + " ｜ 编辑钮未关闭编辑态";
            }
            Button save_button = _top_bar.GetNode<Button>("Top_Bar_Box/EDG_Top_Save");
            save_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (_edit.Get_Last_Message().Contains("编辑态未开启") == false)
            {
                pass = false;
                detail = detail + " ｜ 只读态保存未被拒 ｜ " + _edit.Get_Last_Message();
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke_bar ｜ 接线 / 编辑态开关 / 只读保存拒绝 " + verdict + detail);
            return pass;
        }
        /// <summary>冒烟·页签段——默认激活模式页、切页换显隐、角标计数 == WARN 条数（K97）。</summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Tabs(ref string detail)
        {
            bool pass = true;
            if (_right_tabs.Is_Wired() == false)
            {
                pass = false;
                detail = detail + " ｜ 页签未接线";
            }
            if (string.Equals(_right_tabs.Get_Active(), "mode", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 默认页应为 mode 得 " + _right_tabs.Get_Active();
            }
            if (_page_mode.Visible == false || _log.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 默认页显隐不符";
            }
            _right_tabs.Set_Active("log");
            if (_log.Visible == false || _page_mode.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 切到 Log 页未换显隐";
            }
            if (EDG_Log.Get_Text().Contains("装载", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 日志页缺装载条目";
            }
            _right_tabs.Set_Active("mode");
            if (_log.Visible == true || _page_mode.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 切回模式页未换显隐";
            }
            EDG_Log.Add(EDG_Log.Level_Warn, "冒烟角标样本");
            int warn_count = EDG_Log.Get_Warn_Count();
            _right_tabs.Set_Log_Badge(warn_count);
            Button tab_log = GetNode<Button>("EDG_Frame/EDG_Frame_Right/EDG_Right_Tabs/EDG_Right_Tab_Log");
            string expect_badge = "Log · " + warn_count;
            if (string.Equals(tab_log.Text, expect_badge, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 角标文本不符 得「" + tab_log.Text + "」期望「" + expect_badge + "」";
            }
            _right_tabs.Set_Active("log");
            if (string.Equals(tab_log.Text, expect_badge, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 切页后角标丢失";
            }
            _right_tabs.Set_Active("mode");
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke_tabs ｜ 默认 模式 ｜ 切页往返 ｜ 角标 " + expect_badge + " ｜ " + verdict + detail);
            return pass;
        }
        /// <summary>
        /// 冒烟·重载段（K100）——顶栏重载钮：内存脏改丢弃 · 工作区换新 · 三包不写盘 · 窗口面清空 ·
        /// debug 勾选与视口一致 · Log 留痕「重载就绪」。
        /// </summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Reload(ref string detail)
        {
            ED_Workspace? before_workspace = Workspace;
            if (before_workspace == null)
            {
                detail = detail + " ｜ 重载段工作区缺失";
                return false;
            }
            bool pass = true;
            int before_count = _model.Instance_Count;
            int deco_type = 0;
            for (int index = 0; index < _model.Type_Count; index = index + 1)
            {
                Type_Row? probe = _model.Get_Type_At(index);
                if (probe == null)
                {
                    continue;
                }
                if (probe.Category == Entity_Category.Deco)
                {
                    deco_type = probe.Type_Id;
                    break;
                }
            }
            if (deco_type == 0)
            {
                detail = detail + " ｜ 重载段缺 deco 类型样本";
                return false;
            }
            I_Map smoke_map = before_workspace.Runtime.Map;
            int grid_x = 0;
            int grid_y = 0;
            if (Find_Free_Cell(smoke_map.Size_X / 2, smoke_map.Size_Y / 2, out grid_x, out grid_y) == false)
            {
                detail = detail + " ｜ 重载段找不到空格";
                return false;
            }
            if (_edit.Place_At(grid_x, grid_y, deco_type) != ED_Edit_Result.Edit_OK)
            {
                detail = detail + " ｜ 重载前放置被拒 ｜ " + _edit.Get_Last_Message();
                return false;
            }
            if (_model.Instance_Count != before_count + 1)
            {
                pass = false;
                detail = detail + " ｜ 重载前脏改未生效 " + _model.Instance_Count + "/" + (before_count + 1);
            }
            I_File_IO io = before_workspace.Runtime.File_IO;
            string data_dir = before_workspace.Data_Dir;
            string[] file_names = new string[]
            {
                                ED_Data_Locator.Entity_File_Name,
                                ED_Data_Locator.Deco_File_Name,
                                ED_Data_Locator.Map_File_Name
            };
            byte[][] before_bytes = new byte[file_names.Length][];
            for (int i = 0; i < file_names.Length; i = i + 1)
            {
                before_bytes[i] = io.Read_Bytes(data_dir + "/" + file_names[i]);
            }
            Button reload_button = _top_bar.GetNodeOrNull<Button>("Top_Bar_Box/EDG_Top_Reload");
            if (reload_button == null)
            {
                detail = detail + " ｜ 重载钮缺失";
                return false;
            }
            reload_button.EmitSignal(BaseButton.SignalName.Pressed);
            if (Workspace == before_workspace)
            {
                pass = false;
                detail = detail + " ｜ 重载后工作区未换";
            }
            if (_model.Instance_Count != before_count)
            {
                pass = false;
                detail = detail + " ｜ 重载后实例数未回磁盘值 " + _model.Instance_Count + "/" + before_count;
            }
            if (_edit.Get_Selected_Instance() != -1)
            {
                pass = false;
                detail = detail + " ｜ 重载后控制器选中未清";
            }
            if (_world.Get_Selected_Instance() != -1)
            {
                pass = false;
                detail = detail + " ｜ 重载后视口选中未清";
            }
            if (_status.Get_Error().Length != 0)
            {
                pass = false;
                detail = detail + " ｜ 重载后底栏有错误位 " + _status.Get_Error();
            }
            string status_line = _status.Get_Status_Line();
            if (status_line.Contains("装饰物实例 " + _model.Instance_Count, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 重载后状态栏实例数不符";
            }
            if (Workspace != null && status_line.Contains(Workspace.Runtime.Map.Hash, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 重载后状态栏缺地图指纹";
            }
            int window_count = _windows.Get_Window_Count();
            if (window_count != 0)
            {
                pass = false;
                detail = detail + " ｜ 重载后窗口未清 " + window_count;
            }
            for (int i = 0; i < file_names.Length; i = i + 1)
            {
                byte[] after = io.Read_Bytes(data_dir + "/" + file_names[i]);
                bool same = after.Length == before_bytes[i].Length;
                for (int k = 0; same == true && k < after.Length; k = k + 1)
                {
                    if (after[k] != before_bytes[i][k])
                    {
                        same = false;
                    }
                }
                if (same == false)
                {
                    pass = false;
                    detail = detail + " ｜ 重载写盘 " + file_names[i];
                }
            }
            if (EDG_Log.Get_Text().Contains("重载就绪", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ Log 缺重载就绪";
            }
            (bool tt, bool tb, bool tn) = _toggle_bar.Get_Layers();
            (bool wb, bool wr, bool wh, bool wp, bool wt, bool wd) = _world.Get_Debug_Visible();
            if (wt != tt || wb != tb || wr != tn || wh != tn || wp != tn || wd != tn)
            {
                pass = false;
                detail = detail + " ｜ 渲染勾选与视口不一致";
            }
            GD.Print("editor_smoke_reload ｜ 实例 " + before_count + " ｜ 窗口 " + window_count
                + " ｜ " + (pass == true ? "PASS" : "FAIL") + detail);
            return pass;
        }
        /// <summary>
        /// 真机探针（`--editor-probe`）——headless 恒假的物理属性只在真机判：
        /// `is_embedded == false` · 窗口 id ≥ 1 · 弹出左上角 = 鼠标点（K105 · 分层判据第三层）；
        /// 并跑 <see cref="Run_Smoke_Deco_Color"/> 补真机色读（headless 为 dummy 后端读不到实例色 · K154）。
        /// </summary>
        private void Run_Probe()
        {
            if (Workspace == null)
            {
                Fail_Smoke("工作区缺失");
                return;
            }
            bool pass = true;
            string detail = string.Empty;
            string key = "probe.window";
            // 读鼠标点——断言用期望 = 鼠标点经屏内钳制（与注册表同规则的独立算法）
            Vector2I mouse = DisplayServer.MouseGetPosition();
            ED_Window_Spec spec = new ED_Window_Spec();
            spec.Key = key;
            spec.Title = "探针窗口";
            spec.Width = 320;
            spec.Height = 220;
            spec.Items = new ED_Window_Item[0];
            EDG_Window? window = _windows.Open_Window(spec);
            bool embedded = true;
            int window_id = 0;
            string placed_text = "无";
            if (window == null)
            {
                pass = false;
                detail = detail + " ｜ 探针窗口未打开";
            }
            else
            {
                embedded = window.IsEmbedded();
                window_id = window.GetWindowId();
                ED_Window_Rect got = window.Get_Window_Rect();
                placed_text = got.X + "," + got.Y;
                if (embedded == true)
                {
                    pass = false;
                    detail = detail + " ｜ is_embedded 为 true（非真机显示）";
                }
                if (window_id < 1)
                {
                    pass = false;
                    detail = detail + " ｜ 窗口 id " + window_id;
                }
                int expect_x = mouse.X;
                int expect_y = mouse.Y;
                Rect2I usable = DisplayServer.ScreenGetUsableRect();
                if (usable.Size.X > 0 && usable.Size.Y > 0)
                {
                    if (expect_x > usable.Size.X - spec.Width)
                    {
                        expect_x = usable.Size.X - spec.Width;
                    }
                    if (expect_y > usable.Size.Y - spec.Height)
                    {
                        expect_y = usable.Size.Y - spec.Height;
                    }
                    if (expect_x < 0)
                    {
                        expect_x = 0;
                    }
                    if (expect_y < 0)
                    {
                        expect_y = 0;
                    }
                }
                if (got.X != expect_x || got.Y != expect_y)
                {
                    pass = false;
                    detail = detail + " ｜ 弹出位置非鼠标点 (" + got.X + "," + got.Y + ")/(" + expect_x + "," + expect_y + ")";
                }
                _windows.Close_Window(key);
            }
            if (Run_Smoke_Deco_Color(ref detail) == false)
            {
                pass = false;
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_probe ｜ 嵌入 " + embedded + " ｜ 窗口 id " + window_id + " ｜ 弹位 " + placed_text
                + " ｜ " + verdict + detail);
            ProcessMode = ProcessModeEnum.Disabled;
            if (pass == true)
            {
                GetTree().Quit(0);
                return;
            }
            GetTree().Quit(1);
        }
    }
}
