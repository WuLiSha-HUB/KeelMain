using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 启动 state——内核的起点，对应游戏侧的 main()。
    /// 首帧拉起真正的主菜单态后自身让位（state 只替换、不销毁）。
    /// </summary>
    public sealed class GTS_State_Boot : GTS_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 内核入口——先有内核才能有内核，构造顺序上 boot 先于内核存在，故由装配层在内核构造后回填。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 是否已让位——只拉起一次主菜单。
        /// </summary>
        private bool _handed_over;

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
        /// 回填内核入口——装配层在内核构造完成后调用一次。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public void Set_Core(I_Core core)
        {
            _core = core;
        }

        /// <summary>
        /// 每帧推进——首帧拉起主菜单，此后空转等待替换生效。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_handed_over == true || _core == null)
            {
                return;
            }
            _handed_over = true;
            _core.Create(new GTS_State_Main_Menu(_core));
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
