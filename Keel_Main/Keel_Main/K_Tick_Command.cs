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
        /// 帧结构固定槽数——超出 Slot_Count 的槽不读取。
        /// </summary>
        private const int Max_Slot_Count = 3;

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
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "系统段重复登记 | system=" + handler.System_Id.ToString());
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
            if (slot_count > Max_Slot_Count)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "槽数越界，超出部分不派发 | frame=" + span.Frame_Index.ToString() + " | slot_count=" + slot_count.ToString());
                slot_count = Max_Slot_Count;
            }
            // [段2] 按槽序逐槽派发
            for (int i = 0; i < slot_count; i = i + 1)
            {
                Dispatch_Slot(span, Pick_Slot(row, i));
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
            // [段2] 按 Op 高位查处理者
            int system_id = slot.Op >> 16;
            I_Command_Handler? handler;
            bool found;
            lock (_lock)
            {
                found = _handlers.TryGetValue(system_id, out handler);
            }
            if (found == false || handler == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "未登记的系统段 | frame=" + span.Frame_Index.ToString() + " | op=" + slot.Op.ToString() + " | system=" + system_id.ToString());
                return;
            }
            // [段3] 单槽调用——异常只废掉本槽，同帧其余槽照常派发
            try
            {
                handler.Handle_Command(span, slot);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "K_Tick_Command", "命令处理异常 | frame=" + span.Frame_Index.ToString() + " | op=" + slot.Op.ToString() + " | " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>
        /// 按序号取槽——Frame_Row 是定长结构体，无索引器。
        /// </summary>
        /// <param name="row">本帧指令集。</param>
        /// <param name="index">槽序（0..2）。</param>
        /// <returns>对应槽。</returns>
        private static Frame_Slot Pick_Slot(Frame_Row row, int index)
        {
            if (index == 0)
            {
                return row.Slot_0;
            }
            if (index == 1)
            {
                return row.Slot_1;
            }
            return row.Slot_2;
        }
    }
}
