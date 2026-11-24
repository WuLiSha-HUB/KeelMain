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
        /// 每轮调度最多执行的帧数——吃完让出，避免独占线程。
        /// </summary>
        private const int Max_Frames_Per_Round = 64;

        /// <summary>
        /// 空种子映射值——内核不自造随机、不读时钟。
        /// </summary>
        private const string Unset_Seed = "unset";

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
        /// 构造内核实例——宿主创建后按装配配置注册单元与数据块，再 Start。
        /// </summary>
        public K_Core()
        {
            _pool_lock = new object();
            _frame_pool = new List<Frame_Row>();
            _wake = new AutoResetEvent(false);
            _data = new Data_Space();
            _cats = new K_Tick_Cats();
            _cursor = -1;
            _pool_watermark = Pool_Watermark_Value;
            _frame_cost_ms = 0;
            _random_seed = Unset_Seed;
            _no_accept = false;
            _disposed = false;
            _watermark_reported = false;
            _state = Keel_Tree.Core_State.Stopped;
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
                        Trace.TraceWarning("Keel_Core | 重复启动，新种子被忽略 | current=" + _random_seed + " | ignored=" + seed);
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
                return Core_Start_Result.Start_OK;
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
        /// 按句柄注销单元。
        /// </summary>
        /// <param name="handle">单元句柄。</param>
        /// <returns>已排入注销队列返回 true；句柄无效或不存在返回 false。</returns>
        public bool Unregister(Tick_Handle handle)
        {
            if (handle.Handle_Id <= 0)
            {
                return false;
            }
            return _cats.Remove(handle);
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
            builder.Append("————Core——————\n");
            builder.Append("Run_State：");
            builder.Append(run_state);
            builder.Append("\n");
            builder.Append("Frame_Index：");
            builder.Append(frame_index.ToString());
            builder.Append("\n");
            builder.Append("Pending_Count：");
            builder.Append(pending_count.ToString());
            builder.Append("\n");
            builder.Append("Pool_Watermark：");
            builder.Append(pool_watermark.ToString());
            builder.Append("\n");
            builder.Append("Step_Ms：");
            builder.Append(Step_Ms_Value.ToString());
            builder.Append("\n");
            builder.Append("Frame_Cost_Ms：");
            builder.Append(frame_cost_ms.ToString());
            builder.Append("\n");
            builder.Append("Random_Seed：");
            builder.Append(random_seed);
            builder.Append("\n");
            return builder.ToString();
        }

        /// <summary>
        /// 优雅关闭：拒收 → 唤醒 → 排空队列（逐帧执行完）→ 退出内核线程 → 释放。
        /// 同步返回，不设超时——某帧卡死属业务缺陷，由日志暴露。
        /// </summary>
        public void Dispose()
        {
            Thread? thread;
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
            if (thread != null)
            {
                thread.Join();
            }
            lock (_pool_lock)
            {
                _state = Keel_Tree.Core_State.Stopped;
                _core_thread = null;
            }
            _wake.Dispose();
        }

        /// <summary>
        /// 内核线程主循环——池内有帧就执行，无帧就等待；关闭流程开始且池已排空即退出。
        /// </summary>
        private void Run_Loop()
        {
            int consumed = 0;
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
                    consumed = consumed + 1;
                    if (consumed >= Max_Frames_Per_Round)
                    {
                        consumed = 0;
                        Thread.Yield();
                    }
                    continue;
                }
                _wake.WaitOne();
            }
        }

        /// <summary>
        /// 执行一帧——五段帧内阶段中当前已接入 Cats 与 End（Dispatch / Exclusive / Dogs 待后续接入）。
        /// </summary>
        /// <param name="frame_index">本帧的事实帧号。</param>
        /// <param name="row">本帧指令集。</param>
        private void Execute_Frame(int frame_index, Frame_Row row)
        {
            long start_ticks = Stopwatch.GetTimestamp();

            Frame_Span span = new Frame_Span(frame_index, Step_Ms_Value, row, _data);
            try
            {
                _cats.Tick(span);
                _cats.Apply_Pending();
            }
            catch (Exception ex)
            {
                // 功能隔离：单元异常不中断内核循环；异常必须出声（日志端口定案前暂用 Trace）
                Trace.TraceError("Keel_Core | 帧执行异常 | frame=" + frame_index.ToString() + " | " + ex.GetType().Name + ": " + ex.Message);
            }

            long end_ticks = Stopwatch.GetTimestamp();
            long cost_ms = (end_ticks - start_ticks) * 1000 / Stopwatch.Frequency;
            lock (_pool_lock)
            {
                _frame_cost_ms = cost_ms;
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
                    Trace.TraceWarning("Keel_Core | 帧池超内存水位 | count=" + _frame_pool.Count.ToString() + " | watermark=" + _pool_watermark.ToString());
                }
            }
            else
            {
                _watermark_reported = false;
            }
        }
    }
}
