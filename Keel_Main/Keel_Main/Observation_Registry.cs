using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 观测发现层——把本内核实例登记进观测目录，供 console 跨进程发现。
    /// 启动写一次实例卡 `<pid>_<序号>.card`，Dispose 删卡；卡只是发现信息（去哪连），
    /// 活性由消费侧按本机进程表判定（同机同用户，不做远端假设）。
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
        /// 进程启动时刻（Unix 毫秒）——与 Pid 合判进程身份。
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
            _start_time_ms = Process_Start_Time_Ms();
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
        /// 开始登记——建目录并写一次卡（写入侧只写一次，活性归消费侧判定）。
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
        }

        /// <summary>
        /// 注销——删卡（正常退出路径；被强杀留下的残留卡由 console 按本机进程表判定后清理）。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            Try_Delete_Card();
        }

        /// <summary>
        /// 写卡——当前身份落盘（覆盖写：进程 ID 复用时同名残留卡须可覆盖）。
        /// </summary>
        private void Write_Card()
        {
            Observation_Card card = new Observation_Card();
            card.Pid = Environment.ProcessId;
            card.Process_Name = Resolve_Process_Name();
            card.Start_Time_Ms = _start_time_ms;
            card.Pipe_Name = _pipe_name;
            _file_io.Write_Text(_card_path, card.To_Text());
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
        /// 取本进程启动时刻（Unix 毫秒）——与 Pid 合判进程身份，防进程 ID 复用。
        /// </summary>
        /// <returns>启动时刻毫秒戳。</returns>
        private static long Process_Start_Time_Ms()
        {
            return new DateTimeOffset(Process.GetCurrentProcess().StartTime).ToUnixTimeMilliseconds();
        }
    }
}
