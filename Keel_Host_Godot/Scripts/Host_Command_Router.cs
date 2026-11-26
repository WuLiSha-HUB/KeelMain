using System.Diagnostics;
using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 宿主演示的命令路由——系统段 2 的全部指令由它接收，段内按指令号自行解析。
    /// 段内动作只调内核控制面（态切换 / 压栈），具体业务留在各成员自己的 Tick。
    /// </summary>
    public sealed class Host_Command_Router : I_Command_Handler
    {
        /// <summary>
        /// 内核控制面入口——注入依赖。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 人员信息名单总行数（注入配置）。
        /// </summary>
        private readonly int _info_total_lines;

        /// <summary>
        /// 人员信息窗口可见行数（注入配置）。
        /// </summary>
        private readonly int _info_visible_lines;

        /// <summary>
        /// 是否已请求退出——宿主读到即停泵并关闭内核。
        /// </summary>
        private bool _quit_requested;

        /// <summary>
        /// 已收到的指令条数——宿主观测用。
        /// </summary>
        private int _command_count;

        /// <summary>
        /// 构造命令路由。
        /// </summary>
        /// <param name="core">内核控制面入口。</param>
        /// <param name="info_total_lines">人员信息名单总行数。</param>
        /// <param name="info_visible_lines">人员信息窗口可见行数。</param>
        public Host_Command_Router(I_Core core, int info_total_lines, int info_visible_lines)
        {
            _core = core;
            _info_total_lines = info_total_lines;
            _info_visible_lines = info_visible_lines;
        }

        /// <summary>
        /// 负责的系统段。
        /// </summary>
        public int System_Id
        {
            get
            {
                return Data_Ids.System_Host_Demo;
            }
        }

        /// <summary>
        /// 是否已请求退出。
        /// </summary>
        public bool Quit_Requested
        {
            get
            {
                return _quit_requested;
            }
        }

        /// <summary>
        /// 已收到的指令条数。
        /// </summary>
        public int Command_Count
        {
            get
            {
                return _command_count;
            }
        }

        /// <summary>
        /// 处理一条宿主演示指令。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">本槽。</param>
        public void Handle_Command(Frame_Span span, Frame_Slot slot)
        {
            _command_count = _command_count + 1;
            int command_id = slot.Op & 0xFFFF;
            if (command_id == Data_Ids.Cmd_Quit)
            {
                _quit_requested = true;
                return;
            }
            if (command_id == Data_Ids.Cmd_Open_List)
            {
                _core.State_Set(new Test_List_State(_core.Data));
                return;
            }
            if (command_id == Data_Ids.Cmd_Back_Main)
            {
                // 返回主菜单走「新建实例」——复原 = New 对象 → 直接 Tick
                _core.State_Set(new Main_Menu_State());
                return;
            }
            if (command_id == Data_Ids.Cmd_Open_Info)
            {
                _core.Modal_Push(new Info_Modal(_core, _info_total_lines, _info_visible_lines));
                return;
            }
            Trace.TraceWarning("Host_Command_Router ｜ 未知指令 ｜ frame=" + span.Frame_Index.ToString() + " ｜ command=" + command_id.ToString());
        }
    }
}
