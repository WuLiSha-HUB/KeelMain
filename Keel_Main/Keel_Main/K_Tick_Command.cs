using System;
using System.Collections.Generic;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 指令注册表——指令码到单元的登记，以及帧内 Dispatch 阶段按槽序派发。
    /// 键是指令码（Op 两级编码合成的一个 int），不是系统段：同段不同码可以各归各的单元。
    /// 表内容由内核在「生效单元集合」变化时整体重建——注册与实例生命周期同源。
    /// </summary>
    internal sealed class K_Tick_Command
    {
        /// <summary>
        /// 指令码到单元的登记表。
        /// </summary>
        private readonly Dictionary<int, I_Tick_Unit> _owners;

        /// <summary>
        /// 登记表访问锁——重建在帧末、派发在核线程，两侧互斥。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 统一出声出口——内核注入。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 构造空注册表。
        /// </summary>
        /// <param name="log">统一出声出口。</param>
        public K_Tick_Command(I_Log log)
        {
            _owners = new Dictionary<int, I_Tick_Unit>();
            _lock = new object();
            _log = log;
        }

        /// <summary>
        /// 预检一批指令码是否与在册单元冲突——创建前调用，冲突即拒绝创建。
        /// </summary>
        /// <param name="codes">待登记的指令码清单。</param>
        /// <returns>存在冲突返回 true。</returns>
        public bool Would_Conflict(IReadOnlyList<int> codes)
        {
            lock (_lock)
            {
                for (int i = 0; i < codes.Count; i = i + 1)
                {
                    if (_owners.ContainsKey(codes[i]) == true)
                    {
                        return true;
                    }
                    for (int j = 0; j < i; j = j + 1)
                    {
                        if (codes[j] == codes[i])
                        {
                            return true;
                        }
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// 整体重建注册表——按生效单元集合重算全部指令码归属。
        /// 同码冲突出声后保留先到者（创建路径已预检，此处是兜底）。
        /// </summary>
        /// <param name="units">当前生效的单元集合。</param>
        public void Rebuild(IReadOnlyList<I_Tick_Unit> units)
        {
            lock (_lock)
            {
                _owners.Clear();
                for (int i = 0; i < units.Count; i = i + 1)
                {
                    I_Tick_Unit unit = units[i];
                    IReadOnlyList<int> codes = unit.Get_Command_Codes();
                    for (int j = 0; j < codes.Count; j = j + 1)
                    {
                        int code = codes[j];
                        if (_owners.ContainsKey(code) == true)
                        {
                            _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "指令码冲突 ｜ op=" + Format_Op(code) + " ｜ unit=" + unit.Unit_Name);
                            continue;
                        }
                        _owners.Add(code, unit);
                    }
                }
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
        /// 派发单个槽——空槽静默跳过，未登记指令码与处理异常各自出声后跳过本槽。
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
            // [段2] 记录玩家来源指令——Owner >= 0 即来源为玩家
            if (slot.Owner >= 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Info, "K_Tick_Command", "玩家指令 ｜ frame=" + span.Frame_Index.ToString() + " ｜ owner=" + slot.Owner.ToString() + " ｜ op=" + Format_Op(slot.Op));
            }
            // [段3] 按指令码查归属单元
            I_Tick_Unit? owner;
            lock (_lock)
            {
                bool found = _owners.TryGetValue(slot.Op, out owner);
                if (found == false)
                {
                    owner = null;
                }
            }
            if (owner == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "未登记的指令码 ｜ frame=" + span.Frame_Index.ToString() + " ｜ op=" + Format_Op(slot.Op));
                return;
            }
            // [段4] 取该单元的委托——未实现该码即出声跳过
            Unit_Command_Delegate? handler = owner.Get_Command_Delegate(slot.Op);
            if (handler == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Tick_Command", "单元未提供该指令码的委托 ｜ frame=" + span.Frame_Index.ToString() + " ｜ op=" + Format_Op(slot.Op) + " ｜ unit=" + owner.Unit_Name);
                return;
            }
            // [段5] 单槽调用——异常只废掉本槽，同帧其余槽照常派发
            try
            {
                handler(span, slot);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "K_Tick_Command", "指令处理异常 ｜ frame=" + span.Frame_Index.ToString() + " ｜ op=" + Format_Op(slot.Op) + " ｜ unit=" + owner.Unit_Name + " ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        /// <summary>
        /// 取注册表快照——按指令码升序，供观测输出对账。
        /// 取表本身的事实归属，不从各单元的声明码重算。
        /// </summary>
        /// <returns>指令码到单元的快照列表；指令码升序。</returns>
        public List<KeyValuePair<int, I_Tick_Unit>> Get_Entries()
        {
            List<KeyValuePair<int, I_Tick_Unit>> entries = new List<KeyValuePair<int, I_Tick_Unit>>();
            lock (_lock)
            {
                List<int> ops = new List<int>(_owners.Keys);
                ops.Sort();
                for (int i = 0; i < ops.Count; i = i + 1)
                {
                    entries.Add(new KeyValuePair<int, I_Tick_Unit>(ops[i], _owners[ops[i]]));
                }
            }
            return entries;
        }
        /// <summary>
        /// 指令码的规范文本——十六进制八位零填充（如 0x00010001），日志与观测输出共用。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>规范文本。</returns>
        public static string Format_Op(int op)
        {
            return "0x" + op.ToString("X8");
        }
    }
}
