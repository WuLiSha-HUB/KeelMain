using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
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
        /// 内存水位报警阈值（帧数）——5000 万帧 ≈ 2.8 GB。
        /// </summary>
        private const int Pool_Watermark_Value = 50000000;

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
        /// 帧池——由外围系统追加，已写入条目不可改、已执行帧不回收。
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
        /// 内核探针——系统段 -1 的处理者，兼探针账本。
        /// </summary>
        private readonly K_Probe_Log _probe;

        /// <summary>
        /// 内核线程——未启动前为 null（Dispose 后亦置 null）。
        /// </summary>
        private Thread? _core_thread;

        /// <summary>
        /// 水位报警是否已出声——超限只报一次（上升沿），回落后复位。
        /// </summary>
        private bool _watermark_reported;

        /// <summary>
        /// 池内游标——已执行到的帧号，起点 -1。
        /// </summary>
        private int _cursor;

        /// <summary>
        /// 内存水位阈值。
        /// </summary>
        private int _pool_watermark;

        /// <summary>
        /// 上一轮调度耗时（毫秒）——诊断元数据，不进逻辑、不进快照。
        /// </summary>
        private long _frame_cost_ms;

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
        /// 内核日志模块——统一出声出口的实现，兼任日志队列、游标与落盘。
        /// </summary>
        private K_Log _log;
        /// <summary>
        /// 观测模块——挂在内核上的附属模块，帧末运行、对内核只读。
        /// </summary>
        private K_Observation _observation;

        /// <summary>
        /// 构造内核实例——宿主创建后按装配配置注册单元与数据块，再 Start。
        /// </summary>
        /// <param name="observation">是否接入观测网络——每个 new 点显式声明（接入关 = 零观测开销）。</param>
        public K_Core(bool observation)
        {
            _pool_lock = new object();
            _frame_pool = new List<Frame_Row>();
            _wake = new AutoResetEvent(false);
            File_IO file_io = new File_IO();
            _log = new K_Log(file_io, observation);
            file_io.Set_Log(_log);
            _data = new Data_Space(Is_Stopped, _log);
            _cats = new K_Tick_Cats();
            _dogs = new K_Tick_Dogs();
            _state_table = new K_Tick_State();
            _modal = new K_Tick_Modal();
            _commands = new K_Tick_Command(_log);
            _probe = new K_Probe_Log(this, _log);
            _commands.Add(_probe);
            _cursor = -1;
            _pool_watermark = Pool_Watermark_Value;
            _frame_cost_ms = 0;
            _frame_view = string.Empty;
            _view_dirty = false;
            _random_seed = Unset_Seed;
            _no_accept = false;
            _disposed = false;
            _watermark_reported = false;
            _state = Keel_Tree.Core_State.Stopped;
            _observation = new K_Observation(this, _log, observation);
            _observation.Start();
        }

        /// <summary>
        /// 启动内核线程。
        /// </summary>
        /// <param name="seed">随机数种子；空串 / null 映射为 unset。</param>
        /// <returns>启动结果。</returns>
        public Core_Start_Result Start(string seed)
        {
            lock (_pool_lock)
            {
                if (_disposed == true)
                {
                    return Core_Start_Result.Start_FAIL;
                }
                if (_state == Keel_Tree.Core_State.Running)
                {
                    if (string.IsNullOrEmpty(seed) == false && string.Equals(seed, _random_seed, StringComparison.Ordinal) == false)
                    {
                        // 重复启动时新种子被忽略——不报错（报错让调用方多写一层判断），但必须出声
                        _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "重复启动，新种子被忽略 ｜ current=" + _random_seed + " ｜ ignored=" + seed);
                    }
                    return Core_Start_Result.Start_ALREADY;
                }
                if (string.IsNullOrEmpty(seed) == true)
                {
                    _random_seed = Unset_Seed;
                }
                else
                {
                    _random_seed = seed;
                }
                Thread thread = new Thread(Run_Loop);
                thread.IsBackground = true;
                thread.Name = "Keel_Core";
                _core_thread = thread;
                thread.Start();
                _state = Keel_Tree.Core_State.Running;
                _log.Log_Write(Log_Levels.Log_Level_Info, "Keel_Core", "内核启动 ｜ seed=" + _random_seed + " ｜ step_ms=" + Step_Ms_Value.ToString() + " ｜ watermark=" + _pool_watermark.ToString() + " ｜ observation=" + _observation.Enabled.ToString());
                return Core_Start_Result.Start_OK;
            }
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
        /// 观测模块——同程序集可见；通道挂载前读它取最近采集。
        /// </summary>
        internal K_Observation Observation
        {
            get
            {
                return _observation;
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
                    return _frame_pool.Count - _cursor - 1;
                }
            }
        }

        /// <summary>
        /// 内存水位报警阈值。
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
                Check_Watermark();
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
                Check_Watermark();
                _wake.Set();
                return Push_Result.Push_Accepted;
            }
        }

        /// <summary>
        /// 注册 cats 单元——内核未启动时立即生效，运行期在帧末生效。
        /// </summary>
        /// <param name="unit">cats 单元。</param>
        /// <returns>单元句柄。</returns>
        public Tick_Handle Register_Cats(I_Cats_Unit unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException("unit", "cats 单元不可为 null");
            }
            bool immediate;
            lock (_pool_lock)
            {
                immediate = _state == Keel_Tree.Core_State.Stopped;
            }
            return _cats.Add(unit, immediate);
        }

        /// <summary>
        /// 登记命令处理者——按系统段唯一，只允许装配期（内核未启动）登记。
        /// </summary>
        /// <param name="handler">命令处理者。</param>
        /// <returns>控制面结果。</returns>
        public Control_Result Register_Command(I_Command_Handler handler)
        {
            if (handler == null)
            {
                return Control_Result.Control_Fail_Invalid;
            }
            if (handler.System_Id == Probe_Ids.Probe_System_Id)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "命令处理者登记被拒 ｜ 系统层保留给内核探针 ｜ system=" + handler.System_Id.ToString());
                return Control_Result.Control_Fail_Invalid;
            }
            if (Is_Assembly_Phase() == false)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "命令处理者登记被拒 ｜ 只允许装配期登记 ｜ system=" + handler.System_Id.ToString());
                return Control_Result.Control_Fail_Invalid;
            }
            if (_commands.Add(handler) == false)
            {
                return Control_Result.Control_Fail_Duplicate;
            }
            return Control_Result.Control_OK;
        }

        /// <summary>
        /// 按句柄注销单元——适用于 cats / dogs 两类。
        /// modal 只允许经 <see cref="Modal_Pop"/> 出栈，state 靠 <see cref="State_Set"/> 替换。
        /// </summary>
        /// <param name="handle">单元句柄。</param>
        /// <returns>已排入注销队列返回 true；句柄无效或不存在返回 false。</returns>
        public bool Unregister(Tick_Handle handle)
        {
            if (handle.Handle_Id <= 0)
            {
                return false;
            }
            if (_cats.Remove(handle) == true)
            {
                return true;
            }
            return _dogs.Remove(handle);
        }

        /// <summary>
        /// 注册 dogs 单元——内核未启动时立即生效，运行期在帧末生效。
        /// </summary>
        /// <param name="unit">dogs 单元。</param>
        /// <returns>单元句柄。</returns>
        public Tick_Handle Register_Dogs(I_Dogs_Unit unit)
        {
            if (unit == null)
            {
                throw new ArgumentNullException("unit", "dogs 单元不可为 null");
            }
            bool immediate = Is_Assembly_Phase();
            return _dogs.Add(unit, immediate);
        }

        /// <summary>
        /// 设当前 state 单元——单层替换；本帧仍完整执行旧态、帧末换人、下一帧新态接管。
        /// </summary>
        /// <param name="unit">state 单元。</param>
        /// <returns>控制面结果。</returns>
        public Control_Result State_Set(I_State_Unit unit)
        {
            if (unit == null)
            {
                return Control_Result.Control_Fail_Invalid;
            }
            bool immediate = Is_Assembly_Phase();
            if (immediate == false && Is_Disposed() == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "state 设置被拒 ｜ 实例已释放");
                return Control_Result.Control_Fail_Invalid;
            }
            _state_table.Set(unit, immediate);
            return Control_Result.Control_OK;
        }

        /// <summary>
        /// 压入 modal 单元——本帧仍执行旧栈顶、帧末压入、下一帧新栈顶接管。
        /// </summary>
        /// <param name="unit">modal 单元。</param>
        /// <returns>控制面结果。</returns>
        public Control_Result Modal_Push(I_Modal_Unit unit)
        {
            if (unit == null)
            {
                return Control_Result.Control_Fail_Invalid;
            }
            bool immediate = Is_Assembly_Phase();
            if (immediate == false && Is_Disposed() == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "modal 压栈被拒 ｜ 实例已释放");
                return Control_Result.Control_Fail_Invalid;
            }
            _modal.Push(unit, immediate);
            return Control_Result.Control_OK;
        }

        /// <summary>
        /// 弹出 modal 栈顶——本帧仍执行栈顶、帧末弹出；栈空即拒绝。
        /// </summary>
        /// <returns>栈空返回 Control_Fail_Empty；否则返回 Control_OK。</returns>
        public Control_Result Modal_Pop()
        {
            if (_modal.Pop() == false)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "modal 弹栈被拒 ｜ 栈为空");
                return Control_Result.Control_Fail_Empty;
            }
            return Control_Result.Control_OK;
        }

        /// <summary>
        /// 重要参数快照——单段 Core，七字段固定顺序。
        /// </summary>
        /// <returns>规范化串。</returns>
        public string Get_Core_Info()
        {
            string run_state;
            int frame_index;
            int pending_count;
            int pool_watermark;
            long frame_cost_ms;
            string random_seed;
            lock (_pool_lock)
            {
                run_state = _state.ToString();
                frame_index = _cursor;
                pending_count = _frame_pool.Count - _cursor - 1;
                pool_watermark = _pool_watermark;
                frame_cost_ms = _frame_cost_ms;
                random_seed = _random_seed;
            }
            StringBuilder builder = new StringBuilder();
            K_Text.Append_Version_Head(builder, Format_Keys.Kind_Core_Info);
            K_Text.Append_Title(builder, Format_Keys.Title_Core, string.Empty);
            K_Text.Append_Safe_Value(builder, "Run_State", run_state, _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Frame_Index", frame_index.ToString(), _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Pending_Count", pending_count.ToString(), _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Pool_Watermark", pool_watermark.ToString(), _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Step_Ms", Step_Ms_Value.ToString(), _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Frame_Cost_Ms", frame_cost_ms.ToString(), _log, "Keel_Core");
            K_Text.Append_Safe_Value(builder, "Random_Seed", random_seed, _log, "Keel_Core");
            return builder.ToString();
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

        /// <summary>优雅关闭：封闭帧入口 → 唤醒 → 排空队列（逐帧执行完）→ 退出内核线程 → 退场宽限期（接入开时保留通道与实例卡 2000 ms，给 console 一个拉取窗口）→ 停观察面与日志。宽限期为固定时长，其余环节不设超时——某帧卡死属业务缺陷，由日志暴露。</summary>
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
            // [段3] 退场宽限期——通道与实例卡仍存活，给 console 一个拉取窗口
            if (_observation.Enabled == true)
            {
                Thread.Sleep(Shutdown_Grace_Ms);
            }
            // [段4] 停观察面与日志——日志在此做最后一次全量落盘
            _observation.Dispose();
            _log.Dispose();
            _wake.Dispose();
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
                    if (next < _frame_pool.Count)
                    {
                        _cursor = next;
                        row = _frame_pool[next];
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
                    continue;
                }
                // 池已吃空——一轮调度结束，发布画面帧后阻塞等待
                Publish_Frame_View(_cursor);
                _wake.WaitOne();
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

            Frame_Span span = new Frame_Span(frame_index, Step_Ms_Value, row, _data);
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
                // [段4] End——注册 / 注销 / 态与栈变更生效
                _state_table.Apply_Pending();
                _modal.Apply_Pending();
                _dogs.Apply_Pending();
                _cats.Apply_Pending();
            }
            catch (Exception ex)
            {
                // 功能隔离：单元异常不中断内核循环；异常必须出声（日志端口定案前暂用 Trace）
                _log.Log_Write(Log_Levels.Log_Level_Err, "Keel_Core", "帧执行异常 ｜ frame=" + frame_index.ToString() + " ｜ " + ex.GetType().Name + ": " + ex.Message);
            }

            long end_ticks = Stopwatch.GetTimestamp();
            long cost_ms = (end_ticks - start_ticks) * 1000 / Stopwatch.Frequency;
            lock (_pool_lock)
            {
                _frame_cost_ms = cost_ms;
            }
            _view_dirty = true;
            if (_probe.Has_Pending() == true)
            {
                // 探针语义：本帧全部阶段跑完后取值——先聚合本帧画面帧，再打点
                Publish_Frame_View(frame_index);
                _probe.Flush(frame_index);
            }
            // [观测帧] 内核逻辑已定，帧末推进观测——耗时分开计
            _observation.On_Frame_End();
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
            K_Text.Append_Version_Head(builder, Format_Keys.Kind_Frame_View);
            K_Text.Append_Title(builder, Format_Keys.Title_Frame, string.Empty);
            K_Text.Append_Value(builder, Format_Keys.Frame_Index_Key, frame_index.ToString());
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
        /// 水位检查——超限时出声一次（上升沿报警），回落后复位。
        /// 调用方须持有 _pool_lock；出声通道在日志端口定案前暂用 Trace（诊断监听器可见）。
        /// </summary>
        private void Check_Watermark()
        {
            if (_frame_pool.Count > _pool_watermark)
            {
                if (_watermark_reported == false)
                {
                    _watermark_reported = true;
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Core", "帧池超内存水位 ｜ count=" + _frame_pool.Count.ToString() + " ｜ watermark=" + _pool_watermark.ToString());
                }
            }
            else
            {
                _watermark_reported = false;
            }
        }
    }
}
