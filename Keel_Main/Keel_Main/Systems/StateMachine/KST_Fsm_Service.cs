using System;
using System.Collections.Generic;

namespace Keel_Main
{
    /// <summary>
    /// 状态机服务——纯逻辑有限状态机（FSM）黑盒：按模板新建状态机实体 · 输入事件 · 读当前状态。
    /// 静态表（机器模板）住字段、装配期注入、不进快照；运行态（当前状态 / 驻留帧 / 模板序号）住数据区块。
    /// 不依赖实体服务，槽号独立（1..4096），2D / 3D 通用。
    /// </summary>
    public sealed class KST_Fsm_Service : I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "state.machine";

        /// <summary>
        /// 机器模板表——装配期注入、只读；静态配置不是演进状态，不进块。
        /// </summary>
        private readonly KST_Fsm_Machine[] _machines;

        /// <summary>
        /// 数据区入口——注入依赖（结构引用，非演进状态），首帧 Tick 或装配期显式绑定。
        /// </summary>
        private I_Data_Space? _data;

        /// <summary>
        /// 内核入口——只为出声（日志出口在 <c>I_Core.Log</c>）；未绑定时告警无处可写，功能不受影响。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造状态机服务——装配期校验机器模板表，非法即抛异常拒装。
        /// </summary>
        /// <param name="machines">机器模板表；null 即抛异常。</param>
        public KST_Fsm_Service(KST_Fsm_Machine[] machines)
        {
            if (machines == null)
            {
                throw new ArgumentNullException("machines", "机器模板表不可为 null");
            }
            Validate_Machines(machines);
            _machines = machines;
        }

        /// <summary>
        /// 本成员的块规格——装配层照此建块（内核不认识成员，块由装配侧开辟）。
        /// </summary>
        /// <returns>块规格数组。</returns>
        public static KST_Fsm_Block_Spec[] Get_Block_Spec()
        {
            KST_Fsm_Block_Spec[] specs = new KST_Fsm_Block_Spec[4];
            specs[0] = new KST_Fsm_Block_Spec(KST_Fsm_Blocks.Slot_State, false, KST_Fsm_Blocks.Slot_Capacity, "状态机槽位当前状态号");
            specs[1] = new KST_Fsm_Block_Spec(KST_Fsm_Blocks.Slot_State_Frame, false, KST_Fsm_Blocks.Slot_Capacity, "状态机槽位驻留帧计数");
            specs[2] = new KST_Fsm_Block_Spec(KST_Fsm_Blocks.Slot_Machine, false, KST_Fsm_Blocks.Slot_Capacity, "状态机槽位模板序号（下标 + 1）");
            specs[3] = new KST_Fsm_Block_Spec(KST_Fsm_Blocks.Used_Count, false, 1, "状态机活跃槽计数");
            return specs;
        }

        /// <summary>
        /// 绑定数据区入口——装配层在块开辟后调用；Tick 首帧也会兜底绑定。
        /// </summary>
        /// <param name="data">数据区入口；null 即抛异常。</param>
        public void Bind_Data(I_Data_Space data)
        {
            if (data == null)
            {
                throw new ArgumentNullException("data", "数据区入口不可为 null");
            }
            _data = data;
        }

        /// <summary>
        /// 绑定内核入口——装配层在双方创建后调用；日志出声经 <c>I_Core.Log</c>。
        /// </summary>
        /// <param name="core">内核入口；null 即抛异常。</param>
        public void Bind_Core(I_Core core)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            _core = core;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "KST_Fsm_Service";
            }
        }

        /// <summary>
        /// 实例号——创建后不变。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——创建后不变。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径调用；重复写入即拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0 || _type_id != 0)
            {
                return;
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本单元响应的指令码清单——状态机服务不接受指令，全部动作走公开方法。
        /// </summary>
        /// <returns>空清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——状态机服务无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧 Tick——对每个活跃槽（槽号升序）驻留帧加一，达超时帧数即迁超时去向并清零驻留帧；槽内状态或模板序号不属于本模板即出声（运行态不一致）。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            if (_data == null)
            {
                _data = span.Data;
            }
            I_Data_Space data = _data;
            Span<int> states = data.Get_Int(KST_Fsm_Blocks.Slot_State);
            Span<int> frames = data.Get_Int(KST_Fsm_Blocks.Slot_State_Frame);
            ReadOnlySpan<int> machines = data.Get_Int_Read(KST_Fsm_Blocks.Slot_Machine);
            for (int i = 0; i < states.Length; i = i + 1)
            {
                int state_id = states[i];
                if (state_id == 0)
                {
                    continue;
                }
                int frame = frames[i] + 1;
                frames[i] = frame;
                int machine_index = machines[i] - 1;
                if (machine_index < 0 || machine_index >= _machines.Length)
                {
                    Write_Log(Log_Levels.Log_Level_Warn, "状态机槽模板序号非法 ｜ slot=" + (i + 1).ToString() + " ｜ machine=" + machines[i].ToString());
                    continue;
                }
                KST_Fsm_State_Def def = Find_State(_machines[machine_index], state_id);
                if (def.State_Id == 0)
                {
                    Write_Log(Log_Levels.Log_Level_Warn, "状态不存在 ｜ slot=" + (i + 1).ToString() + " ｜ state=" + state_id.ToString() + " ｜ machine=" + _machines[machine_index].Machine_Key);
                    continue;
                }
                if (def.Duration_Frames != 0 && def.Timeout_State != 0 && frame >= def.Duration_Frames)
                {
                    states[i] = def.Timeout_State;
                    frames[i] = 0;
                }
            }
        }

        /// <summary>
        /// 单元信息串——状态机服务不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——对外表现由消费方承担，服务保持内敛，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>按模板新建状态机实体——取最小空闲槽号，写入初始态与模板序号，活跃数加一。</summary>
        /// <param name="machine_key">机器模板键。</param>
        /// <param name="slot">新槽号；失败为 0。</param>
        /// <returns>创建结果。</returns>
        public KST_Fsm_Create_Result Create_Fsm(string machine_key, out int slot)
        {
            slot = 0;
            if (string.IsNullOrEmpty(machine_key) == true)
            {
                throw new ArgumentNullException("machine_key", "机器键不可为空");
            }
            I_Data_Space data = Require_Data();
            int index = Find_Machine(machine_key);
            if (index < 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "创建被拒 ｜ 原因=机器键未登记 ｜ key=" + machine_key);
                return KST_Fsm_Create_Result.Create_Key_Not_Found;
            }
            Span<int> states = data.Get_Int(KST_Fsm_Blocks.Slot_State);
            int slot_id = Find_Free_Slot(states);
            if (slot_id == 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "创建被拒 ｜ 原因=槽池已满 ｜ key=" + machine_key);
                return KST_Fsm_Create_Result.Create_Slot_Full;
            }
            Span<int> frames = data.Get_Int(KST_Fsm_Blocks.Slot_State_Frame);
            Span<int> machines = data.Get_Int(KST_Fsm_Blocks.Slot_Machine);
            int i = slot_id - 1;
            states[i] = _machines[index].Init_State;
            frames[i] = 0;
            machines[i] = index + 1;
            Span<int> used = data.Get_Int(KST_Fsm_Blocks.Used_Count);
            used[0] = used[0] + 1;
            slot = slot_id;
            return KST_Fsm_Create_Result.Create_OK;
        }

        /// <summary>销毁状态机实体——清槽（状态 / 驻留帧 / 模板序号归零），活跃数减一。</summary>
        /// <param name="slot">状态机槽号。</param>
        /// <returns>销毁结果。</returns>
        public KST_Fsm_Destroy_Result Destroy_Fsm(int slot)
        {
            if (slot < 1 || slot > KST_Fsm_Blocks.Slot_Capacity)
            {
                return KST_Fsm_Destroy_Result.Destroy_Not_Found;
            }
            I_Data_Space data = Require_Data();
            Span<int> states = data.Get_Int(KST_Fsm_Blocks.Slot_State);
            int index = slot - 1;
            if (states[index] == 0)
            {
                return KST_Fsm_Destroy_Result.Destroy_Not_Found;
            }
            Span<int> frames = data.Get_Int(KST_Fsm_Blocks.Slot_State_Frame);
            Span<int> machines = data.Get_Int(KST_Fsm_Blocks.Slot_Machine);
            states[index] = 0;
            frames[index] = 0;
            machines[index] = 0;
            Span<int> used = data.Get_Int(KST_Fsm_Blocks.Used_Count);
            if (used[0] > 0)
            {
                used[0] = used[0] - 1;
            }
            return KST_Fsm_Destroy_Result.Destroy_OK;
        }

        /// <summary>输入事件——按「当前态 + 事件键」查转移表（先精确、后任意态通配），命中即迁并清零驻留帧；未命中即状态不变（默认行为，不出声）。</summary>
        /// <param name="slot">状态机槽号。</param>
        /// <param name="event_key">事件键。</param>
        /// <returns>事件输入结果。</returns>
        public KST_Fsm_Event_Result Send_Event(int slot, string event_key)
        {
            if (string.IsNullOrEmpty(event_key) == true)
            {
                throw new ArgumentNullException("event_key", "事件键不可为空");
            }
            if (slot < 1 || slot > KST_Fsm_Blocks.Slot_Capacity)
            {
                return KST_Fsm_Event_Result.Event_Slot_Empty;
            }
            I_Data_Space data = Require_Data();
            Span<int> states = data.Get_Int(KST_Fsm_Blocks.Slot_State);
            int index = slot - 1;
            int state_id = states[index];
            if (state_id == 0)
            {
                return KST_Fsm_Event_Result.Event_Slot_Empty;
            }
            ReadOnlySpan<int> machines = data.Get_Int_Read(KST_Fsm_Blocks.Slot_Machine);
            int machine_index = machines[index] - 1;
            if (machine_index < 0 || machine_index >= _machines.Length)
            {
                return KST_Fsm_Event_Result.Event_No_Match;
            }
            int to_state = Find_Edge_Target(_machines[machine_index], state_id, event_key);
            if (to_state == 0)
            {
                return KST_Fsm_Event_Result.Event_No_Match;
            }
            states[index] = to_state;
            Span<int> frames = data.Get_Int(KST_Fsm_Blocks.Slot_State_Frame);
            frames[index] = 0;
            return KST_Fsm_Event_Result.Event_Accepted;
        }

        /// <summary>
        /// 读当前状态号——越界或空槽返回 0。
        /// </summary>
        /// <param name="slot">状态机槽号。</param>
        /// <returns>当前状态号；空槽返回 0。</returns>
        public int Get_State(int slot)
        {
            if (slot < 1 || slot > KST_Fsm_Blocks.Slot_Capacity)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> states = data.Get_Int_Read(KST_Fsm_Blocks.Slot_State);
            return states[slot - 1];
        }

        /// <summary>
        /// 读驻留帧计数——越界或空槽返回 0。
        /// </summary>
        /// <param name="slot">状态机槽号。</param>
        /// <returns>驻留帧计数；空槽返回 0。</returns>
        public int Get_State_Frame(int slot)
        {
            if (slot < 1 || slot > KST_Fsm_Blocks.Slot_Capacity)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> states = data.Get_Int_Read(KST_Fsm_Blocks.Slot_State);
            if (states[slot - 1] == 0)
            {
                return 0;
            }
            ReadOnlySpan<int> frames = data.Get_Int_Read(KST_Fsm_Blocks.Slot_State_Frame);
            return frames[slot - 1];
        }

        /// <summary>
        /// 该槽号当前是否有活跃状态机。
        /// </summary>
        /// <param name="slot">状态机槽号。</param>
        /// <returns>活跃返回 true。</returns>
        public bool Has_Fsm(int slot)
        {
            if (slot < 1 || slot > KST_Fsm_Blocks.Slot_Capacity)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> states = data.Get_Int_Read(KST_Fsm_Blocks.Slot_State);
            return states[slot - 1] != 0;
        }

        /// <summary>
        /// 当前活跃状态机数。
        /// </summary>
        /// <returns>活跃数。</returns>
        public int Get_Fsm_Count()
        {
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> used = data.Get_Int_Read(KST_Fsm_Blocks.Used_Count);
            return used[0];
        }

        /// <summary>
        /// 写一条日志——内核入口未绑定时无处可写，静默丢弃（功能不受影响，装配期已强制绑定）。
        /// </summary>
        /// <param name="level">日志等级。</param>
        /// <param name="context">日志内容。</param>
        private void Write_Log(int level, string context)
        {
            if (_core == null)
            {
                return;
            }
            _core.Log.Log_Write(level, "state.machine", context);
        }

        /// <summary>
        /// 取数据区入口——未绑定时视为编码错误，直接抛异常。
        /// </summary>
        /// <returns>数据区入口。</returns>
        private I_Data_Space Require_Data()
        {
            if (_data == null)
            {
                throw new InvalidOperationException("状态机服务尚未绑定数据区 ｜ 装配层须在建块后调用 Bind_Data，或等首帧 Tick");
            }
            return _data;
        }

        /// <summary>
        /// 取最小空闲槽号——按槽位状态扫描（<c>0</c> 表示空槽），确定性取最小号。
        /// </summary>
        /// <param name="states">槽位状态块。</param>
        /// <returns>槽号；无空闲返回 <c>0</c>。</returns>
        private static int Find_Free_Slot(ReadOnlySpan<int> states)
        {
            for (int i = 0; i < states.Length; i = i + 1)
            {
                if (states[i] == 0)
                {
                    return i + 1;
                }
            }
            return 0;
        }

        /// <summary>
        /// 查机器模板序号——按机器键线性比对，未命中返回 -1。
        /// </summary>
        /// <param name="machine_key">机器键。</param>
        /// <returns>模板表下标；未命中 -1。</returns>
        private int Find_Machine(string machine_key)
        {
            for (int i = 0; i < _machines.Length; i = i + 1)
            {
                if (string.Equals(_machines[i].Machine_Key, machine_key, StringComparison.Ordinal) == true)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 查状态定义——按状态号线性比对，未命中返回默认值（<c>State_Id == 0</c>）。
        /// </summary>
        /// <param name="machine">机器模板。</param>
        /// <param name="state_id">状态号。</param>
        /// <returns>状态定义；未命中为默认值。</returns>
        private static KST_Fsm_State_Def Find_State(KST_Fsm_Machine machine, int state_id)
        {
            for (int i = 0; i < machine.State_Defs.Length; i = i + 1)
            {
                if (machine.State_Defs[i].State_Id == state_id)
                {
                    return machine.State_Defs[i];
                }
            }
            return default(KST_Fsm_State_Def);
        }

        /// <summary>
        /// 查转移去向——先精确匹配「当前态 + 事件键」，未命中再查「任意态 + 事件键」通配。
        /// </summary>
        /// <param name="machine">机器模板。</param>
        /// <param name="state_id">当前状态号。</param>
        /// <param name="event_key">事件键。</param>
        /// <returns>去向状态号；未命中返回 0。</returns>
        private static int Find_Edge_Target(KST_Fsm_Machine machine, int state_id, string event_key)
        {
            for (int i = 0; i < machine.Edge_Defs.Length; i = i + 1)
            {
                KST_Fsm_Edge_Def edge = machine.Edge_Defs[i];
                if (edge.From_State == state_id && string.Equals(edge.Event_Key, event_key, StringComparison.Ordinal) == true)
                {
                    return edge.To_State;
                }
            }
            for (int i = 0; i < machine.Edge_Defs.Length; i = i + 1)
            {
                KST_Fsm_Edge_Def edge = machine.Edge_Defs[i];
                if (edge.From_State == 0 && string.Equals(edge.Event_Key, event_key, StringComparison.Ordinal) == true)
                {
                    return edge.To_State;
                }
            }
            return 0;
        }

        /// <summary>
        /// 装配期校验——机器键重复 / 状态重号 / 初始态不存在 / 超时去向不存在 / 转移指向不存在的状态 / 重复 (From_State, Event_Key)，一律抛异常拒装。
        /// </summary>
        /// <param name="machines">机器模板表。</param>
        private static void Validate_Machines(KST_Fsm_Machine[] machines)
        {
            for (int i = 0; i < machines.Length; i = i + 1)
            {
                KST_Fsm_Machine machine = machines[i];
                if (machine == null)
                {
                    throw new ArgumentException("机器模板不可为 null ｜ index=" + i.ToString(), "machines");
                }
                for (int j = 0; j < i; j = j + 1)
                {
                    if (string.Equals(machines[j].Machine_Key, machine.Machine_Key, StringComparison.Ordinal) == true)
                    {
                        throw new ArgumentException("机器键重复 ｜ key=" + machine.Machine_Key, "machines");
                    }
                }
                for (int a = 0; a < machine.State_Defs.Length; a = a + 1)
                {
                    for (int b = 0; b < a; b = b + 1)
                    {
                        if (machine.State_Defs[a].State_Id == machine.State_Defs[b].State_Id)
                        {
                            throw new ArgumentException("状态号重复 ｜ key=" + machine.Machine_Key + " ｜ state=" + machine.State_Defs[a].State_Id.ToString(), "machines");
                        }
                    }
                }
                if (Find_State(machine, machine.Init_State).State_Id == 0)
                {
                    throw new ArgumentException("初始态不存在 ｜ key=" + machine.Machine_Key + " ｜ state=" + machine.Init_State.ToString(), "machines");
                }
                for (int a = 0; a < machine.State_Defs.Length; a = a + 1)
                {
                    int timeout = machine.State_Defs[a].Timeout_State;
                    if (timeout != 0 && Find_State(machine, timeout).State_Id == 0)
                    {
                        throw new ArgumentException("超时去向不存在 ｜ key=" + machine.Machine_Key + " ｜ state=" + machine.State_Defs[a].State_Id.ToString() + " ｜ timeout=" + timeout.ToString(), "machines");
                    }
                }
                for (int a = 0; a < machine.Edge_Defs.Length; a = a + 1)
                {
                    KST_Fsm_Edge_Def edge = machine.Edge_Defs[a];
                    if (Find_State(machine, edge.To_State).State_Id == 0)
                    {
                        throw new ArgumentException("转移去向不存在 ｜ key=" + machine.Machine_Key + " ｜ to=" + edge.To_State.ToString(), "machines");
                    }
                    if (edge.From_State != 0 && Find_State(machine, edge.From_State).State_Id == 0)
                    {
                        throw new ArgumentException("转移来源不存在 ｜ key=" + machine.Machine_Key + " ｜ from=" + edge.From_State.ToString(), "machines");
                    }
                    for (int b = 0; b < a; b = b + 1)
                    {
                        if (machine.Edge_Defs[b].From_State == edge.From_State && string.Equals(machine.Edge_Defs[b].Event_Key, edge.Event_Key, StringComparison.Ordinal) == true)
                        {
                            throw new ArgumentException("转移重复 ｜ key=" + machine.Machine_Key + " ｜ from=" + edge.From_State.ToString() + " ｜ event=" + edge.Event_Key, "machines");
                        }
                    }
                }
            }
        }
    }
}
