using Godot;
using Keel_Editor_Core;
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
        /// 最近一次高亮的命中实例数（0 = 无高亮）——冒烟断言读它，与面板统计独立计算。
        /// </summary>
        private int _last_highlight_count;
        /// <summary>
        /// debug 区域——三层勾选的唯一界面入口，变更经本类转给视口。
        /// </summary>
        private EDG_Region_Debug _debug = null!;
        /// <summary>
        /// 编辑模型——GUI 侧唯一可写副本，三个读面都以它为准。
        /// </summary>
        private ED_Edit_Model _model = null!;
        /// <summary>
        /// 编辑控制器——放置 / 删除 / 移动 / 保存的唯一动作面。
        /// </summary>
        private EDG_Edit_Ctrl _edit = null!;
        /// <summary>
        /// 类型面板——选中事件与编辑后刷新都要用。
        /// </summary>
        private EDG_Region_Types _types = null!;
        /// <summary>
        /// 状态栏——编辑后实例数要跟着刷新。
        /// </summary>
        private EDG_Region_Status _status = null!;
        /// <summary>
        /// 日志区——过程与缺失的留痕（装载 / 缺失资产 / 编辑动作 / 保存），默认隐藏。
        /// </summary>
        private EDG_Region_Log _log = null!;

        /// <summary>
        /// 引擎就绪——装载工作区 → 配置视口 → 接线类型面板 → 按需跑冒烟。
        /// 装载失败不静默：摘要末行标「未就绪」，同时出 ERROR 级日志。
        /// </summary>
        public override void _Ready()
        {
            GD.Print("keel_editor " + ED_App_Info.Get_Version());
            Workspace = ED_Workspace.Load_Default();
            GD.Print(Workspace.Get_Summary());
            if (Workspace.Loaded == false)
            {
                GD.PushError("编辑器装载未就绪 ｜ " + Workspace.Last_Error);
                EDG_Log.Add(EDG_Log.Level_Err, "装载未就绪 ｜ " + Workspace.Last_Error);
            }
            else
            {
                EDG_Log.Add(EDG_Log.Level_Info, "装载就绪 ｜ 包 " + Workspace.Runtime.Map.Name);
            }
            _model = ED_Edit_Model.From(Workspace.Runtime.Entity_Set, Workspace.Runtime.Deco_Set);
            _world = GetNode<EDG_World>("EDG_World");
            _world.Configure(Workspace, _model);
            _types = GetNode<EDG_Region_Types>("EDG_Frame/EDG_Frame_Left/EDG_Region_Types");
            _types.Type_Selected += On_Type_Selected;
            _types.Bind_Data(Workspace, _model);
            _pick = GetNode<EDG_Region_Pick>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Pick");
            _pick.Bind_World(_world);
            _status = GetNode<EDG_Region_Status>("EDG_Frame/EDG_Frame_Bottom/EDG_Region_Status");
            _status.Bind_Data(Workspace, _model);
            _debug = GetNode<EDG_Region_Debug>("EDG_Frame/EDG_Frame_View/EDG_View_Toggle_Bar/EDG_Region_Debug");
            _debug.Layers_Changed += On_Debug_Layers_Changed;
            _edit = new EDG_Edit_Ctrl();
            _edit.Configure(_model, _world, Workspace, _types, _status);
            _world.Cell_Clicked += On_Cell_Clicked;
            _world.Instance_Clicked += On_Instance_Clicked;
            _world.Cell_Drag_End += On_Cell_Drag_End;
            _top_bar = GetNode<EDG_Top_Bar>("EDG_Frame/EDG_Frame_Top/EDG_Top_Bar");
            _top_bar.Region_Toggled += On_Region_Toggled;
            _top_bar.Save_Pressed += On_Save_Pressed;
            _top_bar.Edit_Toggled += On_Edit_Toggled;
            _log = GetNode<EDG_Region_Log>("EDG_Frame/EDG_Frame_Right/EDG_Region_Log");
            _log.Bind_Data(Workspace, _model);
            if (Has_User_Arg("--editor-edit") == true)
            {
                _edit.Set_Enabled(true);
            }
            _top_bar.Set_Edit_Enabled(_edit.Get_Enabled());
            if (Has_User_Arg("--editor-debug") == true)
            {
                _debug.Set_Layers(true, true, true, true);
                On_Debug_Layers_Changed();
            }
            if (Has_User_Arg("--editor-log-open") == true)
            {
                Toggle_Region("log", true);
            }
            if (Has_User_Arg("--editor-smoke") == true)
            {
                Run_Smoke(_types, _pick, _status);
            }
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
        private void Run_Smoke(EDG_Region_Types types, EDG_Region_Pick pick, EDG_Region_Status status)
        {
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
                if (is_deco == true && deco_type == 0 && types.Count_Instances(type_id) > 0)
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
            int expected = types.Count_Instances(deco_type);
            types.Select_Type(deco_type);
            if (_last_highlight_count != expected)
            {
                pass = false;
                detail = detail + " ｜ 高亮数不符 " + _last_highlight_count + "/" + expected;
            }
            types.Select_Type(other_type);
            if (_last_highlight_count != 0)
            {
                pass = false;
                detail = detail + " ｜ 非 deco 类型高亮 " + _last_highlight_count;
            }
            types.Select_Type(0);
            if (_last_highlight_count != 0)
            {
                pass = false;
                detail = detail + " ｜ 取消后仍有高亮 " + _last_highlight_count;
            }
            Vector3 origin = _world.Get_Camera_Position();
            _world.Pan_By_Keys(false, true, false, false, 0.05f);
            Vector3 after_wasd = _world.Get_Camera_Position();
            float wasd_moved = after_wasd.DistanceTo(origin);
            if (wasd_moved <= 0.0001f)
            {
                pass = false;
                detail = detail + " ｜ WASD 未移动";
            }
            _world.Begin_Drag();
            _world.Drag(new Vector2(20.0f, 0.0f));
            _world.End_Drag();
            Vector3 after_drag = _world.Get_Camera_Position();
            float drag_moved = after_drag.DistanceTo(after_wasd);
            if (drag_moved <= 0.0001f)
            {
                pass = false;
                detail = detail + " ｜ 拖拽未移动";
            }
            _world.Zoom(_world.Get_Zoom_Step());
            Vector3 after_zoom = _world.Get_Camera_Position();
            float zoom_moved = after_zoom.DistanceTo(after_drag);
            if (zoom_moved <= 0.0001f)
            {
                pass = false;
                detail = detail + " ｜ 缩放未移动";
            }
            int target_x = map.Size_X / 2;
            int target_y = map.Size_Y / 2;
            Vector2 target_screen = _world.Get_Screen_Position(_world.Get_World_Of_Cell(target_x, target_y));
            EDG_Pick_Result center_pick = pick.Refresh_Pick(target_screen);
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
                if (center_pick.Solid != map.Is_Solid(center_pick.Grid_X, center_pick.Grid_Y))
                {
                    pass = false;
                    detail = detail + " ｜ 通行与地图不符";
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
            EDG_Pick_Result other_pick = pick.Refresh_Pick(other_screen);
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
            (bool db0, bool dr0, bool dh0, bool dp0) = _world.Get_Debug_Visible();
            if (db0 == true || dr0 == true || dh0 == true || dp0 == true)
            {
                pass = false;
                detail = detail + " ｜ debug 层默认应为关";
            }
            _debug.Set_Layers(true, true, true, true);
            On_Debug_Layers_Changed();
            (bool db1, bool dr1, bool dh1, bool dp1) = _world.Get_Debug_Visible();
            if (db1 == false || dr1 == false || dh1 == false || dp1 == false)
            {
                pass = false;
                detail = detail + " ｜ debug 四层未全开";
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
            Color block_color = Read_Layer_Color("EDG_World_Blocks");
            Color radius_color = Read_Layer_Color("EDG_World_Radii");
            Color height_color = Read_Layer_Color("EDG_World_Heights");
            Color pick_color = Read_Layer_Color("EDG_World_Picks_Cylinder");
            if (Is_Same_Rgb(block_color, EDG_Colors.Debug_Block) == false)
            {
                pass = false;
                detail = detail + " ｜ 阻挡层色不符";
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
            _debug.Set_Layers(true, false, false, false);
            On_Debug_Layers_Changed();
            (bool db2, bool dr2, bool dh2, bool dp2) = _world.Get_Debug_Visible();
            if (db2 == false || dr2 == true || dh2 == true || dp2 == true)
            {
                pass = false;
                detail = detail + " ｜ 分层开关不独立";
            }
            _debug.Set_Layers(false, false, false, false);
            On_Debug_Layers_Changed();
            (bool db3, bool dr3, bool dh3, bool dp3) = _world.Get_Debug_Visible();
            if (db3 == true || dr3 == true || dh3 == true || dp3 == true)
            {
                pass = false;
                detail = detail + " ｜ 全关后仍有层可见";
            }
            (bool ub, bool ur, bool uh, bool up) = _debug.Get_Layers();
            if (ub == true || ur == true || uh == true || up == true)
            {
                pass = false;
                detail = detail + " ｜ 界面勾选未随视口复位";
            }
            if (Run_Smoke_Bar(ref detail) == false)
            {
                pass = false;
                detail = detail + " ｜ 按钮栏段未通过";
            }
            if (Run_Smoke_Edit(ref detail) == false)
            {
                pass = false;
                detail = detail + " ｜ 编辑段未通过";
            }
            if (Run_Smoke_Log(ref detail) == false)
            {
                pass = false;
                detail = detail + " ｜ 日志段未通过";
            }
            if (Run_Smoke_Frame(ref detail) == false)
            {
                pass = false;
                detail = detail + " ｜ 骨架段未通过";
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke ｜ 面板 + 镜头 + 拾取 " + verdict + " ｜ deco 类型 " + deco_type + " 实例 " + expected
                + " ｜ 非 deco 类型 " + other_type + " 实例 0 ｜ 取消 0"
                + " ｜ WASD 位移 " + wasd_moved.ToString("0.###")
                + " ｜ 拖拽位移 " + drag_moved.ToString("0.###")
                + " ｜ 缩放位移 " + zoom_moved.ToString("0.###")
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
        /// debug 勾选变更——界面是唯一入口，视口只认这里转过去的最终状态（命令行初态走同一出口）。
        /// </summary>
        private void On_Debug_Layers_Changed()
        {
            (bool blocks, bool radii, bool heights, bool picks) = _debug.Get_Layers();
            _world.Set_Debug_Layers(blocks, radii, heights, picks);
            GD.Print("debug 开关 ｜ 阻挡 " + Debug_State_Text(blocks)
                + " ｜ 半径 " + Debug_State_Text(radii)
                + " ｜ 高度 " + Debug_State_Text(heights)
                + " ｜ 点击盒 " + Debug_State_Text(picks));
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
        /// 读对照层实际提交的材质色——从节点 Multimesh 的网格材质取，读的是真提交数据。
        /// </summary>
        /// <param name="node_name">世界节点名（EDG_World 子节点）。</param>
        /// <returns>反照率色；链路缺失时返回全零（会被判据判红）。</returns>
        private Color Read_Layer_Color(string node_name)
        {
            MultiMeshInstance3D node = _world.GetNode<MultiMeshInstance3D>(node_name);
            MultiMesh? mesh = node.Multimesh;
            if (mesh == null)
            {
                return new Color(0.0f, 0.0f, 0.0f, 0.0f);
            }
            Mesh? shape = mesh.Mesh;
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
        /// 顶部按钮栏——区域显隐与保存 / 编辑态两钮的唯一界面入口（K80）。
        /// </summary>
        private EDG_Top_Bar _top_bar = null!;
        /// <summary>
        /// 拾取读数区——按钮栏按区域键切显隐时要拿到它（原先是 _Ready 里的局部变量）。
        /// </summary>
        private EDG_Region_Pick _pick = null!;
        /// <summary>
        /// 区域显隐切换——按钮栏报来区域键与目标态，执行面在这一处收口。
        /// </summary>
        /// <param name="key">区域键（world / types / pick / debug / status）。</param>
        /// <param name="visible">目标可见态。</param>
        public void Toggle_Region(string key, bool visible)
        {
            if (key == "world")
            {
                _world.Visible = visible;
                _top_bar.Set_Region_Visible(key, visible);
                GD.Print("区域显隐 ｜ world ｜ " + visible);
                return;
            }
            Control? target = null;
            if (key == "types")
            {
                target = _types;
            }
            if (key == "pick")
            {
                target = _pick;
            }
            if (key == "debug")
            {
                target = _debug;
            }
            if (key == "status")
            {
                target = _status;
            }
            if (key == "log")
            {
                target = _log;
            }
            if (target == null)
            {
                GD.PushWarning("区域显隐 ｜ 未登记的区域键 ｜ " + key);
                return;
            }
            target.Visible = visible;
            _top_bar.Set_Region_Visible(key, visible);
            GD.Print("区域显隐 ｜ " + key + " ｜ " + visible);
        }
        /// <summary>
        /// 按钮栏区域切换——转给区域显隐出口。
        /// </summary>
        /// <param name="key">区域键。</param>
        /// <param name="visible">目标可见态。</param>
        private void On_Region_Toggled(string key, bool visible)
        {
            Toggle_Region(key, visible);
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
            _top_bar.Set_Edit_Enabled(enabled);
        }
        /// <summary>
        /// 冒烟·按钮栏段——接线齐备、区域显隐往返、编辑态开关联动、只读态保存被拒（不写盘）。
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
            Button types_button = _top_bar.GetNode<Button>("Top_Bar_Box/EDG_Top_Toggle_types");
            types_button.EmitSignal(BaseButton.SignalName.Toggled, false);
            if (_types.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 类型面板未被按钮隐藏";
            }
            if (_top_bar.Get_Region_Pressed("types") == true)
            {
                pass = false;
                detail = detail + " ｜ 类型钮按下态未同步";
            }
            types_button.EmitSignal(BaseButton.SignalName.Toggled, true);
            if (_types.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 类型面板未被按钮恢复";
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
            GD.Print("editor_smoke_bar ｜ 接线 / 区域显隐往返 / 编辑态开关 / 只读保存拒绝 " + verdict + detail);
            return pass;
        }
        /// <summary>冒烟·日志段——默认隐藏、按钮展开与收起、缓冲里有装载条目（`--editor-smoke`）。</summary>
        /// <param name="detail">失败明细累加。</param>
        /// <returns>全通过返回 true。</returns>
        private bool Run_Smoke_Log(ref string detail)
        {
            bool pass = true;
            if (_log.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 日志区默认应为隐藏";
            }
            Toggle_Region("log", true);
            if (_log.Visible == false)
            {
                pass = false;
                detail = detail + " ｜ 日志区未被按钮展开";
            }
            if (_top_bar.Get_Region_Pressed("log") == false)
            {
                pass = false;
                detail = detail + " ｜ 日志钮按下态未同步";
            }
            string region_text = EDG_Log.Get_Text();
            if (region_text.Contains("装载", System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 日志区缺装载条目";
            }
            Toggle_Region("log", false);
            if (_log.Visible == true)
            {
                pass = false;
                detail = detail + " ｜ 日志区未被收起";
            }
            string verdict = "FAIL";
            if (pass == true)
            {
                verdict = "PASS";
            }
            GD.Print("editor_smoke_log ｜ 默认隐藏 / 展开 / 有装载条目 " + verdict + detail);
            return pass;
        }
    }
}
