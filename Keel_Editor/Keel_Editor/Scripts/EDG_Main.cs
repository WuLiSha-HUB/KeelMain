using Godot;
using Keel_Editor_Core;
using Keel_Main;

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
            }
            _world = GetNode<EDG_World>("EDG_World");
            _world.Configure(Workspace);
            EDG_Region_Types types = GetNode<EDG_Region_Types>("EDG_Panel_Host/EDG_Region_Types");
            types.Type_Selected += On_Type_Selected;
            types.Bind_Workspace(Workspace);
            EDG_Region_Pick pick = GetNode<EDG_Region_Pick>("EDG_Panel_Host/EDG_Region_Pick");
            pick.Bind_World(_world);
            EDG_Region_Status status = GetNode<EDG_Region_Status>("EDG_Panel_Host/EDG_Region_Status");
            status.Bind_Workspace(Workspace);
            if (Has_User_Arg("--editor-smoke") == true)
            {
                Run_Smoke(types, pick, status);
            }
        }

        /// <summary>
        /// 选中类型事件——0 表示取消选择；无摆放实例的类型出声且不改画面（不假装成功）。
        /// </summary>
        /// <param name="type_id">类型号（0 = 取消）。</param>
        public void On_Type_Selected(int type_id)
        {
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
            GD.Print("类型高亮 ｜ 类型号 " + type_id + " ｜ 实例 " + count);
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
            I_Deco_Set deco = Workspace.Runtime.Deco_Set;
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
            if (status_line.Contains("类型 " + entities.Type_Count, System.StringComparison.Ordinal) == false)
            {
                pass = false;
                detail = detail + " ｜ 状态栏类型数不符";
            }
            if (status_line.Contains("装饰物实例 " + deco.Count, System.StringComparison.Ordinal) == false)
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
                + " ｜ 状态 " + status_line + detail);
            ProcessMode = ProcessModeEnum.Disabled;
            if (pass == true)
            {
                GetTree().Quit(0);
                return;
            }
            GetTree().Quit(1);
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
    }
}
