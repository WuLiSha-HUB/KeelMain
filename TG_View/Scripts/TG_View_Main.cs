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
        /// 轴满值——单位矢量的模（千分位定点）。
        /// </summary>
        private const int Axis_Full = 1000;

        /// <summary>
        /// 画面帧诊断显示（左下角小字）。
        /// </summary>
        private Label _frame_label = null!;

        /// <summary>
        /// 底色遮罩——3D ACT 态时隐藏，避免不透明 2D 层盖住 3D 画面。
        /// </summary>
        private ColorRect _backdrop = null!;

        /// <summary>
        /// 3D ACT 画面——线框视图。
        /// </summary>
        private TG_View_Act_World _act_world = null!;

        /// <summary>
        /// 3D 画面相机节点——冒烟读数（越肩机位）用。
        /// </summary>
        private Camera3D _act_camera = null!;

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
        /// 进入 3D ACT 测试态按钮（列表页）。
        /// </summary>
        private Button _enter_act_button = null!;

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
        /// 冒烟：进入 3D ACT（打开列表）是否已投递。
        /// </summary>
        private bool _smoke_act_sent;

        /// <summary>
        /// 冒烟：进入 3D ACT 测试态是否已投递。
        /// </summary>
        private bool _smoke_enter_sent;

        /// <summary>
        /// 冒烟：攻击开始是否已投递。
        /// </summary>
        private bool _smoke_attack_sent;

        /// <summary>
        /// 冒烟：退出 3D ACT（返回主菜单）是否已投递。
        /// </summary>
        private bool _smoke_exit_sent;

        /// <summary>
        /// 冒烟：重入 3D ACT（打开列表）是否已投递。
        /// </summary>
        private bool _smoke_reenter_list_sent;

        /// <summary>
        /// 冒烟：重入 3D ACT 测试态是否已投递。
        /// </summary>
        private bool _smoke_reenter_sent;

        /// <summary>
        /// 冒烟：重入后再次攻击开始是否已投递。
        /// </summary>
        private bool _smoke_attack2_sent;

        /// <summary>
        /// 冒烟：鼠标转镜头是否已注入。
        /// </summary>
        private bool _smoke_mouse_sent;

        /// <summary>
        /// 冒烟：退出意图是否已投递。
        /// </summary>
        private bool _smoke_quit_sent;
        /// <summary>
        /// 冒烟：W 键段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_w_phase;
        /// <summary>
        /// 冒烟：W 键段前的位置X。
        /// </summary>
        private int _smoke_w_x0;
        /// <summary>
        /// 冒烟：W 键段后的位置X。
        /// </summary>
        private int _smoke_w_x1;
        /// <summary>
        /// 冒烟：W 键段前的位置Y。
        /// </summary>
        private int _smoke_w_y0;
        /// <summary>
        /// 冒烟：W 键段后的位置Y。
        /// </summary>
        private int _smoke_w_y1;
        /// <summary>
        /// 冒烟：D 键段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_d_phase;
        /// <summary>
        /// 冒烟：D 键段前的位置Y。
        /// </summary>
        private int _smoke_d_y0;
        /// <summary>
        /// 冒烟：D 键段后的位置Y。
        /// </summary>
        private int _smoke_d_y1;
        /// <summary>
        /// 冒烟：相机相对段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_rel_phase;
        /// <summary>
        /// 冒烟：相机相对段前的位置X。
        /// </summary>
        private int _smoke_rel_x0;
        /// <summary>
        /// 冒烟：相机相对段后的位置X。
        /// </summary>
        private int _smoke_rel_x1;
        /// <summary>
        /// 冒烟：相机相对段前的位置Y。
        /// </summary>
        private int _smoke_rel_y0;
        /// <summary>
        /// 冒烟：相机相对段后的位置Y。
        /// </summary>
        private int _smoke_rel_y1;
        /// <summary>
        /// 冒烟：鼠标左键段相态（0 未开始 · 1 已按下 · 2 已读数 · 3 已松开）。
        /// </summary>
        private int _smoke_lmb_phase;
        /// <summary>
        /// 冒烟：鼠标左键按下后读到的角色状态名。
        /// </summary>
        private string _smoke_lmb_state = string.Empty;
        /// <summary>
        /// 冒烟：Q 键段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_q_phase;
        /// <summary>
        /// 冒烟：鼠标右键段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_rmb_phase;
        /// <summary>
        /// 冒烟：攻击态移动段相态（0 未开始 · 1 已按下 · 2 已松开）。
        /// </summary>
        private int _smoke_atk_move_phase;
        /// <summary>
        /// 冒烟：攻击态移动段前的位置X。
        /// </summary>
        private int _smoke_atk_move_x0;
        /// <summary>
        /// 冒烟：攻击态移动段后的位置X。
        /// </summary>
        private int _smoke_atk_move_x1;

        /// <summary>
        /// 最近一次冒烟打印的段落组合——只在组合变化时打印。
        /// </summary>
        private string _smoke_key = string.Empty;

        /// <summary>
        /// 截图模式——在关键帧把视口存成 PNG，供目视验收。
        /// </summary>
        private bool _shot_mode;

        /// <summary>
        /// 截图进度（0 未开始 / 1 主菜单已截 / 2 列表已截 / 3 信息已截 / 4 ACT 已截）。
        /// </summary>
        private int _shot_step;
        /// <summary>
        /// 终态包落盘路径——由 --tg-dump 给出；空串即不落盘。
        /// </summary>
        private string _dump_path = string.Empty;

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
            if (_smoke == true)
            {
                _auto_quit = true;
            }
            _session = new TG_Session();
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
            Poll_Act_Axis();
            _pushed_frame_count = _pushed_frame_count + _session.Advance(delta);
            Refresh_Frame_View();
            if (_shot_mode == true)
            {
                Take_Shots();
            }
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
                if (_pushed_frame_count >= 850)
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
        /// 3D ACT 输入——捕获态下鼠标左键攻击、右键防御、Q 锁定（按下 / 松开各投一条意图）。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _Input(InputEvent @event)
        {
            if (_act_world.Visible == false || _act_world.Is_Mouse_Captured() == false)
            {
                return;
            }
            InputEventMouseButton? button = @event as InputEventMouseButton;
            if (button != null)
            {
                if (button.ButtonIndex == MouseButton.Left)
                {
                    if (button.Pressed == true)
                    {
                        _session.Stash_Intent(TG_Intent.Attack_Start);
                        return;
                    }
                    _session.Stash_Intent(TG_Intent.Attack_End);
                    return;
                }
                if (button.ButtonIndex == MouseButton.Right)
                {
                    if (button.Pressed == true)
                    {
                        _session.Stash_Intent(TG_Intent.Guard_Start);
                        return;
                    }
                    _session.Stash_Intent(TG_Intent.Guard_End);
                    return;
                }
                return;
            }
            InputEventKey? key = @event as InputEventKey;
            if (key != null && key.Pressed == true && key.Echo == false && key.Keycode == Key.Q)
            {
                _session.Stash_Intent(TG_Intent.Lock_Target);
            }
        }
        /// <summary>
        /// 3D ACT 轴输入——每宿主帧读 WASD 键态，按相机水平方位折成世界轴矢量（模恒 1000）交给门面。
        /// </summary>
        private void Poll_Act_Axis()
        {
            if (_act_world.Visible == false || _act_world.Is_Mouse_Captured() == false)
            {
                _session.Stash_Axis(0, 0);
                return;
            }
            int forward = 0;
            int right = 0;
            if (Input.IsKeyPressed(Key.W) == true)
            {
                forward = forward + 1;
            }
            if (Input.IsKeyPressed(Key.S) == true)
            {
                forward = forward - 1;
            }
            if (Input.IsKeyPressed(Key.D) == true)
            {
                right = right + 1;
            }
            if (Input.IsKeyPressed(Key.A) == true)
            {
                right = right - 1;
            }
            Vector3 forward_vec;
            Vector3 right_vec;
            _act_world.Get_Camera_Ground_Axis(out forward_vec, out right_vec);
            int axis_a;
            int axis_b;
            Compute_Axis(forward, right, forward_vec, right_vec, out axis_a, out axis_b);
            _session.Stash_Axis(axis_a, axis_b);
        }
        /// <summary>
        /// 本地输入（前 / 右）→ 世界轴矢量——本地矢量归一（对角线 → 1/√2）后按相机水平基展开，
        /// 取引擎 X / Z 折成千分位定点（Keel 两轴 = 引擎 X / Z）。
        /// </summary>
        /// <param name="forward">前向输入（-1 / 0 / 1）。</param>
        /// <param name="right">右向输入（-1 / 0 / 1）。</param>
        /// <param name="forward_vec">相机水平前向（单位向量）。</param>
        /// <param name="right_vec">相机水平右向（单位向量）。</param>
        /// <param name="axis_a">首轴（千分位定点）。</param>
        /// <param name="axis_b">次轴（千分位定点）。</param>
        private static void Compute_Axis(int forward, int right, Vector3 forward_vec, Vector3 right_vec, out int axis_a, out int axis_b)
        {
            axis_a = 0;
            axis_b = 0;
            if (forward == 0 && right == 0)
            {
                return;
            }
            Vector2 local = new Vector2((float)right, (float)forward).Normalized();
            Vector3 world = forward_vec * local.Y + right_vec * local.X;
            axis_a = Mathf.RoundToInt(world.X * Axis_Full);
            axis_b = Mathf.RoundToInt(world.Z * Axis_Full);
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
            if (_pushed_frame_count >= 380 && _smoke_act_sent == false)
            {
                _smoke_act_sent = true;
                _session.Stash_Intent(TG_Intent.Open_List);
            }
            if (_pushed_frame_count >= 395 && _smoke_enter_sent == false)
            {
                _smoke_enter_sent = true;
                _enter_act_button.EmitSignal(Button.SignalName.Pressed);
            }
            if (_pushed_frame_count >= 410 && _smoke_attack_sent == false)
            {
                _smoke_attack_sent = true;
                _session.Stash_Intent(TG_Intent.Attack_Start);
            }
            if (_pushed_frame_count >= 450 && _smoke_w_phase == 0)
            {
                _smoke_w_phase = 1;
                _smoke_w_x0 = Smoke_Int("dogs.hero", "位置X");
                _smoke_w_y0 = Smoke_Int("dogs.hero", "位置Y");
                Inject_Key(Key.W, true);
            }
            if (_pushed_frame_count >= 470 && _smoke_w_phase == 1)
            {
                _smoke_w_phase = 2;
                Inject_Key(Key.W, false);
                _smoke_w_x1 = Smoke_Int("dogs.hero", "位置X");
                _smoke_w_y1 = Smoke_Int("dogs.hero", "位置Y");
            }
            if (_pushed_frame_count >= 500 && _smoke_exit_sent == false)
            {
                _smoke_exit_sent = true;
                _session.Stash_Intent(TG_Intent.Back_Main);
            }
            if (_pushed_frame_count >= 530 && _smoke_reenter_list_sent == false)
            {
                _smoke_reenter_list_sent = true;
                _session.Stash_Intent(TG_Intent.Open_List);
            }
            if (_pushed_frame_count >= 545 && _smoke_reenter_sent == false)
            {
                _smoke_reenter_sent = true;
                _enter_act_button.EmitSignal(Button.SignalName.Pressed);
            }
            if (_pushed_frame_count >= 580 && _smoke_attack2_sent == false)
            {
                _smoke_attack2_sent = true;
                _session.Stash_Intent(TG_Intent.Attack_Start);
            }
            if (_pushed_frame_count >= 640 && _smoke_d_phase == 0)
            {
                _smoke_d_phase = 1;
                _smoke_d_y0 = Smoke_Int("dogs.hero", "位置Y");
                Inject_Key(Key.D, true);
            }
            if (_pushed_frame_count >= 660 && _smoke_d_phase == 1)
            {
                _smoke_d_phase = 2;
                Inject_Key(Key.D, false);
                _smoke_d_y1 = Smoke_Int("dogs.hero", "位置Y");
            }
            if (_pushed_frame_count >= 700 && _smoke_mouse_sent == false)
            {
                _smoke_mouse_sent = true;
                InputEventMouseMotion motion = new InputEventMouseMotion();
                motion.Relative = new Vector2(125.0f, 0.0f);
                Input.ParseInputEvent(motion);
            }
            if (_pushed_frame_count >= 720 && _smoke_rel_phase == 0)
            {
                _smoke_rel_phase = 1;
                _smoke_rel_x0 = Smoke_Int("dogs.hero", "位置X");
                _smoke_rel_y0 = Smoke_Int("dogs.hero", "位置Y");
                Inject_Key(Key.W, true);
            }
            if (_pushed_frame_count >= 740 && _smoke_rel_phase == 1)
            {
                _smoke_rel_phase = 2;
                Inject_Key(Key.W, false);
                _smoke_rel_x1 = Smoke_Int("dogs.hero", "位置X");
                _smoke_rel_y1 = Smoke_Int("dogs.hero", "位置Y");
            }
            if (_pushed_frame_count >= 760 && _smoke_lmb_phase == 0)
            {
                _smoke_lmb_phase = 1;
                Inject_Mouse_Button(MouseButton.Left, true);
            }
            if (_pushed_frame_count >= 765 && _smoke_lmb_phase == 1)
            {
                _smoke_lmb_phase = 2;
                _smoke_lmb_state = Smoke_Value("dogs.hero", "状态");
            }
            if (_pushed_frame_count >= 770 && _smoke_lmb_phase == 2)
            {
                _smoke_lmb_phase = 3;
                Inject_Mouse_Button(MouseButton.Left, false);
            }
            if (_pushed_frame_count >= 772 && _smoke_rmb_phase == 0)
            {
                _smoke_rmb_phase = 1;
                Inject_Mouse_Button(MouseButton.Right, true);
            }
            if (_pushed_frame_count >= 776 && _smoke_rmb_phase == 1)
            {
                _smoke_rmb_phase = 2;
                Inject_Mouse_Button(MouseButton.Right, false);
            }
            if (_pushed_frame_count >= 768 && _smoke_atk_move_phase == 0)
            {
                _smoke_atk_move_phase = 1;
                _smoke_atk_move_x0 = Smoke_Int("dogs.hero", "位置X");
                Inject_Key(Key.W, true);
            }
            if (_pushed_frame_count >= 778 && _smoke_atk_move_phase == 1)
            {
                _smoke_atk_move_phase = 2;
                Inject_Key(Key.W, false);
                _smoke_atk_move_x1 = Smoke_Int("dogs.hero", "位置X");
            }
            if (_pushed_frame_count >= 790 && _smoke_q_phase == 0)
            {
                _smoke_q_phase = 1;
                Inject_Key(Key.Q, true);
            }
            if (_pushed_frame_count >= 800 && _smoke_q_phase == 1)
            {
                _smoke_q_phase = 2;
                Inject_Key(Key.Q, false);
            }
            if (_pushed_frame_count >= 830 && _smoke_quit_sent == false)
            {
                _smoke_quit_sent = true;
                GD.Print("[TG][smoke][input] w_dx=" + (_smoke_w_x1 - _smoke_w_x0).ToString()
                    + " w_dy=" + (_smoke_w_y1 - _smoke_w_y0).ToString()
                    + " d_dy=" + (_smoke_d_y1 - _smoke_d_y0).ToString()
                    + " rel_dx=" + (_smoke_rel_x1 - _smoke_rel_x0).ToString()
                    + " rel_dy=" + (_smoke_rel_y1 - _smoke_rel_y0).ToString()
                    + " lmb=" + _smoke_lmb_state
                    + " atk_dx=" + (_smoke_atk_move_x1 - _smoke_atk_move_x0).ToString());
                _session.Stash_Intent(TG_Intent.Quit);
            }
        }
        /// <summary>
        /// 合成按键事件注入引擎输入层——冒烟驱动走真实键态路径。
        /// </summary>
        /// <param name="key">键码。</param>
        /// <param name="pressed">true = 按下；false = 松开。</param>
        private static void Inject_Key(Key key, bool pressed)
        {
            InputEventKey key_event = new InputEventKey();
            key_event.Keycode = key;
            key_event.PhysicalKeycode = key;
            key_event.Pressed = pressed;
            Input.ParseInputEvent(key_event);
        }
        /// <summary>
        /// 合成鼠标按键事件注入引擎输入层——冒烟驱动走真实按键路径。
        /// </summary>
        /// <param name="button">鼠标键。</param>
        /// <param name="pressed">true = 按下；false = 松开。</param>
        private static void Inject_Mouse_Button(MouseButton button, bool pressed)
        {
            InputEventMouseButton mouse_event = new InputEventMouseButton();
            mouse_event.ButtonIndex = button;
            mouse_event.Pressed = pressed;
            Input.ParseInputEvent(mouse_event);
        }
        /// <summary>
        /// 冒烟读数——按当前画面帧取整数。
        /// </summary>
        /// <param name="section">段名。</param>
        /// <param name="key">键名。</param>
        /// <returns>整数值；缺段缺键返回 -1。</returns>
        private int Smoke_Int(string section, string key)
        {
            TG_View_Frame_Reader reader = new TG_View_Frame_Reader(_session.View);
            return reader.Get_Int(section, key);
        }
        /// <summary>
        /// 冒烟读数——按当前画面帧取文本。
        /// </summary>
        /// <param name="section">段名。</param>
        /// <param name="key">键名。</param>
        /// <returns>值；缺段缺键返回空串。</returns>
        private string Smoke_Value(string section, string key)
        {
            TG_View_Frame_Reader reader = new TG_View_Frame_Reader(_session.View);
            return reader.Get_Value(section, key);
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
                return;
            }
            if (_shot_step == 3 && _pushed_frame_count >= 420)
            {
                _shot_step = 4;
                Save_Shot("shot_act.png");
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
            _backdrop = GetNode<ColorRect>("Backdrop");
            _act_world = GetNode<TG_View_Act_World>("ActWorld");
            _act_camera = GetNode<Camera3D>("ActWorld/ActCamera");

            _quit_button = GetNode<Button>("Btn_Quit");
            _quit_button.Pressed += On_Quit_Pressed;
            _list_button = GetNode<Button>("MainMenuPanel/Btn_List");
            _list_button.Pressed += On_Open_List_Pressed;
            _info_button = GetNode<Button>("MainMenuPanel/Btn_Info");
            _info_button.Pressed += On_Open_Info_Pressed;
            _back_button = GetNode<Button>("ListPanel/Btn_Back");
            _back_button.Pressed += On_Back_Main_Pressed;
            _enter_act_button = GetNode<Button>("ListPanel/Btn_Enter_Act");
            _enter_act_button.Pressed += On_Enter_Act_Pressed;

            _item_labels = new Label[TG_Data_Ids.Item_Slot_Count];
            for (int i = 0; i < _item_labels.Length; i = i + 1)
            {
                _item_labels[i] = GetNode<Label>("ListPanel/Item_" + i.ToString());
            }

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
            TG_View_Frame_Reader reader = new TG_View_Frame_Reader(view);
            _quit_requested = reader.Get_Int("cats.cmd", "退出请求") == 1;
            Refresh_Ui(reader);
            if (_smoke == true)
            {
                string key = "main_menu=" + reader.Has_Section("state.main_menu").ToString()
                    + " test_list=" + reader.Has_Section("state.test_list").ToString()
                    + " info=" + reader.Has_Section("modal.info").ToString()
                    + " scroll=" + reader.Get_Int("modal.info", "滚动位置").ToString()
                    + " act=" + reader.Has_Section("state.3d_act").ToString()
                    + " hero=" + reader.Get_Value("dogs.hero", "状态")
                    + " hit=" + reader.Get_Int("state.3d_act", "命中数").ToString()
                    + " hp=" + reader.Get_Int("state.3d_act", "靶生命").ToString()
                    + " posx=" + reader.Get_Int("dogs.hero", "位置X").ToString()
                    + " camx=" + Mathf.RoundToInt(_act_camera.Position.X * 1000.0f).ToString()
                    + " camz=" + Mathf.RoundToInt(_act_camera.Position.Z * 1000.0f).ToString()
                    + " c3d=" + reader.Get_Int("collision.group", "组数").ToString()
                    + " wire=" + _act_world.Get_Wire_Segment_Count().ToString()
                    + " enter=" + _enter_act_button.IsVisibleInTree().ToString();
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
            bool act = reader.Has_Section("state.3d_act");

            _main_menu_panel.Visible = main_menu;
            _list_panel.Visible = test_list;
            _info_layer.Visible = info;
            _backdrop.Visible = act == false;
            _act_world.Set_Active(act);
            if (act == true)
            {
                _act_world.Refresh_World(reader);
            }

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

        /// <summary>
        /// 进入 3D ACT 测试态按钮（列表页）。
        /// </summary>
        private void On_Enter_Act_Pressed()
        {
            _session.Stash_Intent(TG_Intent.Enter_Act);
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
