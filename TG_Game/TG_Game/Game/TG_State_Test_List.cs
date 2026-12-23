using System;
using System.Collections.Generic;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 测试项目列表态——与主菜单互切。
    /// 条目内容住在数据区（`Block_Test_Items`），View 只报条数；显示编排全归外部。
    /// </summary>
    public sealed class TG_State_Test_List : TG_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 内核入口——创建下一态用（注入依赖）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 数据区入口——条目统计用（注入依赖，不是演进状态）。
        /// </summary>
        private readonly I_Data_Space _data;



        /// <summary>
        /// 构造列表态。
        /// </summary>
        /// <param name="core">内核入口；数据区经 <c>core.Data</c> 自取。</param>
        public TG_State_Test_List(I_Core core)
        {
            _core = core;
            _data = core.Data;
        }
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.state.test_list";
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
                return "state.test_list";
            }
        }

        /// <summary>
        /// 每帧推进——返主菜单；换态由本态发起。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            Span<int> ticks = span.Data.Get_Int(TG_Data_Ids.Block_Test_List_Ticks);
            ticks[0] = ticks[0] + 1;
            if (span.Data.Get_Int_Read(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Back_Main] == 0)
            {
                return;
            }
            span.Data.Get_Int(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Back_Main] = 0;
            _core.Create_State(TG_State_Main_Menu.Key);
        }

        /// <summary>
        /// 声明的指令码清单——进入 3D ACT 测试态一条（系统段 2）。
        /// </summary>
        /// <returns>指令码清单。</returns>
        public override IReadOnlyList<int> Get_Command_Codes()
        {
            int[] codes = new int[1];
            codes[0] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Enter_Act;
            return codes;
        }

        /// <summary>
        /// 取指定指令码的处理委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        public override Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            if (op == ((TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Enter_Act))
            {
                return Handle_Enter_Act;
            }
            return null;
        }

        /// <summary>
        /// 进入 3D ACT 测试态——直接换态（世界变更由本态发起）。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Enter_Act(Frame_Span span, Frame_Slot slot)
        {
            _core.Create_State(TG_State_3D_Act.Key);
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.test_list\nRole:测试项目列表\n";
        }

        /// <summary>
        /// 画面片段——报驻留帧数与已填条目数。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            ReadOnlySpan<string> items = _data.Get_Str_Read(TG_Data_Ids.Block_Test_Items);
            int filled = 0;
            for (int i = 0; i < items.Length; i = i + 1)
            {
                if (string.IsNullOrEmpty(items[i]) == false)
                {
                    filled = filled + 1;
                }
            }
            ReadOnlySpan<int> ticks = _data.Get_Int_Read(TG_Data_Ids.Block_Test_List_Ticks);
            return "#state.test_list\n阶段:Test_List\n驻留帧数:" + ticks[0].ToString() + "\n条目数:" + filled.ToString() + "\n";
        }
    }
}
