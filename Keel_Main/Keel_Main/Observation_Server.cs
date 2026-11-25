using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 观测通道——命名管道服务端：应答 console 的请求（拉三串 / 切 debug / 拉日志）。
    /// 协议为观测面自有行文本（不进 <c>I_Core</c>）；一次一个连接，会话串行。
    /// </summary>
    internal sealed class Observation_Server : IDisposable
    {
        /// <summary>
        /// 请求块结束哨兵行。
        /// </summary>
        private const string End_Marker = "__END__";

        /// <summary>
        /// 取数来源——观测模块提供四类输出。
        /// </summary>
        private readonly K_Observation _observation;

        /// <summary>
        /// 统一出声出口。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 命名管道名。
        /// </summary>
        private readonly string _pipe_name;

        /// <summary>
        /// 取消令牌——Dispose 时中断阻塞等待。
        /// </summary>
        private readonly CancellationTokenSource _cancel;

        /// <summary>
        /// 监听线程。
        /// </summary>
        private Thread? _thread;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造通道服务端——尚未开始监听。
        /// </summary>
        /// <param name="observation">取数来源。</param>
        /// <param name="log">统一出声出口。</param>
        /// <param name="pipe_name">命名管道名。</param>
        public Observation_Server(K_Observation observation, I_Log log, string pipe_name)
        {
            _observation = observation;
            _log = log;
            _pipe_name = pipe_name;
            _cancel = new CancellationTokenSource();
        }

        /// <summary>
        /// 命名管道名。
        /// </summary>
        public string Pipe_Name
        {
            get
            {
                return _pipe_name;
            }
        }

        /// <summary>
        /// 开始监听——后台线程串行接受连接。
        /// </summary>
        public void Start()
        {
            if (_disposed == true)
            {
                return;
            }
            _thread = new Thread(Server_Loop);
            _thread.IsBackground = true;
            _thread.Name = "Keel_Observation";
            _thread.Start();
        }

        /// <summary>
        /// 停止监听——取消等待、回收线程。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            _cancel.Cancel();
            Thread? thread = _thread;
            if (thread != null)
            {
                thread.Join(2000);
                _thread = null;
            }
            _cancel.Dispose();
        }

        /// <summary>
        /// 监听循环——建管道、等连接、处理会话；释放时退出。
        /// </summary>
        private void Server_Loop()
        {
            while (_disposed == false)
            {
                NamedPipeServerStream? pipe = null;
                try
                {
                    pipe = new NamedPipeServerStream(_pipe_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None);
                    pipe.WaitForConnectionAsync(_cancel.Token).GetAwaiter().GetResult();
                }
                catch (OperationCanceledException)
                {
                    if (pipe != null)
                    {
                        pipe.Dispose();
                    }
                    break;
                }
                catch (IOException ex)
                {
                    if (_disposed == false)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Observation", "通道监听失败 | pipe=" + _pipe_name + " | " + ex.Message);
                    }
                    if (pipe != null)
                    {
                        pipe.Dispose();
                    }
                    continue;
                }
                Handle_Session(pipe);
            }
        }

        /// <summary>
        /// 处理一次连接——逐行读命令、逐条回应，直到客户端断开或 Quit。
        /// </summary>
        /// <param name="pipe">已连接的管道。</param>
        private void Handle_Session(NamedPipeServerStream pipe)
        {
            try
            {
                UTF8Encoding encoding = new UTF8Encoding(false);
                using (StreamReader reader = new StreamReader(pipe, encoding, false, 1024, true))
                using (StreamWriter writer = new StreamWriter(pipe, encoding, 1024, true))
                {
                    writer.NewLine = "\n";
                    writer.AutoFlush = true;
                    while (_disposed == false)
                    {
                        string? line = reader.ReadLine();
                        if (line == null)
                        {
                            break;
                        }
                        string command = line.Trim();
                        if (command.Length == 0)
                        {
                            continue;
                        }
                        if (string.Equals(command, "Quit", StringComparison.Ordinal) == true)
                        {
                            break;
                        }
                        Write_Response(writer, Respond(command));
                    }
                }
            }
            catch (IOException)
            {
                // 客户端断开（正常或强制）属会话结束，不是内核异常——不出声，只收尾
                pipe.Dispose();
            }
            finally
            {
                pipe.Dispose();
            }
        }

        /// <summary>
        /// 按命令取应答正文。
        /// </summary>
        /// <param name="command">命令原文。</param>
        /// <returns>应答正文。</returns>
        private string Respond(string command)
        {
            if (string.Equals(command, "Pull_Core", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Core();
            }
            if (string.Equals(command, "Pull_Space", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Space();
            }
            if (string.Equals(command, "Pull_Frame", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Frame();
            }
            if (string.Equals(command, "Pull_Latest", StringComparison.Ordinal) == true)
            {
                return _observation.Get_Latest();
            }
            if (string.Equals(command, "Pull_Logs", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Logs();
            }
            if (string.Equals(command, "Get_Status", StringComparison.Ordinal) == true)
            {
                return Build_Status();
            }
            if (command.StartsWith("Set_Debug ", StringComparison.Ordinal) == true)
            {
                return Apply_Debug(command.Substring("Set_Debug ".Length).Trim());
            }
            return "ERR：未知命令 | " + command + "\n";
        }

        /// <summary>
        /// 组装状态正文。
        /// </summary>
        /// <returns>状态串。</returns>
        private string Build_Status()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Enabled：");
            builder.Append(_observation.Enabled.ToString());
            builder.Append("\n");
            builder.Append("Debug：");
            builder.Append(_observation.Debug_Mode.ToString());
            builder.Append("\n");
            builder.Append("Cost_Ms：");
            builder.Append(_observation.Observation_Cost_Ms.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            return builder.ToString();
        }

        /// <summary>
        /// 应用 debug 开关。
        /// </summary>
        /// <param name="value">参数值（1 开 / 0 关）。</param>
        /// <returns>应答正文。</returns>
        private string Apply_Debug(string value)
        {
            if (string.Equals(value, "1", StringComparison.Ordinal) == true)
            {
                _observation.Debug_Mode = true;
                return "OK\n";
            }
            if (string.Equals(value, "0", StringComparison.Ordinal) == true)
            {
                _observation.Debug_Mode = false;
                return "OK\n";
            }
            return "ERR：Set_Debug 参数须为 0 或 1\n";
        }

        /// <summary>
        /// 写一块应答——正文 + 结束哨兵行。
        /// </summary>
        /// <param name="writer">会话写入器。</param>
        /// <param name="body">应答正文。</param>
        private static void Write_Response(StreamWriter writer, string body)
        {
            writer.Write(body);
            if (body.Length > 0 && body.EndsWith("\n", StringComparison.Ordinal) == false)
            {
                writer.Write("\n");
            }
            writer.Write(End_Marker);
            writer.Write("\n");
        }
    }
}
