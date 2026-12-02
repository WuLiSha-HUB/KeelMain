using System.Collections.Generic;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 命令装置——把帧槽里的玩家按键翻译成数据区里的意图标志，并把全局意图反映到 View。
    /// 按分工线：装置只写数据区，不做任何世界结构变更；世界变更归各 Unit 的 Tick。
    /// </summary>
    public sealed class TG_Cats_Cmd : TG_Unit_Base, I_Cats_Unit
    {
        /// <summary>
        /// 响应的指令码——系统段 2 的四条命令。
        /// </summary>
        private readonly int[] _codes;

        /// <summary>
        /// 与指令码一一对应的处理委托。
        /// </summary>
        private readonly Unit_Command_Delegate[] _handlers;

        /// <summary>
        /// 退出意图的当前值——每帧从数据区读取，供 View 输出。
        /// </summary>
        private int _quit_requested;

        /// <summary>
        /// 构造装置并登记四条指令码。
        /// </summary>
        public TG_Cats_Cmd()
        {
            _codes = new int[7];
            _codes[0] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Quit;
            _codes[1] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Open_List;
            _codes[2] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Back_Main;
            _codes[3] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Open_Info;
            _codes[4] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Spawn;
            _codes[5] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Enter_World;
            _codes[6] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Delete_All;
            _handlers = new Unit_Command_Delegate[7];
            _handlers[0] = Handle_Quit;
            _handlers[1] = Handle_Open_List;
            _handlers[2] = Handle_Back_Main;
            _handlers[3] = Handle_Open_Info;
            _handlers[4] = Handle_Spawn;
            _handlers[5] = Handle_Enter_World;
            _handlers[6] = Handle_Delete_All;
        }
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.cats.cmd";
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
                return "TG_Cats_Cmd";
            }
        }

        /// <summary>
        /// 声明的指令码清单。
        /// </summary>
        /// <returns>四条指令码。</returns>
        public override IReadOnlyList<int> Get_Command_Codes()
        {
            return _codes;
        }

        /// <summary>
        /// 取指定指令码的处理委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        public override Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            for (int i = 0; i < _codes.Length; i = i + 1)
            {
                if (_codes[i] == op)
                {
                    return _handlers[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 每帧动作——取全局意图供 View 输出；装置自身不改世界。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            _quit_requested = span.Data.Get_Int_Read(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Quit];
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#cats.cmd\nRole:命令装置\n";
        }

        /// <summary>
        /// 画面片段——外部据此判断是否需要退出（表面层不读数据区）。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return "#cats.cmd\n阶段:Cmd\n退出请求:" + _quit_requested.ToString() + "\n";
        }

        /// <summary>
        /// 置意图标志——装置唯一的输出面。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">意图槽位。</param>
        private void Mark(Frame_Span span, int slot)
        {
            span.Data.Get_Int(TG_Data_Ids.Block_Intent_Flags)[slot] = 1;
        }

        /// <summary>
        /// 退出意图。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Quit(Frame_Span span, Frame_Slot slot)
        {
            Mark(span, TG_Data_Ids.Intent_Quit);
        }

        /// <summary>
        /// 打开列表意图。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Open_List(Frame_Span span, Frame_Slot slot)
        {
            Mark(span, TG_Data_Ids.Intent_Open_List);
        }

        /// <summary>
        /// 返回主菜单意图。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Back_Main(Frame_Span span, Frame_Slot slot)
        {
            Mark(span, TG_Data_Ids.Intent_Back_Main);
        }

        /// <summary>
        /// 打开人员信息意图。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Open_Info(Frame_Span span, Frame_Slot slot)
        {
            Mark(span, TG_Data_Ids.Intent_Open_Info);
        }
        /// <summary>
        /// 生成实体意图——装置只写数量，实体的创建由生成装置在 Tick 里发起。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽；Arg_1 为生成数量，缺省按 1。</param>
        private void Handle_Spawn(Frame_Span span, Frame_Slot slot)
        {
            int count = slot.Arg_1;
            if (count <= 0)
            {
                count = 1;
            }
            span.Data.Get_Int(TG_Data_Ids.Block_Spawn_Count)[0] = count;
        }
        /// <summary>
        /// 进入 3D 测试场景意图——装置只置请求，换态由场景态的 Tick 发起。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Enter_World(Frame_Span span, Frame_Slot slot)
        {
            span.Data.Get_Int(TG_Data_Ids.Block_World_Cmd)[TG_Data_Ids.World_Cmd_Enter] = 1;
        }
        /// <summary>
        /// 销毁全部实体意图——装置只置请求，逐个销毁由场景态的 Tick 发起。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Delete_All(Frame_Span span, Frame_Slot slot)
        {
            span.Data.Get_Int(TG_Data_Ids.Block_World_Cmd)[TG_Data_Ids.World_Cmd_Delete_All] = 1;
        }
    }
}
