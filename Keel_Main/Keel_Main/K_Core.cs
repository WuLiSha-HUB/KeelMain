using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using Keel_Runtime;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 内核实现——启停 / 帧注入 / 逐帧调度 cats / 状态查询。
    /// 内核自调度：池内有帧就执行，无帧就等待；不持有时间源、暂停标志与倍速系数。
    /// </summary>
    public sealed class K_Core : I_Core
    {
        /// <summary>
        /// 逻辑固定步长（毫秒）——纯逻辑坐标，不读真实时钟。
        /// </summary>
        private const int Step_Ms_Value = 16;

        /// <summary>
        /// 内存保留上限（帧数）——已执行帧数超上限即回收最旧的一批。
        /// 上限 1000 帧 ≈ 156 KB（实测 156 B/帧）；回收后内存长度在 600–1000 之间浮动。
        /// </summary>
        private const int Pool_Watermark_Value = 1000;

        /// <summary>
        /// 单次回收帧数——触发回收时一次移出内存并交落盘的帧数。
        /// </summary>
        private const int Pool_Reclaim_Count_Value = 400;

        /// <summary>
        /// 快照 `#Units` 段的状态类键。
        /// </summary>
        private const string Unit_Category_State = "State";

        /// <summary>
        /// 快照 `#Units` 段的模态类键。
        /// </summary>
        private const string Unit_Category_Modal = "Modal";

        /// <summary>
        /// 快照 `#Units` 段的 cats 类键。
        /// </summary>
        private const string Unit_Category_Cats = "Cats";

        /// <summary>
        /// 快照 `#Units` 段的 dogs 类键。
        /// </summary>
        private const string Unit_Category_Dogs = "Dogs";

        /// <summary>
        /// 空种子映射值——内核不自造随机、不读时钟。
        /// </summary>
        private const string Unset_Seed = "unset";
        /// <summary>
        /// 退出宽限期（毫秒）——接入开时，内核排空后保留通道与实例卡等待这段时间，给 console 一个拉取窗口。
        /// </summary>
        private const int Shutdown_Grace_Ms = 2000;

        /// <summary>
        /// 池 / 状态 / 统计字段的互斥锁。
        /// </summary>
        private readonly object _pool_lock;

        /// <summary>
        /// 帧池——由外围系统追加；已写入条目不可改，已执行帧超上限即回收（帧号与容器下标脱钩）。
        /// 池内帧号区间 = [_pool_first, _pool_first + Count - 1]。
        /// </summary>
        private readonly List<Frame_Row> _frame_pool;

        /// <summary>
        /// 内核线程唤醒信号。
        /// </summary>
        private readonly AutoResetEvent _wake;

        /// <summary>
        /// 数据区。
        /// </summary>
        private readonly Data_Space _data;

        /// <summary>
        /// 随机源——状态住在数据区的随机源状态块里，对象自身无状态。
        /// </summary>
        private readonly Random_Source _random;

        /// <summary>
        /// cats 表。
        /// </summary>
        private readonly K_Tick_Cats _cats;

        /// <summary>
        /// dogs 表。
        /// </summary>
        private readonly K_Tick_Dogs _dogs;

        /// <summary>
        /// state 表——单值当前态。
        /// </summary>
        private readonly K_Tick_State _state_table;

        /// <summary>
        /// modal 栈。
        /// </summary>
        private readonly K_Tick_Modal _modal;

        /// <summary>
        /// 指令派发表。
        /// </summary>
        private readonly K_Tick_Command _commands;

        /// <summary>
        /// 内核探针账本——系统层探针指令的落账处。
        /// </summary>
        private readonly K_Probe_Log _probe;

        /// <summary>
        /// 内核自己的 cats 服务单元——系统层探针指令的处理者，启动阶段自建。
        /// </summary>
        private readonly K_Cats_Core_Service _core_service;

        /// <summary>
        /// 下一个待分配的实例号——全局单调递增，四类共用；住内核实例内（非静态）。
        /// </summary>
        private int _next_unit_id;

        /// <summary>
        /// 各类型的实例计数——按 CLR 类型各自累计，销毁不回退。
        /// </summary>
        private readonly Dictionary<Type, int> _type_counts;

        /// <summary>
        /// 已创建实例登记——同一实例只允许创建一次（身份不可重写）。
        /// </summary>
        private readonly HashSet<I_Tick_Unit> _created;

        /// <summary>
        /// 内核线程——未启动前为 null（Dispose 后亦置 null）。
        /// </summary>
        private Thread? _core_thread;

        /// <summary>
        /// 池首帧号——池内第 0 个元素的事实帧号；回收后随之推进。
        /// </summary>
        private int _pool_first;

        /// <summary>
        /// 池内游标——已执行到的帧号，起点 -1。
        /// </summary>
        private int _cursor;

        /// <summary>
        /// 内存保留上限（帧数）——已执行帧数超过它即触发回收。
        /// </summary>
        private int _pool_watermark;

        /// <summary>
        /// 上一帧执行耗时（纳秒）——诊断元数据，不进逻辑、不进快照。
        /// </summary>
        private long _frame_cost_ns;

        /// <summary>
        /// 帧耗时窗口长度（帧数）——平均与峰值的统计窗口。
        /// </summary>
        private const int Cost_Window_Size = 60;

        /// <summary>
        /// 最近窗口内每帧耗时的环形缓冲（纳秒）。
        /// </summary>
        private readonly long[] _cost_ring = new long[Cost_Window_Size];

        /// <summary>
        /// 环形缓冲下一个写入下标。
        /// </summary>
        private int _cost_write;

        /// <summary>
        /// 环形缓冲已写入帧数（达到窗口长度后恒为窗口值）。
        /// </summary>
        private int _cost_count;

        /// <summary>
        /// 窗口内耗时之和（纳秒）——增量维护，供平均值。
        /// </summary>
        private long _cost_sum;

        /// <summary>
        /// 窗口内平均帧耗时（纳秒）——诊断元数据，不进逻辑、不进快照。
        /// </summary>
        private long _frame_cost_avg_ns;

        /// <summary>
        /// 最近一次调度结束聚合出的画面帧——宿主唯一的渲染输入。
        /// </summary>
        private string _frame_view;

        /// <summary>
        /// 画面帧是否需要重新聚合——只在有帧执行过时重拼，池空等待期间不重复分配。
        /// </summary>
        private bool _view_dirty;

        /// <summary>
        /// 实际使用的随机数种子。
        /// </summary>
        private string _random_seed;

        /// <summary>
        /// 是否已进入关闭流程（不再接收帧）。
        /// </summary>
        private bool _no_accept;

        /// <summary>
        /// 是否已释放（Dispose 幂等）。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 运行状态——字段名避开与枚举同名（类型引用一律全限定）。
        /// </summary>
        private Keel_Tree.Core_State _state;
        /// <summary>
        /// 会话——内核对运行环境的唯一窗口；日志 / 帧落盘 / 观测 / 运行目录全部经它。
        /// </summary>
        private readonly I_Session _session;

        /// <summary>
        /// 会话是否随内核关闭——仅供测试装配：生产路径由宿主负责会话收尾。
        /// </summary>
        private readonly bool _close_session_on_dispose;

        /// <summary>
        /// 内核日志出口——会话提供，内核经它出声。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 当前正在执行的帧号——帧内写日志时条目带它，帧外为 null。
        /// </summary>
        private int? _log_frame_index;
        /// <summary>
        /// 观测模块——会话持有；内核只缓存引用（Dispose 后仍可读其已采集内容）。
        /// </summary>
        private readonly Keel_Runtime.KRT_Observation? _observation;

        /// <summary>
        /// 观测模块——会话持有；同程序集与测试可读，内核自身不经它做任何决策。
        /// </summary>
        internal Keel_Runtime.KRT_Observation Observation
        {
            get
            {
                if (_observation == null)
                {
                    throw new InvalidOperationException("观测模块未建立——会话未注册内核");
                }
                return _observation;
            }
        }

        /// <summary>
        /// 构造内核实例——宿主只做三件事：开会话、new 内核（给起点）、推帧读 View。
        /// 运行环境侧（日志 / 帧落盘 / 观测 / 运行目录）全部由会话提供，内核不再自建。
        /// 启动阶段在构造末尾完成：内核服务单元自建、首态按 key 构造、启动帧（-1）装配。
        /// </summary>
        /// <param name="session">会话——内核对运行环境的唯一窗口；null 即抛异常。</param>
        /// <param name="start">启动起点——新局（种子 + 首态 key）或复原（快照）。</param>
        public K_Core(I_Session session, Core_Start start) : this(session, start, false)
        {
        }

        /// <summary>
        /// 构造内核实例（测试装配版）——会话生命周期跟随内核：内核 Dispose 时顺带关闭会话。
        /// 生产路径一律走两参构造：会话归宿主，内核只负责自己。
        /// </summary>
        /// <param name="session">会话——内核对运行环境的唯一窗口；null 即抛异常。</param>
        /// <param name="start">启动起点——新局（种子 + 首态 key）或复原（快照）。</param>
        /// <param name="close_session_on_dispose">是否随内核关闭会话（仅测试用）。</param>
        internal K_Core(I_Session session, Core_Start start, bool close_session_on_dispose)
        {
            _close_session_on_dispose = close_session_on_dispose;
            if (session == null)
            {
                throw new ArgumentNullException("session", "会话不可为 null");
            }
            _session = session;
            _log = session.Log;
            _pool_lock = new object();
            _frame_pool = new List<Frame_Row>();
            _wake = new AutoResetEvent(false);
            _log_frame_index = null;
            _data = new Data_Space(Is_Frame_Idle, Is_Stopped, _log);
            _data.Add_Block_Long(Kernel_Block_Ids.Random_State, 1, "随机源状态");
            _data.Add_Block_Int(Kernel_Block_Ids.Unit_Id_Watermark, 1, "单元实例号水位");
            _random = new Random_Source(_data);
            _cats = new K_Tick_Cats();
            _dogs = new K_Tick_Dogs();
            _state_table = new K_Tick_State();
            _modal = new K_Tick_Modal();
            _commands = new K_Tick_Command(_log);
            _probe = new K_Probe_Log(this, _log);
            _core_service = new K_Cats_Core_Service(_probe);
            _next_unit_id = 1;
            _type_counts = new Dictionary<Type, int>();
            _created = new HashSet<I_Tick_Unit>();
            _cursor = -1;
            _pool_first = 0;
            _pool_watermark = Pool_Watermark_Value;
            _frame_cost_ns = 0;
            _frame_view = string.Empty;
            _view_dirty = false;
            _random_seed = Unset_Seed;
            _no_accept = false;
            _disposed = false;
            _state = Keel_Tree.Core_State.Stopped;
            // [会话登记] 内核自注册——会话据此建观测模块并持内核引用
            _session.Register_Core(this);
            _observation = Resolve_Observation();
            // [启动阶段] 内核服务单元自建——内核行为不依赖外部
            Attach_Unit(_core_service, true);
            // [起点落实] 新局：按首态 key 构造并跑启动帧（-1）；复原：跳过装配，按快照重建
            Apply_Start(start);
            // [起点快照] 构造完成即落一份（帧号 = 游标）——复原输入即「帧号 + 结构 + 状态」
            Flush_Unit_Id_Watermark();
            _session.Write_Snapshot(_cursor, Build_Units_Text(), _data.Get_Pack());
        }

        /// <summary>
        /// 启动内核线程——起点已在构造时落实，此处只拉起执行。
        /// </summary>
        /// <returns>启动结果。</returns>
        public Core_Start_Result Start()
        {
            lock (_pool_lock)
            {
                if (_disposed == true)
                {
                    return Core_Start_Result.Start_FAIL;
                }
                if (_state == Keel_Tree.Core_State.Running)
                {
                    return Core_Start_Result.Start_ALREADY;
                }
                Thread thread = new Thread(Run_Loop);
                thread.IsBackground = true;
                thread.Name = "Keel_Core";
                _core_thread = thread;
                thread.Start();
                _state = Keel_Tree.Core_State.Running;
                _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "内核启动 ｜ seed=" + _random_seed + " ｜ step_ms=" + Step_Ms_Value.ToString() + " ｜ watermark=" + _pool_watermark.ToString() + " ｜ observation=" + _session.Observation_Enabled.ToString());
                _session.Write_Frame_Head(_random_seed, Step_Ms_Value, _pool_watermark, Pool_Reclaim_Count_Value);
                return Core_Start_Result.Start_OK;
            }
        }

        /// <summary>执行启动帧（第 -1 帧）——沿启动链逐段执行：每段跑一次当前活跃态的 Tick，换人则继续下一段，未换人即链止。第一段是内核内置启动态（按装配清单创建系统与实体），此后是各段首态自行让位。只跑活跃态、不走五段：此刻无待派发命令、尚无业务 dogs / cats。装配动作在内核未启动期间立即生效，故装配结果就是内核的初始状态。</summary>
        private void Execute_Boot_Frame()
        {
            I_State_Unit? state = _state_table.Current;
            if (state == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "启动帧跳过 ｜ 原因=无首态");
                return;
            }
            const int Boot_Chain_Limit = 8;
            int steps = 0;
            while (state != null)
            {
                Frame_Span span = new Frame_Span(-1, Step_Ms_Value, default(Frame_Row), _data, _random);
                state.Tick(span);
                I_State_Unit? next = _state_table.Current;
                if (ReferenceEquals(next, state) == true)
                {
                    return;
                }
                steps = steps + 1;
                if (steps >= Boot_Chain_Limit)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "启动链超限 ｜ 段数=" + steps);
                    return;
                }
                state = next;
            }
        }

        /// <summary>落实启动起点——新局：种子就位、接上内核内置启动态、沿启动链跑启动帧（第一段按清单建系统与实体，第二段由首态摆世界）；复原：跳过装配，块与单元全按快照重建。</summary>
        /// <param name="start">启动起点。</param>
        private void Apply_Start(Core_Start start)
        {
            if (start.Kind == Core_Start_Kind.From_Snapshot)
            {
                _random_seed = Unset_Seed;
                Unpack_Result result = _data.Set_Unpack(start.Snapshot.Pack_Text);
                if (result != Unpack_Result.Unpack_OK)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "复原失败 ｜ 原因=" + result.ToString());
                    return;
                }
                _cursor = start.Snapshot.Frame_Index;
                Restore_Units(start.Snapshot.Pack_Text);
                Sync_Commands();
                Restore_Unit_Id_Watermark();
                return;
            }
            if (string.IsNullOrEmpty(start.Seed) == true)
            {
                _random_seed = Unset_Seed;
            }
            else
            {
                _random_seed = start.Seed;
            }
            Span<long> random_state = _data.Get_Long(Kernel_Block_Ids.Random_State);
            random_state[0] = Random_Source.Seed_To_State(_random_seed);
            if (string.IsNullOrEmpty(start.State_Key) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "启动缺少首态 key ｜ 跳过装配");
                return;
            }
            K_State_Kernel_Boot boot = new K_State_Kernel_Boot(this, start.Cats_Keys, start.Dogs_Keys, start.State_Key);
            if (Attach_Unit(boot, true) == false)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "启动态接入失败 ｜ key=" + K_State_Kernel_Boot.Key);
                return;
            }
            Execute_Boot_Frame();
        }
        /// <summary>
        /// 内核日志出口——全部内核日志经此发出，是内核唯一的日志入口与出口。
        /// </summary>
        public I_Log Log
        {
            get
            {
                return _log;
            }
        }
        /// <summary>
        /// 内核运行状态。
        /// </summary>
        public Keel_Tree.Core_State Core_State
        {
            get
            {
                lock (_pool_lock)
                {
                    return _state;
                }
            }
        }

        /// <summary>
        /// 数据区入口。
        /// </summary>
        public I_Data_Space Data
        {
            get
            {
                return _data;
            }
        }

        /// <summary>
        /// 事实帧号。
        /// </summary>
        public int Frame_Index
        {
            get
            {
                lock (_pool_lock)
                {
                    return _cursor;
                }
            }
        }

        /// <summary>
        /// 待执行帧数。
        /// </summary>
        public int Pending_Count
        {
            get
            {
                lock (_pool_lock)
                {
                    return Compute_Pending_Count();
                }
            }
        }
        /// <summary>
        /// 计算待执行帧数——池内帧数减已执行帧数（帧号与容器下标脱钩，须减池首帧号）；调用方须持池锁。
        /// </summary>
        /// <returns>待执行帧数。</returns>
        private int Compute_Pending_Count()
        {
            return _frame_pool.Count - (_cursor - _pool_first + 1);
        }
        /// <summary>
        /// 记录一帧耗时——写环形缓冲并增量维护窗口和与平均；调用方须持池锁。
        /// </summary>
        /// <param name="cost_ns">本帧执行耗时（纳秒）。</param>
        private void Record_Cost(long cost_ns)
        {
            _frame_cost_ns = cost_ns;
            long evicted = _cost_ring[_cost_write];
            _cost_ring[_cost_write] = cost_ns;
            _cost_write = _cost_write + 1;
            if (_cost_write >= Cost_Window_Size)
            {
                _cost_write = 0;
            }
            if (_cost_count < Cost_Window_Size)
            {
                _cost_count = _cost_count + 1;
            }
            else
            {
                _cost_sum = _cost_sum - evicted;
            }
            _cost_sum = _cost_sum + cost_ns;
            _frame_cost_avg_ns = _cost_sum / _cost_count;
        }
        /// <summary>
        /// 取窗口内峰值帧耗时——每次快照时从缓冲扫出，不做逐帧排序；调用方须持池锁。
        /// </summary>
        /// <returns>窗口内最大耗时（纳秒）；窗口为空返回 0。</returns>
        private long Compute_Cost_Max()
        {
            long max = 0;
            for (int i = 0; i < _cost_count; i = i + 1)
            {
                if (_cost_ring[i] > max)
                {
                    max = _cost_ring[i];
                }
            }
            return max;
        }

        /// <summary>
        /// 内存保留上限（帧数）——已执行帧数超过它即触发回收。
        /// </summary>
        public int Pool_Watermark
        {
            get
            {
                lock (_pool_lock)
                {
                    return _pool_watermark;
                }
            }
        }

        /// <summary>
        /// 池内帧数——诊断与测试用（帧号与容器下标脱钩）。
        /// </summary>
        internal int Pool_Count
        {
            get
            {
                lock (_pool_lock)
                {
                    return _frame_pool.Count;
                }
            }
        }

        /// <summary>
        /// 注入单帧指令集。
        /// </summary>
        /// <param name="row">本帧指令集。</param>
        /// <returns>注入结果。</returns>
        public Push_Result Push_Frame(Frame_Row row)
        {
            lock (_pool_lock)
            {
                if (_no_accept == true || _state == Keel_Tree.Core_State.Stopped)
                {
                    return Push_Result.Push_Rejected_Stopped;
                }
                _frame_pool.Add(row);
                _wake.Set();
                return Push_Result.Push_Accepted;
            }
        }

        /// <summary>
        /// 批量注入帧（整体成功 / 整体失败）。
        /// </summary>
        /// <param name="rows">帧数组。</param>
        /// <returns>注入结果。</returns>
        public Push_Result Push_Frames(Frame_Row[] rows)
        {
            if (rows == null)
            {
                throw new ArgumentNullException("rows", "批量帧不可为 null");
            }
            lock (_pool_lock)
            {
                if (_no_accept == true || _state == Keel_Tree.Core_State.Stopped)
                {
                    return Push_Result.Push_Rejected_Stopped;
                }
                int length = rows.Length;
                for (int i = 0; i < length; i = i + 1)
                {
                    _frame_pool.Add(rows[i]);
                }
                _wake.Set();
                return Push_Result.Push_Accepted;
            }
        }

        /// <summary>
        /// 按类型键创建 cats 单元——内核经会话注册表取配方、分配身份、提取指令码登记、入表。
        /// 启动阶段立即生效；运行期入表与指令登记在帧末 End 阶段生效。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>新建实例；键未登记、产物类别不符或产物为空时返回 null 并出声。</returns>
        public I_Cats_Unit? Create_Cats(string key)
        {
            I_Tick_Unit? unit = Build_Unit(key, "cats", _session.Find_Cats);
            if (unit == null)
            {
                return null;
            }
            I_Cats_Unit? typed = unit as I_Cats_Unit;
            if (typed == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=产物类别不符 ｜ kind=cats ｜ key=" + key);
                return null;
            }
            if (Attach_Unit(typed, Is_Assembly_Phase()) == false)
            {
                return null;
            }
            return typed;
        }

        /// <summary>
        /// 按类型键创建 dogs 单元——语义同 cats。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>新建实例；拒因同 <see cref="Create_Cats"/>。</returns>
        public I_Dogs_Unit? Create_Dogs(string key)
        {
            I_Tick_Unit? unit = Build_Unit(key, "dogs", _session.Find_Dogs);
            if (unit == null)
            {
                return null;
            }
            I_Dogs_Unit? typed = unit as I_Dogs_Unit;
            if (typed == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=产物类别不符 ｜ kind=dogs ｜ key=" + key);
                return null;
            }
            if (Attach_Unit(typed, Is_Assembly_Phase()) == false)
            {
                return null;
            }
            return typed;
        }

        /// <summary>
        /// 按类型键创建 state 单元——语义等同「设当前态」：本帧仍完整执行旧态、帧末换人、下一帧新态接管。
        /// state 没有销毁入口，替换即退出。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>新建实例；拒因同 <see cref="Create_Cats"/>。</returns>
        public I_State_Unit? Create_State(string key)
        {
            I_Tick_Unit? unit = Build_Unit(key, "state", _session.Find_State);
            if (unit == null)
            {
                return null;
            }
            I_State_Unit? typed = unit as I_State_Unit;
            if (typed == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=产物类别不符 ｜ kind=state ｜ key=" + key);
                return null;
            }
            if (Attach_Unit(typed, Is_Assembly_Phase()) == false)
            {
                return null;
            }
            return typed;
        }

        /// <summary>
        /// 按类型键创建 modal 单元——语义等同「压栈」：本帧仍执行旧栈顶、帧末压入、下一帧新栈顶接管。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>新建实例；拒因同 <see cref="Create_Cats"/>。</returns>
        public I_Modal_Unit? Create_Modal(string key)
        {
            I_Tick_Unit? unit = Build_Unit(key, "modal", _session.Find_Modal);
            if (unit == null)
            {
                return null;
            }
            I_Modal_Unit? typed = unit as I_Modal_Unit;
            if (typed == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=产物类别不符 ｜ kind=modal ｜ key=" + key);
                return null;
            }
            if (Attach_Unit(typed, Is_Assembly_Phase()) == false)
            {
                return null;
            }
            return typed;
        }

        /// <summary>
        /// 按实例号销毁单元——cats / dogs 出表；modal 只允许销毁栈顶；state 无销毁入口。
        /// 启动阶段立即生效；运行期出表在帧末 End 阶段生效。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>控制面结果。</returns>
        public Control_Result Destroy(int unit_id)
        {
            if (unit_id <= 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "销毁被拒 ｜ unit_id=" + unit_id.ToString() + " ｜ 原因=实例号无效");
                return Control_Result.Control_Fail_Invalid;
            }
            I_State_Unit? state = _state_table.Current;
            if (state != null && state.Unit_ID == unit_id)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "销毁被拒 ｜ unit_id=" + unit_id.ToString() + " ｜ 原因=state 无销毁入口，替换即退出");
                return Control_Result.Control_Fail_Invalid;
            }
            I_Modal_Unit? top = _modal.Top;
            if (top != null && top.Unit_ID == unit_id)
            {
                _modal.Pop();
                _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "销毁 modal ｜ unit_id=" + unit_id.ToString() + " ｜ unit=" + top.Unit_Name);
                if (Is_Assembly_Phase() == true)
                {
                    _modal.Apply_Pending();
                    Sync_Commands();
                }
                return Control_Result.Control_OK;
            }
            if (_cats.Remove(unit_id) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "销毁 cats 单元 ｜ unit_id=" + unit_id.ToString());
                if (Is_Assembly_Phase() == true)
                {
                    _cats.Apply_Pending();
                    Sync_Commands();
                }
                return Control_Result.Control_OK;
            }
            if (_dogs.Remove(unit_id) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "销毁 dogs 单元 ｜ unit_id=" + unit_id.ToString());
                if (Is_Assembly_Phase() == true)
                {
                    _dogs.Apply_Pending();
                    Sync_Commands();
                }
                return Control_Result.Control_OK;
            }
            _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "销毁被拒 ｜ unit_id=" + unit_id.ToString() + " ｜ 原因=实例号不存在或不属于本内核");
            return Control_Result.Control_Fail_Invalid;
        }

        /// <summary>
        /// 按实例号查单元——四类不分；只覆盖生效面（当前 state、栈顶 modal、cats / dogs 主表）。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>单元实例；不存在返回 null。</returns>
        public I_Tick_Unit? Get_Unit_By_Id(int unit_id)
        {
            if (unit_id <= 0)
            {
                return null;
            }
            I_State_Unit? state = _state_table.Current;
            if (state != null && state.Unit_ID == unit_id)
            {
                return state;
            }
            I_Modal_Unit? top = _modal.Top;
            if (top != null && top.Unit_ID == unit_id)
            {
                return top;
            }
            I_Cats_Unit? cat = _cats.Get_By_Id(unit_id);
            if (cat != null)
            {
                return cat;
            }
            return _dogs.Get_By_Id(unit_id);
        }
        /// <summary>
        /// 接入现成单元实例——仅供测试装配替身（生产路径一律按键控创建，实例由内核构造）。
        /// </summary>
        /// <typeparam name="T">单元类型。</typeparam>
        /// <param name="unit">单元实例。</param>
        /// <returns>同一实例；被拒返回 null 并出声。</returns>
        internal T? Create_For_Test<T>(T unit) where T : class, I_Tick_Unit
        {
            if (unit == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=单元为空");
                return null;
            }
            if (Attach_Unit(unit, Is_Assembly_Phase()) == false)
            {
                return null;
            }
            return unit;
        }
        /// <summary>
        /// 从会话解析观测模块——会话不是运行环境实现（测试替身）时返回 null。
        /// </summary>
        /// <returns>观测模块；不可解析为 null。</returns>
        private KRT_Observation? Resolve_Observation()
        {
            KRT_Session? session = _session as KRT_Session;
            if (session == null)
            {
                return null;
            }
            return session.Observation;
        }

        /// <summary>
        /// 按类型键取配方并产出实例——键为空 / 未登记 / 工厂返回空三类一律出声拒绝。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <param name="kind">类别名（出声用）。</param>
        /// <param name="find">会话侧的配方查找入口。</param>
        /// <returns>新实例；拒因命中返回 null。</returns>
        private I_Tick_Unit? Build_Unit(string key, string kind, System.Func<string, Unit_Factory?> find)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=类型键为空 ｜ kind=" + kind);
                return null;
            }
            Unit_Factory? factory = find.Invoke(key);
            if (factory == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=类型键未登记 ｜ kind=" + kind + " ｜ key=" + key);
                return null;
            }
            I_Tick_Unit? unit = factory.Invoke(this);
            if (unit == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=工厂产物为空 ｜ kind=" + kind + " ｜ key=" + key);
                return null;
            }
            return unit;
        }

        /// <summary>
        /// 把已就绪的单元接入内核——身份分配、按类别入表、指令注册表同步；启动阶段立即生效。
        /// </summary>
        /// <param name="unit">单元实例。</param>
        /// <param name="immediate">是否立即生效。</param>
        /// <returns>接入成功返回 true。</returns>
        internal bool Attach_Unit(I_Tick_Unit unit, bool immediate)
        {
            I_Cats_Unit? cats = unit as I_Cats_Unit;
            I_Dogs_Unit? dogs = unit as I_Dogs_Unit;
            I_State_Unit? state = unit as I_State_Unit;
            I_Modal_Unit? modal = unit as I_Modal_Unit;
            if (cats == null && dogs == null && state == null && modal == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=单元未实现四类契约 ｜ unit=" + unit.Unit_Name);
                return false;
            }
            if (Prepare_Create(unit) == false)
            {
                return false;
            }
            if (Is_Disposed() == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=实例已释放 ｜ unit=" + unit.Unit_Name);
                return false;
            }
            if (cats != null)
            {
                _cats.Add(cats, immediate);
                Write_Create_Log("cats", unit, immediate);
            }
            else if (dogs != null)
            {
                _dogs.Add(dogs, immediate);
                Write_Create_Log("dogs", unit, immediate);
            }
            else if (state != null)
            {
                _state_table.Set(state, immediate);
                Write_Create_Log("state", unit, immediate);
            }
            else if (modal != null)
            {
                _modal.Push(modal, immediate);
                Write_Create_Log("modal", unit, immediate);
            }
            if (immediate == true)
            {
                Sync_Commands();
            }
            return true;
        }

        /// <summary>
        /// 按快照的 `#Units` 段重建单元——类别 + 类型键 + 原实例号，结构与身份一并复原。
        /// </summary>
        /// <param name="snapshot_text">快照全文。</param>
        private void Restore_Units(string snapshot_text)
        {
            string[] lines = snapshot_text.Split(Format_Keys.Line_End);
            bool in_units = false;
            int restored = 0;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string title;
                if (KRT_Text.Try_Parse_Title(line, out title) == true)
                {
                    in_units = string.Equals(title, Format_Keys.Title_Units, System.StringComparison.Ordinal);
                    continue;
                }
                if (in_units == false)
                {
                    continue;
                }
                string category;
                string value;
                if (KRT_Text.Try_Split_Key_Value(line, out category, out value) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=行无键值分隔");
                    continue;
                }
                string[] parts = KRT_Text.Split_Values(value);
                if (parts.Length < 3)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=字段不足 ｜ category=" + category);
                    continue;
                }
                int unit_id;
                int type_id;
                bool parsed = int.TryParse(parts[1], out unit_id);
                if (parsed == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=实例号不可解析 ｜ category=" + category);
                    continue;
                }
                parsed = int.TryParse(parts[2], out type_id);
                if (parsed == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=类型号不可解析 ｜ category=" + category);
                    continue;
                }
                if (Restore_Unit(category, parts[0], unit_id, type_id) == true)
                {
                    restored = restored + 1;
                }
            }
            _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "复原单元 ｜ 数量=" + restored.ToString());
        }

        /// <summary>
        /// 重建单个单元——按类别取配方、写回原身份、按类别入表；任何一步失败即出声跳过。
        /// </summary>
        /// <param name="category">类别名（快照 `#Units` 段的键）。</param>
        /// <param name="unit_key">单元类型键。</param>
        /// <param name="unit_id">原实例号。</param>
        /// <param name="type_id">原类型号。</param>
        /// <returns>重建成功返回 true。</returns>
        private bool Restore_Unit(string category, string unit_key, int unit_id, int type_id)
        {
            Unit_Factory? factory;
            if (string.Equals(category, Unit_Category_State, System.StringComparison.Ordinal) == true)
            {
                factory = _session.Find_State(unit_key);
            }
            else if (string.Equals(category, Unit_Category_Modal, System.StringComparison.Ordinal) == true)
            {
                factory = _session.Find_Modal(unit_key);
            }
            else if (string.Equals(category, Unit_Category_Cats, System.StringComparison.Ordinal) == true)
            {
                factory = _session.Find_Cats(unit_key);
            }
            else if (string.Equals(category, Unit_Category_Dogs, System.StringComparison.Ordinal) == true)
            {
                factory = _session.Find_Dogs(unit_key);
            }
            else
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=类别未知 ｜ category=" + category);
                return false;
            }
            if (factory == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=类型键未登记 ｜ category=" + category + " ｜ key=" + unit_key);
                return false;
            }
            I_Tick_Unit? unit = factory.Invoke(this);
            if (unit == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=工厂产物为空 ｜ key=" + unit_key);
                return false;
            }
            if (Restore_Identity(unit, unit_id, type_id) == false)
            {
                return false;
            }
            I_State_Unit? state = unit as I_State_Unit;
            if (state != null)
            {
                _state_table.Set(state, true);
                return true;
            }
            I_Modal_Unit? modal = unit as I_Modal_Unit;
            if (modal != null)
            {
                _modal.Push(modal, true);
                return true;
            }
            I_Cats_Unit? cats = unit as I_Cats_Unit;
            if (cats != null)
            {
                _cats.Add(cats, true);
                return true;
            }
            I_Dogs_Unit? dogs = unit as I_Dogs_Unit;
            if (dogs != null)
            {
                _dogs.Add(dogs, true);
                return true;
            }
            _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=产物类别不符 ｜ category=" + category);
            return false;
        }

        /// <summary>
        /// 写回原身份——快照里的实例号与类型号原样恢复；实例号水位与类型计数只升不降。
        /// </summary>
        /// <param name="unit">单元实例。</param>
        /// <param name="unit_id">原实例号。</param>
        /// <param name="type_id">原类型号。</param>
        /// <returns>写回成功返回 true。</returns>
        private bool Restore_Identity(I_Tick_Unit unit, int unit_id, int type_id)
        {
            if (unit_id <= 0 || type_id <= 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原单元跳过 ｜ 原因=身份号无效 ｜ unit=" + unit.Unit_Name);
                return false;
            }
            if (_created.Contains(unit) == true)
            {
                return false;
            }
            unit.Init_ID(unit_id, type_id);
            _created.Add(unit);
            if (unit_id >= _next_unit_id)
            {
                _next_unit_id = unit_id + 1;
            }
            Type type = unit.GetType();
            int current;
            if (_type_counts.TryGetValue(type, out current) == false)
            {
                current = 0;
            }
            if (type_id > current)
            {
                _type_counts[type] = type_id;
            }
            // 复原同样即时落块——回放期新分配的号也进水位，终态包才与录制一致
            Flush_Unit_Id_Watermark();
            return true;
        }
        /// <summary>
        /// 复原后校正实例号水位——块内水位是写快照时的下一个可用号；旧快照不含该块时出声沿用现推值。
        /// </summary>
        private void Restore_Unit_Id_Watermark()
        {
            Span<int> watermark;
            try
            {
                watermark = _data.Get_Int(Kernel_Block_Ids.Unit_Id_Watermark);
            }
            catch (KeyNotFoundException)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "复原水位 ｜ 原因=快照不含实例号水位块 ｜ 沿用现推水位=" + _next_unit_id.ToString());
                return;
            }
            if (watermark[0] > _next_unit_id)
            {
                _next_unit_id = watermark[0];
            }
        }
        /// <summary>
        /// 刷新单元实例号水位——写快照前把下一个可用实例号写进水位块，复原后自该水位续发。
        /// </summary>
        private void Flush_Unit_Id_Watermark()
        {
            Span<int> watermark = _data.Get_Int(Kernel_Block_Ids.Unit_Id_Watermark);
            watermark[0] = _next_unit_id;
        }

        /// <summary>
        /// 生成单元结构段——快照 `#Units` 段全文：类别 + 类型键 + 实例号 + 类型号，顺序 state → modal 自底向顶 → dogs → cats。
        /// </summary>
        /// <returns>含标题行的段文本。</returns>
        private string Build_Units_Text()
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Title(builder, Format_Keys.Title_Units, string.Empty);
            I_State_Unit? state = _state_table.Current;
            if (state != null)
            {
                Append_Unit_Row(builder, Unit_Category_State, state);
            }
            IReadOnlyList<I_Modal_Unit> modals = _modal.Units;
            for (int i = 0; i < modals.Count; i = i + 1)
            {
                Append_Unit_Row(builder, Unit_Category_Modal, modals[i]);
            }
            IReadOnlyList<I_Dogs_Unit> dogs = _dogs.Units;
            for (int i = 0; i < dogs.Count; i = i + 1)
            {
                Append_Unit_Row(builder, Unit_Category_Dogs, dogs[i]);
            }
            IReadOnlyList<I_Cats_Unit> cats = _cats.Units;
            for (int i = 0; i < cats.Count; i = i + 1)
            {
                Append_Unit_Row(builder, Unit_Category_Cats, cats[i]);
            }
            return builder.ToString();
        }

        /// <summary>
        /// 追加一条单元结构行——值形态「类型键 | 实例号 | 类型号」。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="category">类别名（行的键）。</param>
        /// <param name="unit">单元实例。</param>
        private void Append_Unit_Row(StringBuilder builder, string category, I_Tick_Unit unit)
        {
            string[] parts = new string[3];
            parts[0] = unit.Unit_Key;
            parts[1] = unit.Unit_ID.ToString();
            parts[2] = unit.Type_ID.ToString();
            KRT_Text.Append_Safe_Values(builder, category, parts, _log, "Keel_Core");
        }

        /// <summary>
        /// 创建前置校验——空入参、重复创建、指令码冲突三类一律拒绝并出声。
        /// 校验通过才分配身份，保证被拒的创建不消耗实例号。
        /// </summary>
        /// <param name="unit">待创建的单元。</param>
        /// <returns>通过返回 true。</returns>
        private bool Prepare_Create(I_Tick_Unit unit)
        {
            if (unit == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=单元为空");
                return false;
            }
            if (_created.Contains(unit) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=实例重复创建，身份不可重写 ｜ unit=" + unit.Unit_Name);
                return false;
            }
            if (_commands.Would_Conflict(unit.Get_Command_Codes()) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "创建被拒 ｜ 原因=指令码冲突 ｜ unit=" + unit.Unit_Name);
                return false;
            }
            Assign_Identity(unit);
            _created.Add(unit);
            return true;
        }

        /// <summary>
        /// 分配并写入实例身份——实例号全局单调递增；类型号按 CLR 类型各自累计，销毁不回退。
        /// </summary>
        /// <param name="unit">待分配身份的单元。</param>
        private void Assign_Identity(I_Tick_Unit unit)
        {
            int unit_id = _next_unit_id;
            _next_unit_id = _next_unit_id + 1;
            Type type = unit.GetType();
            int type_id = 0;
            if (_type_counts.TryGetValue(type, out type_id) == false)
            {
                type_id = 0;
            }
            type_id = type_id + 1;
            _type_counts[type] = type_id;
            unit.Init_ID(unit_id, type_id);
            // 水位随分配即时落块——快照里的水位因此覆盖整段运行期的消耗，回放终态才可比对
            Flush_Unit_Id_Watermark();
        }

        /// <summary>
        /// 重建指令注册表——生效单元集合 = cats 主表 + dogs 主表 + 当前 state + 栈顶 modal。
        /// 被压住的 modal 与被替换掉的 state 自然不在集合内，其指令码随之离开注册表。
        /// </summary>
        private void Sync_Commands()
        {
            List<I_Tick_Unit> units = new List<I_Tick_Unit>();
            IReadOnlyList<I_Cats_Unit> cats = _cats.Units;
            for (int i = 0; i < cats.Count; i = i + 1)
            {
                units.Add(cats[i]);
            }
            IReadOnlyList<I_Dogs_Unit> dogs = _dogs.Units;
            for (int i = 0; i < dogs.Count; i = i + 1)
            {
                units.Add(dogs[i]);
            }
            I_State_Unit? state = _state_table.Current;
            if (state != null)
            {
                units.Add(state);
            }
            I_Modal_Unit? top = _modal.Top;
            if (top != null)
            {
                units.Add(top);
            }
            _commands.Rebuild(units);
        }

        /// <summary>
        /// 写一条创建出声——记录类别、身份、单元名与生效时机。
        /// </summary>
        /// <param name="kind">类别名（cats / dogs / state / modal）。</param>
        /// <param name="unit">单元实例。</param>
        /// <param name="immediate">是否立即生效。</param>
        private void Write_Create_Log(string kind, I_Tick_Unit unit, bool immediate)
        {
            _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "创建 " + kind + " 单元 ｜ unit_id=" + unit.Unit_ID.ToString() + " ｜ type_id=" + unit.Type_ID.ToString() + " ｜ unit=" + unit.Unit_Name + " ｜ immediate=" + immediate.ToString());
        }

        /// <summary>重要参数快照——单段 Core，九字段固定顺序。</summary>
        /// <returns>规范化串。</returns>
        public string Get_Core_Info()
        {
            string run_state;
            int frame_index;
            int pending_count;
            int pool_watermark;
            long frame_cost_ns;
            long frame_cost_avg_ns;
            long frame_cost_max_ns;
            string random_seed;
            lock (_pool_lock)
            {
                run_state = _state.ToString();
                frame_index = _cursor;
                pending_count = Compute_Pending_Count();
                pool_watermark = _pool_watermark;
                frame_cost_ns = _frame_cost_ns;
                frame_cost_avg_ns = _frame_cost_avg_ns;
                frame_cost_max_ns = Compute_Cost_Max();
                random_seed = _random_seed;
            }
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Core_Info);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Core, string.Empty);
            KRT_Text.Append_Safe_Value(builder, "Run_State", run_state, _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Frame_Index", frame_index.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Pending_Count", pending_count.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Pool_Watermark", pool_watermark.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Step_Ms", Step_Ms_Value.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Frame_Cost_Ns", frame_cost_ns.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Frame_Cost_Avg_Ns", frame_cost_avg_ns.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Frame_Cost_Max_Ns", frame_cost_max_ns.ToString(), _log, "Keel_Core");
            KRT_Text.Append_Safe_Value(builder, "Random_Seed", random_seed, _log, "Keel_Core");
            Append_Units_Section(builder);
            Append_Commands_Section(builder);
            return builder.ToString();
        }
        /// <summary>
        /// 追加 Unit 段——当前态 / modal 栈层数与栈顶 / cats 与 dogs 清单。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        private void Append_Units_Section(StringBuilder builder)
        {
            KRT_Text.Append_Title(builder, Format_Keys.Title_Units, string.Empty);
            Append_Unit_Line(builder, "State", _state_table.Current);
            KRT_Text.Append_Safe_Value(builder, "Modal_Count", _modal.Count.ToString(), _log, "Keel_Core");
            Append_Unit_Line(builder, "Modal_Top", _modal.Top);
            IReadOnlyList<I_Cats_Unit> cats = _cats.Units;
            KRT_Text.Append_Safe_Value(builder, "Cats_Count", cats.Count.ToString(), _log, "Keel_Core");
            for (int i = 0; i < cats.Count; i = i + 1)
            {
                Append_Unit_Line(builder, "Cats", cats[i]);
            }
            IReadOnlyList<I_Dogs_Unit> dogs = _dogs.Units;
            KRT_Text.Append_Safe_Value(builder, "Dogs_Count", dogs.Count.ToString(), _log, "Keel_Core");
            for (int i = 0; i < dogs.Count; i = i + 1)
            {
                Append_Unit_Line(builder, "Dogs", dogs[i]);
            }
        }
        /// <summary>
        /// 追加指令注册表段——每个已登记指令码一行，值形态「Op | Unit_ID | Unit_Name」，按指令码升序。
        /// 取注册表快照本身（事实归属），不从各单元的声明码重算。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        private void Append_Commands_Section(StringBuilder builder)
        {
            List<KeyValuePair<int, I_Tick_Unit>> entries = _commands.Get_Entries();
            KRT_Text.Append_Title(builder, Format_Keys.Title_Commands, string.Empty);
            KRT_Text.Append_Safe_Value(builder, Format_Keys.Cmd_Count_Key, entries.Count.ToString(), _log, "Keel_Core");
            for (int i = 0; i < entries.Count; i = i + 1)
            {
                string[] parts = new string[3];
                parts[0] = K_Tick_Command.Format_Op(entries[i].Key);
                parts[1] = entries[i].Value.Unit_ID.ToString();
                parts[2] = entries[i].Value.Unit_Name;
                KRT_Text.Append_Safe_Values(builder, Format_Keys.Cmd_Key, parts, _log, "Keel_Core");
            }
        }
        /// <summary>
        /// 追加一条单元身份行——值形态「Unit_Name | Unit_ID | Type_ID」；无单元写空值。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="key">键名。</param>
        /// <param name="unit">单元实例；null 写空值。</param>
        private void Append_Unit_Line(StringBuilder builder, string key, I_Tick_Unit? unit)
        {
            if (unit == null)
            {
                KRT_Text.Append_Value(builder, key, string.Empty);
                return;
            }
            string[] parts = new string[3];
            parts[0] = unit.Unit_Name;
            parts[1] = unit.Unit_ID.ToString();
            parts[2] = unit.Type_ID.ToString();
            KRT_Text.Append_Safe_Values(builder, key, parts, _log, "Keel_Core");
        }

        /// <summary>
        /// 画面帧——最近一次调度结束时全体已注册单元的 View 组合。
        /// </summary>
        /// <returns>规范化串；尚未执行过帧时仅有 Frame 头段。</returns>
        public string Get_Frame_View()
        {
            lock (_pool_lock)
            {
                return _frame_view;
            }
        }

        /// <summary>
        /// 内核探针账本——探针指令在本帧结束后的取值记录。
        /// </summary>
        /// <returns>规范化串；无记录时只有 Probe 头段。</returns>
        public string Get_Probe_Log()
        {
            return _probe.Get_Log();
        }

        /// <summary>
        /// 清空内核探针账本——多次测试复用同一实例时使用。
        /// </summary>
        public void Clear_Probe_Log()
        {
            _probe.Clear();
        }

        /// <summary>优雅关闭：封闭帧入口 → 唤醒 → 排空队列（逐帧执行完）→ 退出内核线程 → 退场宽限期（接入开时保留通道与实例卡 2000 ms，给 console 一个拉取窗口）→ 池内剩余帧交落盘 → 停观察面、帧落盘与日志。宽限期为固定时长，其余环节不设超时——某帧卡死属业务缺陷，由日志暴露。</summary>
        public void Dispose()
        {
            Thread? thread;
            // [段1] 封闭帧入口并唤醒内核线程
            lock (_pool_lock)
            {
                if (_disposed == true)
                {
                    return;
                }
                _disposed = true;
                _no_accept = true;
                thread = _core_thread;
                _wake.Set();
            }
            // [段2] 等内核线程排空已入池的帧
            if (thread != null)
            {
                thread.Join();
            }
            lock (_pool_lock)
            {
                _state = Keel_Tree.Core_State.Stopped;
                _core_thread = null;
            }
            // [段3] 退场宽限期——接入观测时通道与实例卡仍存活，给 console 一个拉取窗口
            if (_session.Observation_Enabled == true)
            {
                Thread.Sleep(Shutdown_Grace_Ms);
            }
            // [段4] 池内剩余帧全部交落盘——内存随实例销毁，落盘是唯一留存
            lock (_pool_lock)
            {
                int count = _frame_pool.Count;
                for (int i = 0; i < count; i = i + 1)
                {
                    _session.Append_Frame(_pool_first + i, _frame_pool[i]);
                }
            }
            // [段4b] 终态快照——最后一帧的结构与状态，与帧序列同目录（外部按文件存在与否判定）
            Flush_Unit_Id_Watermark();
            _session.Write_Snapshot(_cursor, Build_Units_Text(), _data.Get_Pack());
            // [段5] 内核只管自己——会话的收尾归宿主；测试装配版随内核关闭会话
            _wake.Dispose();
            if (_close_session_on_dispose == true)
            {
                _session.Dispose();
            }
        }

        /// <summary>
        /// 内核线程主循环——池内有帧就执行，无帧就等待；关闭流程开始且池已排空即退出。
        /// </summary>
        private void Run_Loop()
        {
            while (true)
            {
                Frame_Row row = default(Frame_Row);
                int frame_index = 0;
                bool has_frame = false;
                lock (_pool_lock)
                {
                    int next = _cursor + 1;
                    int offset = next - _pool_first;
                    if (offset < _frame_pool.Count)
                    {
                        _cursor = next;
                        row = _frame_pool[offset];
                        frame_index = next;
                        has_frame = true;
                    }
                    else
                    {
                        if (_no_accept == true)
                        {
                            break;
                        }
                    }
                }
                if (has_frame == true)
                {
                    Execute_Frame(frame_index, row);
                    Flush_Snapshot(frame_index);
                    Reclaim_Frames();
                    continue;
                }
                // 池已吃空——一轮调度结束，发布画面帧后阻塞等待
                Publish_Frame_View(_cursor);
                _wake.WaitOne();
            }
        }
        /// <summary>
        /// 回收内存帧——已执行帧数超上限时，最旧的一批帧移出内存并交落盘。
        /// 回收是常态机制、不是异常，故不出声（落盘失败由帧落盘模块自行出声）。
        /// </summary>
        private void Reclaim_Frames()
        {
            lock (_pool_lock)
            {
                int executed = _cursor - _pool_first + 1;
                if (executed <= _pool_watermark)
                {
                    return;
                }
                int count = Pool_Reclaim_Count_Value;
                if (count > executed)
                {
                    count = executed;
                }
                if (count > _frame_pool.Count)
                {
                    count = _frame_pool.Count;
                }
                if (count <= 0)
                {
                    return;
                }
                for (int i = 0; i < count; i = i + 1)
                {
                    _session.Append_Frame(_pool_first + i, _frame_pool[i]);
                }
                _frame_pool.RemoveRange(0, count);
                _pool_first = _pool_first + count;
            }
        }

        /// <summary>
        /// 执行一帧——五段帧内阶段（Dispatch / Exclusive / Dogs / Cats / End）。
        /// </summary>
        /// <param name="frame_index">本帧的事实帧号。</param>
        /// <param name="row">本帧指令集。</param>
        private void Execute_Frame(int frame_index, Frame_Row row)
        {
            long start_ticks = Stopwatch.GetTimestamp();
            Frame_Span span = new Frame_Span(frame_index, Step_Ms_Value, row, _data, _random);
            _log_frame_index = frame_index;
            _session.Set_Log_Frame(frame_index);
            try
            {
                try
                {
                    // [段0] Dispatch——按槽序派发本帧指令
                    _commands.Dispatch(span);
                    // [段1] Exclusive——modal 栈非空跑栈顶，否则跑当前态；二者互斥
                    bool modal_active = _modal.Is_Empty() == false;
                    if (modal_active == true)
                    {
                        _modal.Tick(span);
                    }
                    else
                    {
                        _state_table.Tick(span);
                    }
                    // [段2] Dogs——modal 栈非空整类跳过
                    _dogs.Tick(span, modal_active);
                    // [段3] Cats——不受暂停影响
                    _cats.Tick(span);
                    // [段4] End——创建 / 销毁 / 态与栈变更生效；指令注册表随生效集合同批重建
                    bool changed = _state_table.Apply_Pending();
                    if (_modal.Apply_Pending() == true)
                    {
                        changed = true;
                    }
                    if (_dogs.Apply_Pending() == true)
                    {
                        changed = true;
                    }
                    if (_cats.Apply_Pending() == true)
                    {
                        changed = true;
                    }
                    if (changed == true)
                    {
                        Sync_Commands();
                    }
                }
                catch (Exception ex)
                {
                    // 功能隔离：单元异常不中断内核循环；异常必须出声
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "帧执行异常 ｜ frame=" + frame_index.ToString() + " ｜ " + ex.GetType().Name + ": " + ex.Message);
                }

                long end_ticks = Stopwatch.GetTimestamp();
                long cost_ns = (end_ticks - start_ticks) * 1000000000 / Stopwatch.Frequency;
                lock (_pool_lock)
                {
                    Record_Cost(cost_ns);
                }
                _view_dirty = true;
                if (_probe.Has_Pending() == true)
                {
                    // 探针语义：本帧全部阶段跑完后取值——先聚合本帧画面帧，再打点
                    Publish_Frame_View(frame_index);
                    _probe.Flush(frame_index);
                }
                // [观测帧] 内核逻辑已定，帧末推进观测——耗时分开计
                _session.On_Frame_End();
            }
            finally
            {
                _log_frame_index = null;
                _session.Set_Log_Frame(null);
            }
        }
        /// <summary>
        /// 聚合画面帧——全体已注册单元的 View 按固定顺序拼接，中间不插额外分隔。
        /// </summary>
        /// <param name="frame_index">最近执行的帧号。</param>
        private void Publish_Frame_View(int frame_index)
        {
            if (_view_dirty == false)
            {
                return;
            }
            _view_dirty = false;
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Frame_View);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Frame, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Frame_Index_Key, frame_index.ToString());
            Append_Unit_Views(builder);
            string text = builder.ToString();
            lock (_pool_lock)
            {
                _frame_view = text;
            }
        }

        /// <summary>
        /// 按固定顺序拼接四类单元的 View——state → modal（自底向顶）→ dogs → cats；
        /// 单个单元抛异常只丢它自己那一段并出声，不中断聚合。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        private void Append_Unit_Views(StringBuilder builder)
        {
            try
            {
                _state_table.Append_Views(builder);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "画面帧聚合异常 ｜ state ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
            try
            {
                _modal.Append_Views(builder);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "画面帧聚合异常 ｜ modal ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
            try
            {
                _dogs.Append_Views(builder);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "画面帧聚合异常 ｜ dogs ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
            try
            {
                _cats.Append_Views(builder);
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "画面帧聚合异常 ｜ cats ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>
        /// 内核当前是否已停止——整区打包 / 恢复的门禁（Dispose 排空后同样是停止态，结果仍可读）。
        /// </summary>
        /// <returns>已停止返回 true。</returns>
        private bool Is_Stopped()
        {
            lock (_pool_lock)
            {
                return _state == Keel_Tree.Core_State.Stopped;
            }
        }

        /// <summary>
        /// 是否处于装配期——未释放且未启动时，注册与控制面动作立即生效。
        /// </summary>
        /// <returns>装配期返回 true。</returns>
        private bool Is_Assembly_Phase()
        {
            lock (_pool_lock)
            {
                return _state == Keel_Tree.Core_State.Stopped && _disposed == false;
            }
        }

        /// <summary>
        /// 实例是否已释放。
        /// </summary>
        /// <returns>已释放返回 true。</returns>
        private bool Is_Disposed()
        {
            lock (_pool_lock)
            {
                return _disposed;
            }
        }
        /// <summary>
        /// 内核当前是否处于帧外——整区打包的取点判据：没有帧正在执行。
        /// 帧内取值会撕裂状态，故快照只在帧边界取。
        /// </summary>
        /// <returns>帧外返回 true。</returns>
        private bool Is_Frame_Idle()
        {
            return _log_frame_index == null;
        }
        /// <summary>
        /// 帧末落盘待处理的快照——在帧执行之后调用（此刻帧外，取值不撕裂状态）。
        /// 快照即复原输入：帧号 + 数据区整区文本，落运行目录 snapshot_&lt;帧号&gt;.txt。
        /// </summary>
        /// <param name="frame_index">刚执行完的帧号。</param>
        private void Flush_Snapshot(int frame_index)
        {
            if (_probe.Take_Snapshot_Count() == 0)
            {
                return;
            }
            string pack = _data.Get_Pack();
            Flush_Unit_Id_Watermark();
            _session.Write_Snapshot(frame_index, Build_Units_Text(), pack);
        }
    }
}
