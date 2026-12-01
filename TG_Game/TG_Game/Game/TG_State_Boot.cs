using Keel_Tree;

namespace TG_Game
{
    /// <summary>
    /// 启动 state——内核的起点，对应游戏侧的 main()，也是装配层唯一的落脚点。
    /// 启动阶段完成全部装配（建块 → 建装置 → 拉起首态），随后自身让位（state 只替换、不销毁）。
    /// 平台层不得直接调用创建 / 销毁——世界变更只由 Unit 的 Tick 触发。
    /// </summary>
    public sealed class TG_State_Boot : TG_Unit_Base, I_Boot_State
    {
        /// <summary>
        /// 内核入口——先有内核才能有内核，构造顺序上 boot 先于内核存在，故由门面在内核构造后回填。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 是否已装配——只装配一次。
        /// </summary>
        private bool _assembled;

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "state.boot";
            }
        }

        /// <summary>
        /// 回填内核入口——门面在内核构造完成后调用一次。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public void Set_Core(I_Core core)
        {
            _core = core;
        }

        /// <summary>
        /// 每帧推进——首帧完成装配并拉起主菜单，此后空转等待替换生效。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_assembled == true || _core == null)
            {
                return;
            }
            _assembled = true;
            // [段1] 建块——数据区先备好，后面的态与装置才有着落
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Scroll_Pos, 1, "人员信息滚动位置");
            _core.Data.Add_Block_Bool(TG_Data_Ids.Block_Window_Visible, 1, "人员信息窗口可见");
            _core.Data.Add_Block_Str(TG_Data_Ids.Block_Test_Items, TG_Data_Ids.Item_Slot_Count, "测试项目条目");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Intent_Flags, 4, "命令意图标志");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Main_Menu_Ticks, 1, "主菜单驻留帧数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Test_List_Ticks, 1, "测试列表驻留帧数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Modal_Frames, 1, "信息模态滚动帧计数");
            // [段2] 建装置——指令处理者随创建自动登记
            _core.Create(new TG_Cmd_Unit());
            // [段3] 拉起首态——自身让位
            _core.Create(new TG_State_Main_Menu(_core));
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.boot\nRole:启动起点\n";
        }

        /// <summary>
        /// 画面片段——启动态不呈现业务内容。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return "#state.boot\n阶段:Boot\n";
        }
    }
}
