using System;
using System.Collections.Generic;
using System.Diagnostics;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 指令派发表——系统段到处理者的登记，以及帧内 Dispatch 阶段按槽序派发。
    /// 登记只允许发生在装配期（由 K_Core 把关）；逐帧派发在核线程执行。
    /// </summary>
    internal sealed class K_Tick_Command
    {

        /// <summary>
        /// 系统段到处理者的登记表。
        /// </summary>
        private readonly Dictionary<int, I_Command_Handler> _handlers;

        /// <summary>
        /// 登记表访问锁——登记在装配期、派发在核线程，两侧互斥。
        /// </summary>
        private readonly object _lock;
        /// <summary>
        /// 统一出声出口——内核注入。
        /// </summary>
        private I_Log _log;

        /// <summary>
        /// 构造空派发表。
        /// </summary>
        /// <param name="log">统一出声出口。</param>
        public K_Tick_Command(I_Log log)
        {
            _handlers = new Dictionary<int, I_Command_Handler>();
            _lock = new object();
            _log = log;
        }

        /// <summary>
        /// 登记一个处理者——同一系统段只允许一个；重复即拒绝并出声。
        /// </summary>
        /// <param name="handler">命令处理者。</param>
        /// <returns>登记成功返回 true；系统段已被占用返回 false。</returns>
        public bool Add(I_Command_Handler handler)
        {
            lock (_lock)
            {
                if (_handlers.ContainsKey(handler.System_Id) == true)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "系统段重复登记 ｜ system=" + handler.System_Id.ToString());
                    return false;
                }
                _handlers.Add(handler.System_Id, handler);
                return true;
            }
        }

        /// <summary>
        /// 派发本帧全部指令——按槽序 0..Slot_Count-1，逐槽单点隔离。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Dispatch(Frame_Span span)
        {
            // [段1] 取有效槽数——空帧直接返回
            Frame_Row row = span.Row;
            int slot_count = row.Slot_Count;
            if (slot_count <= 0)
            {
                return;
            }
            if (slot_count > Frame_Row.Slot_Max)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "槽数越界，超出部分不派发 ｜ frame=" + span.Frame_Index.ToString() + " ｜ slot_count=" + slot_count.ToString());
                slot_count = Frame_Row.Slot_Max;
            }
            // [段2] 按槽序逐槽派发——槽区是内联数组，按索引直取
            for (int i = 0; i < slot_count; i = i + 1)
            {
                Dispatch_Slot(span, row.Slots[i]);
            }
        }

        /// <summary>
        /// 派发单个槽——空槽静默跳过，未注册系统段与处理异常各自出声后跳过本槽。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">待派发的槽。</param>
        private void Dispatch_Slot(Frame_Span span, Frame_Slot slot)
        {
            // [段1] 空槽哨兵——Op 为 0 表示本槽无指令
            if (slot.Op == 0)
            {
                return;
            }
            // [段2] 解 Op——高 16 位系统段、低 16 位段内指令号
            int system_id = slot.Op >> 16;
            int command_id = slot.Op & 0xFFFF;
            // [段3] 记录玩家来源指令——Owner >= 0 即来源为玩家
            if (slot.Owner >= 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Info, "K_Tick_Command", "玩家指令 ｜ frame=" + span.Frame_Index.ToString() + " ｜ owner=" + slot.Owner.ToString() + " ｜ system=" + system_id.ToString() + " ｜ cmd=" + command_id.ToString());
            }
            // [段4] 按系统段查处理者
            I_Command_Handler? handler;
            bool found;
            lock (_lock)
            {
                found = _handlers.TryGetValue(system_id, out handler);
            }
            if (found == false || handler == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "未登记的系统段 ｜ frame=" + span.Frame_Index.ToString() + " ｜ op=" + slot.Op.ToString() + " ｜ system=" + system_id.ToString());
                return;
            }
            // [段5] 单槽调用——异常只废掉本槽，同帧其余槽照常派发
            try
            {
                handler.Handle_Command(span, slot);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "K_Tick_Command", "命令处理异常 ｜ frame=" + span.Frame_Index.ToString() + " ｜ op=" + slot.Op.ToString() + " ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }
}
