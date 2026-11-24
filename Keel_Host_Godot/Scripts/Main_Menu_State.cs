using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 主菜单态——宿主演示的初始单层 state。
    /// 无内部演进状态：驻留帧数只用于证明它被独占调用，真实数据一律住数据区。
    /// </summary>
    public sealed class Main_Menu_State : I_State_Unit
    {
        /// <summary>
        /// 被 Tick 的帧数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "state.main_menu";
            }
        }

        /// <summary>
        /// 每帧推进——主菜单本身无业务逻辑。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            _ticks = _ticks + 1;
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public string Get_Unit_Info()
        {
            return "————state.main_menu——————\nRole：主菜单\n";
        }

        /// <summary>
        /// 画面片段——宿主据此渲染主菜单。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            return "————state.main_menu——————\n阶段：Main_Menu\n驻留帧数：" + _ticks.ToString() + "\n";
        }
    }
}
