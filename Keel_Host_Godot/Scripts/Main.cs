using Godot;
using Keel_Main;
using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 宿主入口——装配内核、驱动帧泵、解析画面帧、渲染最简选单。
    /// 装配与渲染都只在本文件；成员之间互不知晓。
    /// </summary>
    public partial class Main : Control
    {
        /// <summary>
        /// 人员信息窗口的可见行数。
        /// </summary>
        private const int Info_Visible_Lines = 4;

        /// <summary>
        /// 开发人员信息名单——宿主表现层内容，不进内核。
        /// </summary>
        private static readonly string[] Info_Lines = new string[]
        {
            "Keel — 游戏运行期内核",
            "定位：与引擎无关的运行期机制框架",
            "结构：Keel 生态 / 宿主 / Godot 外观层 三实体分立",
            "内核：帧池 + 四类 Tick 单元 + 数据区 + 指令派发",
            "契约：Tree 零实现，Main 只对其落地",
            "确定性：同输入 + 同帧序 = 同结果",
            "数据：bool / int / long / string 四类定长块",
            "时间：逻辑 = 帧号 × 固定 16 ms",
            "输出：画面帧 = 全体单元 View 的拼接",
            "宿主：Keel_Host_Godot 选单演示",
            "版本：Tree / Main 0.7.0 / 0.8.0",
            "作者：雾理莎",
        };

        /// <summary>
        /// 内核实例。
        /// </summary>
        private I_Core _core = null!;

        /// <summary>
        /// 输入暂存（AB 双缓冲）。
        /// </summary>
        private Host_Input_Buffer _buffer = null!;

        /// <summary>
        /// 帧泵。
        /// </summary>
        private Host_Frame_Pump _pump = null!;

        /// <summary>
        /// 命令路由。
        /// </summary>
        private Host_Command_Router _router = null!;

        /// <summary>
        /// 主菜单态。
        /// </summary>
        private Main_Menu_State _main_menu = null!;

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
        /// 是否已完成关闭——防重复关闭。
        /// </summary>
        private bool _shutdown_done;

        /// <summary>
        /// 是否已打印首帧画面帧——开发期一次性诊断，不影响渲染。
        /// </summary>
        private bool _initial_view_printed;

        /// <summary>
        /// 命令行带 --keel-auto-quit 时自动关门——供 headless 冒烟使用。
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
        /// 进入场景树：装配 + 建界面。
        /// </summary>
        public override void _Ready()
        {
            _auto_quit = System.Array.IndexOf(OS.GetCmdlineArgs(), "--keel-auto-quit") >= 0;
            _smoke = System.Array.IndexOf(OS.GetCmdlineArgs(), "--keel-smoke") >= 0;
            _shot_mode = System.Array.IndexOf(OS.GetCmdlineArgs(), "--keel-shot") >= 0;
            if (_smoke == true)
            {
                _auto_quit = true;
            }
            Assemble();
            Resolve_Nodes();
        }

        /// <summary>
        /// 每宿主帧：消化时间 → 推逻辑帧 → 读画面帧 → 判退出。
        /// </summary>
        /// <param name="delta">宿主帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            if (_shutdown_done == true)
            {
                return;
            }
            int frames = _pump.Consume(delta);
            for (int i = 0; i < frames; i = i + 1)
            {
                _buffer.Swap();
                Frame_Row row = _buffer.Take();
                _core.Push_Frame(row);
            }
            _pushed_frame_count = _pushed_frame_count + frames;
            Refresh_Frame_View();
            if (_shot_mode == true)
            {
                Take_Shots();
            }
            if (_router.Quit_Requested == true)
            {
                Shutdown();
                return;
            }
            if (_smoke == true)
            {
                Smoke_Drive();
                if (_pushed_frame_count >= 420)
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
                Stash(Data_Ids.Cmd_Open_List);
            }
            if (_pushed_frame_count >= 30 && _smoke_back_sent == false)
            {
                _smoke_back_sent = true;
                Stash(Data_Ids.Cmd_Back_Main);
            }
            if (_pushed_frame_count >= 45 && _smoke_info_sent == false)
            {
                _smoke_info_sent = true;
                Stash(Data_Ids.Cmd_Open_Info);
            }
        }

        /// <summary>
        /// 按帧序截取关键画面——供目视验收用，仅在 --keel-shot 时启用。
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
            Image image = GetViewport().GetTexture().GetImage();
            string path = "user://" + file_name;
            Error error = image.SavePng(path);
            GD.Print("[Keel][shot] " + file_name + " | " + error.ToString() + " | " + ProjectSettings.GlobalizePath(path));
        }

        /// <summary>
        /// 离开场景树：确保内核被干净关闭。
        /// </summary>
        public override void _ExitTree()
        {
            Shutdown();
        }

        /// <summary>
        /// 装配——建块、造成员、登记、启动。
        /// </summary>
        private void Assemble()
        {
            _buffer = new Host_Input_Buffer();
            _pump = new Host_Frame_Pump();
            _core = new K_Core(true);
            _main_menu = new Main_Menu_State();
            _router = new Host_Command_Router(_core, Info_Lines.Length, Info_Visible_Lines);

            _core.Data.Add_Block_Int(Data_Ids.Block_Scroll_Pos, 1, "人员信息滚动位置");
            _core.Data.Add_Block_Bool(Data_Ids.Block_Window_Visible, 1, "人员信息窗口可见");
            _core.Data.Add_Block_Str(Data_Ids.Block_Test_Items, 8, "测试项目条目");

            _core.Register_Command(_router);
            _core.State_Set(_main_menu);
            _core.Start("host_demo");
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

            _item_labels = new Label[Data_Ids.Item_Slot_Count];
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
            string view = _core.Get_Frame_View();
            if (string.Equals(view, _last_view, System.StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_view = view;
            _frame_label.Text = Truncate(view, 720);
            Host_Frame_Reader reader = new Host_Frame_Reader(view);
            if (_smoke == true)
            {
                string key = "main_menu=" + reader.Has_Section("state.main_menu").ToString()
                    + " test_list=" + reader.Has_Section("state.test_list").ToString()
                    + " info=" + reader.Has_Section("modal.info").ToString()
                    + " scroll=" + reader.Get_Int("modal.info", "滚动位置").ToString();
                if (string.Equals(key, _smoke_key, System.StringComparison.Ordinal) == false)
                {
                    _smoke_key = key;
                    GD.Print("[Keel][smoke] frame=" + _pushed_frame_count.ToString() + " " + key);
                }
            }
            else if (_initial_view_printed == false && view.Length > 0)
            {
                _initial_view_printed = true;
                GD.Print("[Keel] 画面帧样例：\n" + view);
            }
            Refresh_Ui(reader);
        }

        /// <summary>
        /// 按画面帧调整控件——显隐与内容全部由串决定，宿主只做解析与编排。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        private void Refresh_Ui(Host_Frame_Reader reader)
        {
            bool main_menu = reader.Has_Section("state.main_menu");
            bool test_list = reader.Has_Section("state.test_list");
            bool info = reader.Has_Section("modal.info");

            _main_menu_panel.Visible = main_menu;
            _list_panel.Visible = test_list;
            _info_layer.Visible = info;

            if (test_list == true)
            {
                Refresh_Items(reader.Get_Int("state.test_list", "条目数"));
            }
            if (info == false)
            {
                return;
            }
            int position = reader.Get_Int("modal.info", "滚动位置");
            int visible = reader.Get_Int("modal.info", "可见行数");
            _info_label.Text = Build_Info_Text(position, visible);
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
        /// 从名单里取当前可见的一段——越界一律收敛，不抛异常。
        /// </summary>
        /// <param name="position">起始行。</param>
        /// <param name="visible">可见行数。</param>
        /// <returns>窗口正文。</returns>
        private static string Build_Info_Text(int position, int visible)
        {
            if (position < 0)
            {
                position = 0;
            }
            if (visible <= 0)
            {
                visible = Info_Visible_Lines;
            }
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            int end = position + visible;
            if (end > Info_Lines.Length)
            {
                end = Info_Lines.Length;
            }
            for (int i = position; i < end; i = i + 1)
            {
                builder.Append(Info_Lines[i]);
                builder.Append("\n");
            }
            return builder.ToString();
        }

        /// <summary>
        /// 暂存一条宿主演示指令。
        /// </summary>
        /// <param name="command_id">段内指令号。</param>
        private void Stash(long command_id)
        {
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = 1;
            slot.Op = (Data_Ids.System_Host_Demo << 16) | (int)command_id;
            slot.Arg_1 = 0;
            slot.Arg_2 = 0;
            _buffer.Stash(slot);
        }

        /// <summary>
        /// 退出按钮。
        /// </summary>
        private void On_Quit_Pressed()
        {
            Stash(Data_Ids.Cmd_Quit);
        }

        /// <summary>
        /// 测试项目列表按钮。
        /// </summary>
        private void On_Open_List_Pressed()
        {
            Stash(Data_Ids.Cmd_Open_List);
        }

        /// <summary>
        /// 开发人员信息按钮。
        /// </summary>
        private void On_Open_Info_Pressed()
        {
            Stash(Data_Ids.Cmd_Open_Info);
        }

        /// <summary>
        /// 返回主菜单按钮。
        /// </summary>
        private void On_Back_Main_Pressed()
        {
            Stash(Data_Ids.Cmd_Back_Main);
        }

        /// <summary>
        /// 关闭——先停泵、再清池、最后退进程。
        /// </summary>
        private void Shutdown()
        {
            if (_shutdown_done == true)
            {
                return;
            }
            _shutdown_done = true;
            _pump.Stop();
            _core.Dispose();
            GetTree().Quit();
        }
    }
}
