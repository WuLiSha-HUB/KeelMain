using System;
using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 开发人员信息模态——滚动展示项目详细，滚到底自行销毁。
    /// 滚动位置住数据区；窗口可见标志与滚动位置在自毁前复位，下次打开从头开始。
    /// </summary>
    public sealed class GTS_Modal_Info : GTS_Unit_Base, I_Modal_Unit
    {
        /// <summary>
        /// 每多少帧推进一行——12 行名单 / 窗口 4 行 / 上限 8 步，8 × 39 帧 ≈ 5 秒滚完全程。
        /// </summary>
        private const int Frames_Per_Line = 39;

        /// <summary>
        /// 内核入口——自毁时按实例号销毁自身（注入依赖）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 名单总行数（注入配置，不是演进状态）。
        /// </summary>
        private readonly int _total_lines;

        /// <summary>
        /// 窗口可见行数（注入配置）。
        /// </summary>
        private readonly int _visible_lines;

        /// <summary>
        /// 帧计数——控制滚动速度。
        /// </summary>
        private int _frames;

        /// <summary>
        /// 构造信息模态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="total_lines">名单总行数。</param>
        /// <param name="visible_lines">窗口可见行数。</param>
        public GTS_Modal_Info(I_Core core, int total_lines, int visible_lines)
        {
            _core = core;
            _total_lines = total_lines;
            _visible_lines = visible_lines;
            _frames = 0;
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "modal.info";
            }
        }

        /// <summary>
        /// 每帧推进滚动——到底即置不可见、归零并请求销毁自身。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            Span<bool> visible = span.Data.Get_Bool(Data_Ids.Block_Window_Visible);
            Span<int> position = span.Data.Get_Int(Data_Ids.Block_Scroll_Pos);
            visible[0] = true;

            _frames = _frames + 1;
            if (_frames < Frames_Per_Line)
            {
                return;
            }
            _frames = 0;

            int max_position = _total_lines - _visible_lines;
            if (max_position < 0)
            {
                max_position = 0;
            }
            position[0] = position[0] + 1;
            if (position[0] < max_position)
            {
                return;
            }
            // [段1] 滚到底——复位并请求销毁自身（帧末生效，下一帧不再 Tick）
            position[0] = 0;
            visible[0] = false;
            _core.Destroy(Unit_ID);
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#modal.info\nRole:开发人员信息\n";
        }

        /// <summary>
        /// 画面片段——宿主据此渲染滚动窗口。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            int position = _core.Data.Get_Int_Read(Data_Ids.Block_Scroll_Pos)[0];
            return "#modal.info\n滚动位置:" + position.ToString()
                + "\n可见行数:" + _visible_lines.ToString()
                + "\n总行数:" + _total_lines.ToString() + "\n";
        }
    }
}
