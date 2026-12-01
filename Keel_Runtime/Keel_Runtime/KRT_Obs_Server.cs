using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 观测通道——命名管道服务端:应答 console 的请求（拉三串 / 切 debug / 拉日志）。
    /// 协议为观测面自有行文本（不进 <c>I_Core</c>）；一次一个连接，会话串行。
    /// </summary>
    public sealed class KRT_Obs_Server : IDisposable
    {
        /// <summary>
        /// 取数来源——观测模块提供四类输出。
        /// </summary>
        private readonly KRT_Observation _observation;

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
        public KRT_Obs_Server(KRT_Observation observation, I_Log log, string pipe_name)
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
                        _log.Log_Write(Log_Levels.Log_Level_Warn, "Keel_Observation", "通道监听失败 ｜ pipe=" + _pipe_name + " ｜ " + ex.Message);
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
                        string command = Resolve_Command(line);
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
        /// 解析命令行——规范形态为「Command:命令名[|参数]」；非该形态的行不构成请求。
        /// </summary>
        /// <param name="line">原始行。</param>
        /// <returns>命令值（含参数，以多值分隔符连接）；非法行返回空串。</returns>
        private static string Resolve_Command(string line)
        {
            string text = line.Trim();
            string prefix = Format_Keys.Command_Key + Format_Keys.Key_Value_Separator.ToString();
            if (text.StartsWith(prefix, StringComparison.Ordinal) == false)
            {
                return string.Empty;
            }
            return text.Substring(prefix.Length).Trim();
        }

        /// <summary>
        /// 按命令取应答正文。
        /// </summary>
        /// <param name="command">命令原文。</param>
        /// <returns>应答正文。</returns>
        private string Respond(string command)
        {
            int sep = command.IndexOf(Format_Keys.Value_Separator);
            string name = command;
            string argument = string.Empty;
            if (sep >= 0)
            {
                name = command.Substring(0, sep);
                argument = command.Substring(sep + 1);
            }
            if (string.Equals(name, "Pull_Core", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Core();
            }
            if (string.Equals(name, "Pull_Space", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Space();
            }
            if (string.Equals(name, "Pull_Frame", StringComparison.Ordinal) == true)
            {
                return _observation.Pull_Frame();
            }
            if (string.Equals(name, "Pull_Latest", StringComparison.Ordinal) == true)
            {
                return _observation.Get_Latest();
            }
            if (string.Equals(name, "Pull_Logs", StringComparison.Ordinal) == true)
            {
                return Build_Logs_Body();
            }
            if (string.Equals(name, "Get_Status", StringComparison.Ordinal) == true)
            {
                return Build_Status();
            }
            if (string.Equals(name, "Set_Debug", StringComparison.Ordinal) == true)
            {
                return Apply_Debug(argument);
            }
            return Build_Fail_Body("未知命令 ｜ " + command);
        }
        /// <summary>
        /// 组装日志拉取正文——日志标题 + 计数 + 条目行。
        /// </summary>
        /// <returns>正文（不含版本头与结束哨兵）。</returns>
        private string Build_Logs_Body()
        {
            int count;
            string lines = _observation.Pull_Logs(out count);
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Title(builder, Format_Keys.Title_Log, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Entry_Count_Key, count.ToString(CultureInfo.InvariantCulture));
            if (count > 0)
            {
                builder.Append(lines);
            }
            return builder.ToString();
        }
        /// <summary>
        /// 组装失败回执正文——结果标题 + 状态 + 细节（细节经保留字符替换）。
        /// </summary>
        /// <param name="detail">细节文本。</param>
        /// <returns>正文（不含版本头与结束哨兵）。</returns>
        private static string Build_Fail_Body(string detail)
        {
            return Build_Result_Body("Fail", detail);
        }

        /// <summary>
        /// 组装状态正文。
        /// </summary>
        /// <returns>状态串。</returns>
        private string Build_Status()
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Title(builder, Format_Keys.Title_Status, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Enabled_Key, Bool_Text(_observation.Enabled));
            KRT_Text.Append_Value(builder, Format_Keys.Debug_Key, Bool_Text(_observation.Debug_Mode));
            KRT_Text.Append_Value(builder, Format_Keys.Cost_Ms_Key, _observation.Observation_Cost_Ms.ToString(CultureInfo.InvariantCulture));
            return builder.ToString();
        }
        /// <summary>
        /// 布尔值的规范落法——标题与值面一律小写 <c>true</c> / <c>false</c>。
        /// </summary>
        /// <param name="value">布尔值。</param>
        /// <returns>规范文本。</returns>
        private static string Bool_Text(bool value)
        {
            if (value == true)
            {
                return "true";
            }
            return "false";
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
                return Build_Result_Body("OK", string.Empty);
            }
            if (string.Equals(value, "0", StringComparison.Ordinal) == true)
            {
                _observation.Debug_Mode = false;
                return Build_Result_Body("OK", string.Empty);
            }
            return Build_Fail_Body("Set_Debug 参数须为 0 或 1");
        }
        /// <summary>
        /// 组装结果回执正文——结果标题 + 状态 + 细节（各段经保留字符替换）。
        /// </summary>
        /// <param name="status">状态文本（OK / Fail）。</param>
        /// <param name="detail">细节文本；空串即空值行。</param>
        /// <returns>正文（不含版本头与结束哨兵）。</returns>
        private static string Build_Result_Body(string status, string detail)
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Title(builder, Format_Keys.Title_Result, string.Empty);
            string safe_status = KRT_Format_Chars.Sanitize(status, out _);
            KRT_Text.Append_Value(builder, Format_Keys.Status_Key, safe_status);
            string safe_detail = KRT_Format_Chars.Sanitize(detail, out _);
            KRT_Text.Append_Value(builder, Format_Keys.Detail_Key, safe_detail);
            return builder.ToString();
        }

        /// <summary>
        /// 写一块应答——正文 + 结束哨兵行。
        /// </summary>
        /// <param name="writer">会话写入器。</param>
        /// <param name="body">应答正文。</param>
        private static void Write_Response(StreamWriter writer, string body)
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Response);
            if (body != null && body.Length > 0)
            {
                builder.Append(body);
            }
            KRT_Text.Append_Title(builder, Format_Keys.Title_End, string.Empty);
            writer.Write(builder.ToString());
        }
    }
}
