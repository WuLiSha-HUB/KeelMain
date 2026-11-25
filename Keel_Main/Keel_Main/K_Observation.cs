using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Keel_Main
{
    /// <summary>
    /// 观测模块——挂在 <see cref="K_Core"/> 上的附属模块，帧末运行、对内核只读。
    /// 接入开时按 debug 深度采集观测输出、接管内核日志、发布实例卡并开观测通道。
    /// </summary>
    internal sealed class K_Observation : IDisposable
    {
        /// <summary>
        /// 静默态采集间隔（帧）——debug 关时每 N 帧取一次简报。
        /// </summary>
        private const int Idle_Interval = 10;

        /// <summary>
        /// 日志缓冲容量——超出丢最早（保留最后一批）。
        /// </summary>
        private const int Max_Log_Count = 512;

        /// <summary>
        /// 所属内核——采集数据的来源（只读）。
        /// </summary>
        private readonly K_Core _core;

        /// <summary>
        /// 是否接入观测网络——接入关时帧末直接返回，零采集开销。
        /// </summary>
        private readonly bool _enabled;

        /// <summary>
        /// 发现层登记——接入关时为 null。
        /// </summary>
        private readonly Observation_Registry? _registry;

        /// <summary>
        /// 观测通道服务端——接入关时为 null。
        /// </summary>
        private readonly Observation_Server? _server;

        /// <summary>
        /// 日志环形缓冲——接管内核日志后按序累积。
        /// </summary>
        private readonly List<string> _log_buffer;

        /// <summary>
        /// 日志缓冲互斥锁。
        /// </summary>
        private readonly object _log_lock;

        /// <summary>
        /// debug 深度——关（默认）时静默采集，开时每帧采集。
        /// </summary>
        private bool _debug_mode;

        /// <summary>
        /// 已推进的观测帧计数——静默态按它取模。
        /// </summary>
        private int _frame_count;

        /// <summary>
        /// 最近一次观测帧耗时（毫秒）——与内核帧耗时分开计。
        /// </summary>
        private long _cost_ms;

        /// <summary>
        /// 最近一次采集的观测输出。
        /// </summary>
        private string _latest;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造观测模块——只做字段初始化，副作用留给 <see cref="Start"/>。
        /// </summary>
        /// <param name="core">所属内核（只读来源）。</param>
        /// <param name="enabled">是否接入观测网络。</param>
        public K_Observation(K_Core core, bool enabled)
        {
            _core = core;
            _enabled = enabled;
            _debug_mode = false;
            _frame_count = 0;
            _cost_ms = 0;
            _latest = string.Empty;
            _disposed = false;
            _log_buffer = new List<string>();
            _log_lock = new object();
            if (enabled == true)
            {
                _registry = new Observation_Registry(core.Log);
                _server = new Observation_Server(this, core.Log, _registry.Pipe_Name);
            }
        }

        /// <summary>
        /// 是否接入观测网络。
        /// </summary>
        public bool Enabled
        {
            get
            {
                return _enabled;
            }
        }

        /// <summary>
        /// debug 深度——帧边界切换；静默态每 10 帧采集，开态每帧采集。
        /// </summary>
        public bool Debug_Mode
        {
            get
            {
                return _debug_mode;
            }
            set
            {
                _debug_mode = value;
            }
        }

        /// <summary>
        /// 最近一次观测帧耗时（毫秒）——与内核帧耗时分开计。
        /// </summary>
        public long Observation_Cost_Ms
        {
            get
            {
                return _cost_ms;
            }
        }

        /// <summary>
        /// 发现层登记——接入关时为 null。
        /// </summary>
        internal Observation_Registry? Registry
        {
            get
            {
                return _registry;
            }
        }

        /// <summary>
        /// 启动观测——接管内核日志、发布实例卡、开观测通道；接入关时不做任何事。
        /// </summary>
        internal void Start()
        {
            if (_enabled == false || _disposed == true)
            {
                return;
            }
            _core.Log.Set_Sink(On_Log);
            Observation_Registry? registry = _registry;
            if (registry != null)
            {
                registry.Start();
            }
            Observation_Server? server = _server;
            if (server != null)
            {
                server.Start();
            }
        }

        /// <summary>
        /// 帧末推进——内核帧执行完成后调用；接入关时直接返回。
        /// </summary>
        public void On_Frame_End()
        {
            if (_enabled == false)
            {
                return;
            }
            long start = Stopwatch.GetTimestamp();
            _frame_count = _frame_count + 1;
            if (_debug_mode == true)
            {
                _latest = Collect_All();
            }
            else if ((_frame_count % Idle_Interval) == 0)
            {
                _latest = _core.Get_Core_Info();
            }
            _cost_ms = Elapsed_Ms(start);
        }

        /// <summary>
        /// 读最近一次采集的观测输出。
        /// </summary>
        /// <returns>观测输出全文；尚未采集时为空串。</returns>
        public string Get_Latest()
        {
            return _latest;
        }

        /// <summary>
        /// 拉内核参数快照。
        /// </summary>
        /// <returns>Core Info 串。</returns>
        internal string Pull_Core()
        {
            return _core.Get_Core_Info();
        }

        /// <summary>
        /// 拉数据区台账。
        /// </summary>
        /// <returns>Space Info 串。</returns>
        internal string Pull_Space()
        {
            return _core.Data.Get_Space_Info();
        }

        /// <summary>
        /// 拉画面帧。
        /// </summary>
        /// <returns>Frame View 串。</returns>
        internal string Pull_Frame()
        {
            return _core.Get_Frame_View();
        }

        /// <summary>
        /// 拉已接管的日志缓冲。
        /// </summary>
        /// <returns>日志全文（一行一条）。</returns>
        internal string Pull_Logs()
        {
            lock (_log_lock)
            {
                System.Text.StringBuilder builder = new System.Text.StringBuilder();
                for (int i = 0; i < _log_buffer.Count; i = i + 1)
                {
                    builder.Append(_log_buffer[i]);
                    builder.Append("\n");
                }
                return builder.ToString();
            }
        }

        /// <summary>
        /// 注销——停通道、恢复日志出口、删实例卡。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            Observation_Server? server = _server;
            if (server != null)
            {
                server.Dispose();
            }
            _core.Log.Set_Sink(null);
            Observation_Registry? registry = _registry;
            if (registry != null)
            {
                registry.Dispose();
            }
        }

        /// <summary>
        /// 日志接收端——诊断级在 debug 关时截断，其余入环形缓冲。
        /// </summary>
        /// <param name="level">日志级别。</param>
        /// <param name="message">消息全文。</param>
        private void On_Log(Log_Level level, string message)
        {
            if (level == Log_Level.Diagnostic && _debug_mode == false)
            {
                return;
            }
            lock (_log_lock)
            {
                _log_buffer.Add(message);
                if (_log_buffer.Count > Max_Log_Count)
                {
                    _log_buffer.RemoveAt(0);
                }
            }
        }

        /// <summary>
        /// 采集全部三类观测输出——debug 开态每帧调用。
        /// </summary>
        /// <returns>Core Info + Space Info + Frame View 拼接。</returns>
        private string Collect_All()
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.Append(Pull_Core());
            builder.Append(Pull_Space());
            builder.Append(Pull_Frame());
            return builder.ToString();
        }

        /// <summary>
        /// 取自某时间戳起的毫秒耗时。
        /// </summary>
        /// <param name="start_ticks">起始时间戳。</param>
        /// <returns>毫秒数（截断）。</returns>
        private static long Elapsed_Ms(long start_ticks)
        {
            long elapsed = Stopwatch.GetTimestamp() - start_ticks;
            return (elapsed * 1000) / Stopwatch.Frequency;
        }
    }
}
