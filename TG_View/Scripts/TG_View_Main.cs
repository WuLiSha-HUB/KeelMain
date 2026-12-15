using Godot;
using TG_Game;

namespace TG_View
{
    /// <summary>
    /// 引擎外观层入口——驱动逻辑门面、解析画面帧、渲染界面。
    /// 本层对 Keel 零依赖：不持内核、不造帧槽、不做任何世界决策；
    /// 输入一律以 TG_Intent 交给门面，显示一律由画面帧串派生。
    /// </summary>
    public partial class TG_View_Main : Control
    {
        /// <summary>
        /// 逻辑门面——逻辑层唯一入口。
        /// </summary>
        private TG_Session _session = null!;

        /// <summary>
        /// 测试世界外观——3D 空间、棋盘地面与实体圆片；只吃画面帧与门面数据。
        /// </summary>
        private TG_View_World3D _world3d = null!;

        /// <summary>
        /// 3D 场景面板——场景态专属的操作按钮容器，非场景态整块隐藏。
        /// </summary>
        private Control _world_panel = null!;

        /// <summary>
        /// 创建新单位按钮（内核指令）。
        /// </summary>
        private Button _btn_new_entity = null!;

        /// <summary>
        /// 删除所有单位按钮（内核指令）。
        /// </summary>
        private Button _btn_delete_all = null!;

        /// <summary>
        /// 返回测试项目列表按钮（内核指令）。
        /// </summary>
        private Button _btn_back_list = null!;

        /// <summary>
        /// 测试项目列表页的「进入 3D 场景」按钮（内核指令）。
        /// </summary>
        private Button _btn_enter_world = null!;

        /// <summary>
        /// 全屏底色块——场景态下隐藏，让 3D 世界可见。
        /// </summary>
        private ColorRect _backdrop = null!;

        /// <summary>
        /// 画面帧诊断显示（左下角小字）。
        /// </summary>
        private Label _frame_label = null!;

        /// <summary>
        /// 退出按钮（常驻右下）。
        /// </summary>
        private Button _quit_button = null!;

        /// <summary>
        /// 打开测试项目列表按钮。
        /// </summary>
        private Button _list_button = null!;

        /// <summary>
        /// 打开人员信息按钮。
        /// </summary>
        private Button _info_button = null!;

        /// <summary>
        /// 返回主菜单按钮。
        /// </summary>
        private Button _back_button = null!;

        /// <summary>
        /// 主菜单面板。
        /// </summary>
        private Control _main_menu_panel = null!;

        /// <summary>
        /// 测试项目列表面板。
        /// </summary>
        private Control _list_panel = null!;

        /// <summary>
        /// 列表空态提示。
        /// </summary>
        private Label _list_empty = null!;

        /// <summary>
        /// 人员信息层（含遮罩与窗口）。
        /// </summary>
        private Control _info_layer = null!;

        /// <summary>
        /// 人员信息窗口正文。
        /// </summary>
        private Label _info_label = null!;

        /// <summary>
        /// 测试项目条目槽位（固定 8 格）。
        /// </summary>
        private Label[] _item_labels = null!;

        /// <summary>
        /// 最近一次渲染的画面帧——只在变化时刷新控件。
        /// </summary>
        private string _last_view = string.Empty;

        /// <summary>
        /// 退出请求——由画面帧的 cats.cmd 段派生，外观层不读数据区。
        /// </summary>
        private bool _quit_requested;

        /// <summary>
        /// 是否已完成关闭——防重复关闭。
        /// </summary>
        private bool _shutdown_done;

        /// <summary>
        /// 是否已打印首帧画面帧——开发期一次性诊断，不影响渲染。
        /// </summary>
        private bool _initial_view_printed;

        /// <summary>
        /// 命令行带 --tg-auto-quit 时自动关门——供 headless 冒烟使用。
        /// </summary>
        private bool _auto_quit;

        /// <summary>
        /// 已推入的逻辑帧数——自动关门判据。
        /// </summary>
        private int _pushed_frame_count;

        /// <summary>
        /// headless 冒烟模式——按帧序自动投递命令，用于无人值守验证。
        /// </summary>
        private bool _smoke;

        /// <summary>
        /// 冒烟：打开列表是否已投递。
        /// </summary>
        private bool _smoke_list_sent;

        /// <summary>
        /// 冒烟：返回主菜单是否已投递。
        /// </summary>
        private bool _smoke_back_sent;

        /// <summary>
        /// 冒烟：打开人员信息是否已投递。
        /// </summary>
        private bool _smoke_info_sent;

        /// <summary>
        /// 冒烟：退出意图是否已投递。
        /// </summary>
        private bool _smoke_quit_sent;

        /// <summary>
        /// 冒烟：生成实体是否已投递。
        /// </summary>
        private bool _smoke_spawn_sent;

        /// <summary>
        /// 冒烟：第二次回到列表是否已投递。
        /// </summary>
        private bool _smoke_list2_sent;

        /// <summary>
        /// 冒烟：进入 3D 场景是否已投递。
        /// </summary>
        private bool _smoke_world_sent;

        /// <summary>
        /// 冒烟：第二次生成是否已投递。
        /// </summary>
        private bool _smoke_spawn2_sent;

        /// <summary>
        /// 冒烟：删除全部是否已投递。
        /// </summary>
        private bool _smoke_delete_sent;

        /// <summary>
        /// 最近一次冒烟打印的段落组合——只在组合变化时打印。
        /// </summary>
        private string _smoke_key = string.Empty;

        /// <summary>
        /// 截图模式——在关键帧把视口存成 PNG，供目视验收。
        /// </summary>
        private bool _shot_mode;

        /// <summary>
        /// 截图进度（0 未开始 / 1 主菜单已截 / 2 列表已截 / 3 全部完成）。
        /// </summary>
        private int _shot_step;
        /// <summary>
        /// 终态包落盘路径——由 --tg-dump 给出；空串即不落盘。
        /// </summary>
        private string _dump_path = string.Empty;
        /// <summary>
        /// 点选自检开关——命令行 `--tg-pick-selftest`。
        /// </summary>
        private bool _pick_selftest;
        /// <summary>
        /// 点选自检是否已执行——只跑一次。
        /// </summary>
        private bool _pick_selftest_done;
        /// <summary>
        /// 判别自检的近点偏移（引擎单位）——落在数据集点击盒内（footman 半径 0.35）。
        /// </summary>
        private const float Pick_Near_Offset = 0.2f;
        /// <summary>
        /// 判别自检的远点偏移（引擎单位）——旧渲染尺寸盒（半径 4.8）内、数据集点击盒外。
        /// </summary>
        private const float Pick_Far_Offset = 1.0f;

        /// <summary>
        /// 进入场景树：开门面 + 取节点接线。
        /// </summary>
        public override void _Ready()
        {
            string[] args = OS.GetCmdlineArgs();
            _dump_path = Read_Arg_Value(args, "--tg-dump");
            int replay_index = System.Array.IndexOf(args, "--tg-replay");
            if (replay_index >= 0 && replay_index + 1 < args.Length)
            {
                Run_Replay(args[replay_index + 1]);
                return;
            }
            _auto_quit = System.Array.IndexOf(OS.GetCmdlineArgs(), "--tg-auto-quit") >= 0;
            _smoke = System.Array.IndexOf(OS.GetCmdlineArgs(), "--tg-smoke") >= 0;
            _shot_mode = System.Array.IndexOf(OS.GetCmdlineArgs(), "--tg-shot") >= 0;
            _pick_selftest = System.Array.IndexOf(OS.GetCmdlineArgs(), "--tg-pick-selftest") >= 0;
            if (_smoke == true)
            {
                _auto_quit = true;
            }
            _world3d = GetNode<TG_View_World3D>("World3D");
            _session = new TG_Session();
            _world3d.Configure();
            Resolve_Nodes();
        }

        /// <summary>
        /// 每宿主帧：推进逻辑 → 读画面帧 → 判退出。
        /// </summary>
        /// <param name="delta">宿主帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            if (_shutdown_done == true)
            {
                return;
            }
            _pushed_frame_count = _pushed_frame_count + _session.Advance(delta);
            Refresh_Frame_View();
            if (_shot_mode == true)
            {
                Take_Shots();
            }
            Run_Pick_Self_Test();
            if (_quit_requested == true)
            {
                if (_smoke == true)
                {
                    GD.Print("[TG][smoke] frame=" + _pushed_frame_count.ToString() + " quit_by_view");
                }
                Shutdown();
                return;
            }
            if (_smoke == true)
            {
                Smoke_Drive();
                if (_pushed_frame_count >= 520)
                {
                    Shutdown();
                    return;
                }
            }
            if (_auto_quit == true && _smoke == false && _pushed_frame_count >= 60)
            {
                Shutdown();
            }
        }

        /// <summary>
        /// 冒烟驱动——按帧序自动投递命令，供 headless 无人值守验证。
        /// </summary>
        private void Smoke_Drive()
        {
            if (_pushed_frame_count >= 15 && _smoke_list_sent == false)
            {
                _smoke_list_sent = true;
                _session.Stash_Intent(TG_Intent.Open_List);
            }
            if (_pushed_frame_count >= 30 && _smoke_back_sent == false)
            {
                _smoke_back_sent = true;
                _session.Stash_Intent(TG_Intent.Back_Main);
            }
            if (_pushed_frame_count >= 45 && _smoke_info_sent == false)
            {
                _smoke_info_sent = true;
                _session.Stash_Intent(TG_Intent.Open_Info);
            }
            if (_pushed_frame_count >= 360 && _smoke_list2_sent == false)
            {
                _smoke_list2_sent = true;
                _session.Stash_Intent(TG_Intent.Open_List);
            }
            if (_pushed_frame_count >= 380 && _smoke_world_sent == false)
            {
                _smoke_world_sent = true;
                _session.Stash_Intent(TG_Intent.Enter_World);
            }
            if (_pushed_frame_count >= 400 && _smoke_spawn_sent == false)
            {
                _smoke_spawn_sent = true;
                _session.Stash_Intent(TG_Intent.Spawn);
            }
            if (_pushed_frame_count >= 420 && _smoke_spawn2_sent == false)
            {
                _smoke_spawn2_sent = true;
                _session.Stash_Intent(TG_Intent.Spawn);
            }
            if (_pushed_frame_count >= 440 && _smoke_delete_sent == false)
            {
                _smoke_delete_sent = true;
                _session.Stash_Intent(TG_Intent.Delete_All);
            }
            if (_pushed_frame_count >= 470 && _smoke_quit_sent == false)
            {
                _smoke_quit_sent = true;
                _session.Stash_Intent(TG_Intent.Quit);
            }
        }

        /// <summary>
        /// 按帧序截取关键画面——供目视验收用，仅在 --tg-shot 时启用。
        /// </summary>
        private void Take_Shots()
        {
            if (_shot_step == 0 && _pushed_frame_count >= 12)
            {
                _shot_step = 1;
                Save_Shot("shot_main.png");
                return;
            }
            if (_shot_step == 1 && _pushed_frame_count >= 24)
            {
                _shot_step = 2;
                Save_Shot("shot_list.png");
                return;
            }
            if (_shot_step == 2 && _pushed_frame_count >= 200)
            {
                _shot_step = 3;
                Save_Shot("shot_info.png");
            }
        }

        /// <summary>
        /// 把当前视口存成 PNG。
        /// </summary>
        /// <param name="file_name">文件名（存到 user:// 根）。</param>
        private void Save_Shot(string file_name)
        {
            Texture2D texture = GetViewport().GetTexture();
            Image image = null!;
            if (texture != null)
            {
                image = texture.GetImage();
            }
            if (image == null)
            {
                GD.Print("[TG][shot] 跳过 ｜ 原因=无渲染输出（headless 环境不产纹理）｜ " + file_name);
                return;
            }
            string path = "user://" + file_name;
            Error error = image.SavePng(path);
            GD.Print("[TG][shot] " + file_name + " ｜ " + error.ToString() + " ｜ " + ProjectSettings.GlobalizePath(path));
        }

        /// <summary>
        /// 离开场景树：确保逻辑门面被干净关闭。
        /// </summary>
        public override void _ExitTree()
        {
            Shutdown();
        }

        /// <summary>
        /// 取场景节点并接好按钮事件——结构全在 Main.tscn，运行时零建树。
        /// </summary>
        private void Resolve_Nodes()
        {
            _main_menu_panel = GetNode<Control>("MainMenuPanel");
            _list_panel = GetNode<Control>("ListPanel");
            _info_layer = GetNode<Control>("InfoLayer");
            _list_empty = GetNode<Label>("ListPanel/List_Empty");
            _info_label = GetNode<Label>("InfoLayer/InfoPanel/Info_Text");
            _frame_label = GetNode<Label>("FrameLabel");

            _quit_button = GetNode<Button>("Btn_Quit");
            _quit_button.Pressed += On_Quit_Pressed;
            _list_button = GetNode<Button>("MainMenuPanel/Btn_List");
            _list_button.Pressed += On_Open_List_Pressed;
            _info_button = GetNode<Button>("MainMenuPanel/Btn_Info");
            _info_button.Pressed += On_Open_Info_Pressed;
            _back_button = GetNode<Button>("ListPanel/Btn_Back");
            _back_button.Pressed += On_Back_Main_Pressed;

            _item_labels = new Label[TG_Data_Ids.Item_Slot_Count];
            for (int i = 0; i < _item_labels.Length; i = i + 1)
            {
                _item_labels[i] = GetNode<Label>("ListPanel/Item_" + i.ToString());
            }

            _backdrop = GetNode<ColorRect>("Backdrop");
            _world_panel = GetNode<Control>("WorldPanel");
            _btn_new_entity = GetNode<Button>("WorldPanel/Btn_New_Entity");
            _btn_new_entity.Pressed += On_New_Entity_Pressed;
            _btn_delete_all = GetNode<Button>("WorldPanel/Btn_Delete_All");
            _btn_delete_all.Pressed += On_Delete_All_Pressed;
            _btn_back_list = GetNode<Button>("WorldPanel/Btn_Back_List");
            _btn_back_list.Pressed += On_Back_List_Pressed;
            Button cam_up = GetNode<Button>("WorldPanel/Btn_Cam_Up");
            cam_up.Pressed += On_Cam_Up_Pressed;
            Button cam_down = GetNode<Button>("WorldPanel/Btn_Cam_Down");
            cam_down.Pressed += On_Cam_Down_Pressed;
            Button cam_left = GetNode<Button>("WorldPanel/Btn_Cam_Left");
            cam_left.Pressed += On_Cam_Left_Pressed;
            Button cam_right = GetNode<Button>("WorldPanel/Btn_Cam_Right");
            cam_right.Pressed += On_Cam_Right_Pressed;
            _btn_enter_world = GetNode<Button>("ListPanel/Btn_Enter_World");
            _btn_enter_world.Pressed += On_Enter_World_Pressed;

            Refresh_Frame_View();
        }

        /// <summary>
        /// 刷新画面帧显示——文本未变化即跳过。
        /// </summary>
        private void Refresh_Frame_View()
        {
            string view = _session.View;
            if (string.Equals(view, _last_view, System.StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_view = view;
            _frame_label.Text = Truncate(view, 720);
            _world3d.Sync(view);
            TG_View_Frame_Reader reader = new TG_View_Frame_Reader(view);
            _quit_requested = reader.Get_Int("cats.cmd", "退出请求") == 1;
            if (_smoke == true)
            {
                string key = "main_menu=" + reader.Has_Section("state.main_menu").ToString()
                    + " test_list=" + reader.Has_Section("state.test_list").ToString()
                    + " world=" + reader.Has_Section("state.world").ToString()
                    + " info=" + reader.Has_Section("modal.info").ToString()
                    + " scroll=" + reader.Get_Int("modal.info", "滚动位置").ToString()
                    + " entities=" + TG_View_World3D.Count_Entities(view).ToString();
                if (string.Equals(key, _smoke_key, System.StringComparison.Ordinal) == false)
                {
                    _smoke_key = key;
                    GD.Print("[TG][smoke] frame=" + _pushed_frame_count.ToString() + " " + key);
                }
            }
            else if (_initial_view_printed == false && view.Length > 0)
            {
                _initial_view_printed = true;
                GD.Print("[TG] 画面帧样例：\n" + view);
            }
            Refresh_Ui(reader);
        }
        /// <summary>
        /// 点选自检——场景态且已有实体时跑一次正例与负例，结果打到标准输出。
        /// 正例：实体屏幕投影点应命中该实体编号；负例：左上角空地应未命中（0）。
        /// </summary>
        private void Run_Pick_Self_Test()
        {
            if (_pick_selftest == false || _pick_selftest_done == true)
            {
                return;
            }
            if (_world3d.Visible == false || _world3d.Entity_Count <= 0)
            {
                return;
            }
            _pick_selftest_done = true;
            Vector2 on_entity = _world3d.Screen_Point_Of(0);
            int hit_unit = _world3d.Pick_Unit_At(on_entity);
            int empty_unit = _world3d.Pick_Unit_At(new Vector2(2.0f, 2.0f));
            int near_unit = _world3d.Pick_Unit_At(_world3d.Screen_Point_Offset_Of(0, Pick_Near_Offset));
            int far_unit = _world3d.Pick_Unit_At(_world3d.Screen_Point_Offset_Of(0, Pick_Far_Offset));
            bool pass = hit_unit > 0 && empty_unit == 0 && near_unit > 0 && far_unit == 0;
            GD.Print("[TG][pick] self_test hit=" + hit_unit.ToString()
                + " empty=" + empty_unit.ToString()
                + " near=" + near_unit.ToString()
                + " far=" + far_unit.ToString()
                + " screen=" + on_entity.X.ToString("F1") + "," + on_entity.Y.ToString("F1")
                + " pass=" + pass.ToString());
            if (_auto_quit == true)
            {
                if (pass == true)
                {
                    GetTree().Quit(0);
                }
                else
                {
                    GetTree().Quit(1);
                }
            }
        }
        /// <summary>
        /// 鼠标左键点选——场景态下把屏幕点交给世界外观，命中结果打到标准输出。
        /// 最小闭环：只验证「屏幕点 → 单元号」这条链；选中态与高亮另立条目。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            if (@event is not InputEventMouseButton button)
            {
                return;
            }
            if (button.ButtonIndex != MouseButton.Left || button.Pressed == false)
            {
                return;
            }
            if (_world3d == null || _world3d.Visible == false)
            {
                return;
            }
            int unit_id = _world3d.Pick_Unit_At(button.Position);
            GD.Print("[pick] screen=" + button.Position.X.ToString("F1") + "," + button.Position.Y.ToString("F1") + " unit=" + unit_id.ToString());
        }

        /// <summary>
        /// 按画面帧调整控件——显隐与内容全部由串决定，外观层只做解析与呈现。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        private void Refresh_Ui(TG_View_Frame_Reader reader)
        {
            bool main_menu = reader.Has_Section("state.main_menu");
            bool test_list = reader.Has_Section("state.test_list");
            bool info = reader.Has_Section("modal.info");
            bool world = reader.Has_Section("state.world");

            _main_menu_panel.Visible = main_menu;
            _list_panel.Visible = test_list;
            _info_layer.Visible = info;
            _world_panel.Visible = world;
            _world3d.Visible = world;
            _backdrop.Visible = world == false;

            if (test_list == true)
            {
                Refresh_Items(reader.Get_Int("state.test_list", "条目数"));
            }
            if (info == false)
            {
                return;
            }
            // 正文由逻辑层裁好（多值以「|」连接），外观层只做分隔符还原
            _info_label.Text = reader.Get_Value("modal.info", "正文").Replace('|', '\n');
        }

        /// <summary>
        /// 按条目数切换固定槽位——超槽不扩树（当前上限即槽位数）。
        /// </summary>
        /// <param name="count">已填条目数。</param>
        private void Refresh_Items(int count)
        {
            if (count < 0)
            {
                count = 0;
            }
            _list_empty.Visible = count == 0;
            for (int i = 0; i < _item_labels.Length; i = i + 1)
            {
                _item_labels[i].Visible = i < count;
            }
        }

        /// <summary>
        /// 截断长文本——诊断区只显示前若干字符。
        /// </summary>
        /// <param name="text">原文。</param>
        /// <param name="limit">最大字符数。</param>
        /// <returns>截断后的文本。</returns>
        private static string Truncate(string text, int limit)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return string.Empty;
            }
            if (text.Length <= limit)
            {
                return text;
            }
            return text.Substring(0, limit) + "\n…";
        }

        /// <summary>
        /// 退出按钮。
        /// </summary>
        private void On_Quit_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Quit);
        }

        /// <summary>
        /// 测试项目列表按钮。
        /// </summary>
        private void On_Open_List_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Open_List);
        }

        /// <summary>
        /// 开发人员信息按钮。
        /// </summary>
        private void On_Open_Info_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Open_Info);
        }

        /// <summary>
        /// 返回主菜单按钮。
        /// </summary>
        private void On_Back_Main_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Back_Main);
        }
        /// <summary>进入 3D 场景按钮。</summary>
        private void On_Enter_World_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Enter_World);
        }
        /// <summary>创建新单位按钮——内核指令。</summary>
        private void On_New_Entity_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Spawn);
        }
        /// <summary>删除所有单位按钮——内核指令。</summary>
        private void On_Delete_All_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Delete_All);
        }
        /// <summary>返回测试项目列表按钮——内核指令。</summary>
        private void On_Back_List_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Open_List);
        }
        /// <summary>镜头上移——纯外观层，不发指令。</summary>
        private void On_Cam_Up_Pressed()
        {
            _world3d.Pan(0.0f, _world3d.Get_Pan_Step());
        }
        /// <summary>镜头下移——纯外观层，不发指令。</summary>
        private void On_Cam_Down_Pressed()
        {
            _world3d.Pan(0.0f, -_world3d.Get_Pan_Step());
        }
        /// <summary>镜头左移——纯外观层，不发指令。</summary>
        private void On_Cam_Left_Pressed()
        {
            _world3d.Pan(-_world3d.Get_Pan_Step(), 0.0f);
        }
        /// <summary>镜头右移——纯外观层，不发指令。</summary>
        private void On_Cam_Right_Pressed()
        {
            _world3d.Pan(_world3d.Get_Pan_Step(), 0.0f);
        }

        /// <summary>
        /// 关闭——门面停泵并关闭内核，随后退进程。
        /// </summary>
        private void Shutdown()
        {
            if (_shutdown_done == true)
            {
                return;
            }
            _shutdown_done = true;
            Write_Dump(_session.Get_Pack());
            _session.Dispose();
            GetTree().Quit();
        }
        /// <summary>
        /// 回放模式——从录像目录重建内核并重放到终帧，打印终态包后退出。
        /// 重放全在逻辑层 TG_Replay 内完成；外观层只取结果，不经手内核。
        /// </summary>
        /// <param name="run_dir">运行目录。</param>
        private void Run_Replay(string run_dir)
        {
            _shutdown_done = true;
            int final_frame;
            string error;
            string pack = TG_Replay.Replay_To_End(run_dir, out final_frame, out error);
            if (pack.Length == 0)
            {
                GD.Print("[TG][replay] 失败 ｜ " + error);
            }
            else
            {
                GD.Print("[TG][replay] 终帧=" + final_frame.ToString() + " ｜ 字节=" + pack.Length.ToString());
                GD.Print(pack);
                Write_Dump(pack);
            }
            GetTree().Quit();
        }
        /// <summary>
        /// 按 --tg-dump 给的可选路径写出终态包——未给路径即无操作。
        /// </summary>
        /// <param name="pack">数据区整区文本。</param>
        private void Write_Dump(string pack)
        {
            if (_dump_path.Length == 0)
            {
                return;
            }
            string error;
            bool ok = TG_Dump.Write_Pack(_dump_path, pack, out error);
            if (ok == false)
            {
                GD.Print("[TG][dump] 失败 ｜ " + error);
                return;
            }
            GD.Print("[TG][dump] 已写 " + _dump_path);
        }
        /// <summary>
        /// 取命令行参数值——参数存在且后面还有一项时返回其值，否则空串。
        /// </summary>
        /// <param name="args">命令行参数。</param>
        /// <param name="name">参数名。</param>
        /// <returns>参数值；缺省为空串。</returns>
        private static string Read_Arg_Value(string[] args, string name)
        {
            int index = System.Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length)
            {
                return string.Empty;
            }
            return args[index + 1];
        }
    }
}
