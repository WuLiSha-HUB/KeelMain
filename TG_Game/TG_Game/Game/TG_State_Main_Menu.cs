using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 主菜单态——游戏启动后的首个业务态。
    /// 按分工线：读数据区意图标志 → 调内核创建下一态；自身不解析按键。
    /// </summary>
    public sealed class TG_State_Main_Menu : TG_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 内核入口——创建下一态用（注入依赖，不是演进状态）。
        /// </summary>
        private readonly I_Core _core;



        /// <summary>
        /// 构造主菜单态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public TG_State_Main_Menu(I_Core core)
        {
            _core = core;
        }
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.state.main_menu";
        /// <summary>
        /// 单元类型键。
        /// </summary>
        public override string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "state.main_menu";
            }
        }

        /// <summary>
        /// 每帧推进——消费意图标志并据此创建下一态。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            Span<int> ticks = span.Data.Get_Int(TG_Data_Ids.Block_Main_Menu_Ticks);
            ticks[0] = ticks[0] + 1;
            if (Consume(span, TG_Data_Ids.Intent_Open_List) == true)
            {
                _core.Create_State(TG_State_Test_List.Key);
                return;
            }
            if (Consume(span, TG_Data_Ids.Intent_Open_Info) == true)
            {
                _core.Create_Modal(TG_Modal_Info.Key);
            }
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.main_menu\nRole:主菜单\n";
        }

        /// <summary>
        /// 画面片段——外部据此渲染主菜单。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            ReadOnlySpan<int> ticks = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Main_Menu_Ticks);
            return "#state.main_menu\n阶段:Main_Menu\n驻留帧数:" + ticks[0].ToString() + "\n";
        }

        /// <summary>
        /// 取意图并清除——消费方负责复位，避免下一帧重复触发。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">意图槽位。</param>
        /// <returns>曾置位返回 true。</returns>
        private bool Consume(Frame_Span span, int slot)
        {
            if (span.Data.Get_Int_Read(TG_Data_Ids.Block_Intent_Flags)[slot] == 0)
            {
                return false;
            }
            span.Data.Get_Int(TG_Data_Ids.Block_Intent_Flags)[slot] = 0;
            return true;
        }
    }
}
