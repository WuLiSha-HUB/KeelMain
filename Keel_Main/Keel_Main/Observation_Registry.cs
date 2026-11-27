using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 观测发现层——把本内核实例登记进观测目录，供 console 跨进程发现。
    /// 写实例卡 `<pid>_<序号>.card` 并定时刷心跳；Dispose 停心跳并删卡。
    /// </summary>
    internal sealed class Observation_Registry : IDisposable
    {
        /// <summary>
        /// 观测目录主根名——Keel 系列用户目录。
        /// </summary>
        private const string Root_Name = Keel_Dirs.Keel_Dir_Root;

        /// <summary>
        /// 观测目录名。
        /// </summary>
        private const string Obs_Dir_Name = Keel_Dirs.Obs_Dir;

        /// <summary>
        /// 心跳间隔（毫秒）。
        /// </summary>
        private const int Heartbeat_Interval_Ms = 1000;

        /// <summary>
        /// 进程内实例序号——同进程多内核实例防撞。
        /// </summary>
        private static int _sequence;

        /// <summary>
        /// 卡文件路径。
        /// </summary>
        private readonly string _card_path;

        /// <summary>
        /// 通道地址。
        /// </summary>
        private readonly string _pipe_name;

        /// <summary>
        /// 进程内登记时刻（Unix 毫秒）。
        /// </summary>
        private readonly long _start_time_ms;

        /// <summary>
        /// 统一出声出口。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 文件 IO——建目录 / 写卡 / 删卡一律经它（IO 单点）。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 心跳定时器。
        /// </summary>
        private Timer? _heartbeat;

        /// <summary>
        /// 心跳失败是否已出声——避免逐秒刷屏。
        /// </summary>
        private bool _heartbeat_failed_reported;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造发现登记——生成实例标识（通道名与卡路径），尚未落盘。
        /// </summary>
        /// <param name="log">统一出声出口。</param>
        /// <param name="file_io">文件 IO——文件访问一律经它（IO 单点）。</param>
        public Observation_Registry(I_Log log, I_File_IO file_io)
        {
            _log = log;
            _file_io = file_io;
            _start_time_ms = Now_Ms();
            int sequence = Interlocked.Increment(ref _sequence);
            string pid_text = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
            string sequence_text = sequence.ToString(CultureInfo.InvariantCulture);
            _pipe_name = "keel_obs_" + pid_text + "_" + sequence_text;
            string dir = Resolve_Dir(_file_io);
            _card_path = Path.Combine(dir, pid_text + "_" + sequence_text + ".card");
        }

        /// <summary>
        /// 卡文件路径。
        /// </summary>
        public string Card_Path
        {
            get
            {
                return _card_path;
            }
        }
        /// <summary>
        /// 通道地址——本实例的命名管道名。
        /// </summary>
        public string Pipe_Name
        {
            get
            {
                return _pipe_name;
            }
        }

        /// <summary>
        /// 开始登记——建目录、写卡、启心跳。
        /// </summary>
        public void Start()
        {
            if (_disposed == true)
            {
                return;
            }
            string? dir = Path.GetDirectoryName(_card_path);
            if (string.IsNullOrEmpty(dir) == false)
            {
                _file_io.Create_Directory(dir);
            }
            Write_Card();
            _heartbeat = new Timer(On_Heartbeat, null, Heartbeat_Interval_Ms, Heartbeat_Interval_Ms);
        }

        /// <summary>
        /// 注销——停心跳并删卡。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            Timer? heartbeat = _heartbeat;
            if (heartbeat != null)
            {
                heartbeat.Dispose();
                _heartbeat = null;
            }
            Try_Delete_Card();
        }

        /// <summary>
        /// 心跳——重写卡刷新心跳时刻。
        /// </summary>
        /// <param name="state">忽略。</param>
        private void On_Heartbeat(object? state)
        {
            if (_disposed == true)
            {
                return;
            }
            try
            {
                Write_Card();
            }
            catch (IOException ex)
            {
                if (_heartbeat_failed_reported == false)
                {
                    _heartbeat_failed_reported = true;
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Observation", "心跳写入失败 ｜ path=" + _card_path + " ｜ " + ex.Message);
                }
            }
        }

        /// <summary>
        /// 写卡——当前身份与时刻落盘。
        /// </summary>
        private void Write_Card()
        {
            Observation_Card card = new Observation_Card();
            card.Pid = Environment.ProcessId;
            card.Process_Name = Resolve_Process_Name();
            card.Start_Time_Ms = _start_time_ms;
            card.Pipe_Name = _pipe_name;
            card.Heartbeat_Ms = Now_Ms();
            _file_io.Write_Durable(_card_path, new UTF8Encoding(false).GetBytes(card.To_Text()));
        }

        /// <summary>
        /// 删卡——失败出声（判死机制兜底清理）。
        /// </summary>
        private void Try_Delete_Card()
        {
            try
            {
                _file_io.Delete(_card_path);
            }
            catch (IOException ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Observation", "实例卡删除失败 ｜ path=" + _card_path + " ｜ " + ex.Message);
            }
        }

        /// <summary>
        /// 解析观测目录——&lt;用户数据目录&gt;/KeelGames/keel_obs。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private static string Resolve_Dir(I_File_IO file_io)
        {
            return Path.Combine(file_io.User_Data_Dir, Root_Name, Obs_Dir_Name);
        }

        /// <summary>
        /// 解析进程名。
        /// </summary>
        /// <returns>进程名。</returns>
        private static string Resolve_Process_Name()
        {
            return Process.GetCurrentProcess().ProcessName;
        }

        /// <summary>
        /// 当前 Unix 毫秒。
        /// </summary>
        /// <returns>毫秒时间戳。</returns>
        private static long Now_Ms()
        {
            return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }
    }
}
