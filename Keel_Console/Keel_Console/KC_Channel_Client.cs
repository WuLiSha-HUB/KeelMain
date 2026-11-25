using System;
using System.IO;
using System.IO.Pipes;
using System.Text;

namespace Keel_Console
{
    /// <summary>
    /// 观测通道客户端——连命名管道、发命令、读响应块。
    /// 协议常量在 console 侧复述（观测面自有协议，不在 Kernel 契约面）。
    /// </summary>
    internal static class KC_Channel_Client
    {
        /// <summary>
        /// 响应块结束哨兵行。
        /// </summary>
        private const string End_Marker = "__END__";

        /// <summary>
        /// 无新增日志时的拉取应答——与服务端成对。
        /// </summary>
        public const string No_New_Marker = "NO_NEW";
        /// <summary>
        /// 状态响应里的详细模式行前缀。
        /// </summary>
        private const string Status_Debug_Prefix = "Debug：";

        /// <summary>
        /// 拉内核参数快照。
        /// </summary>
        public const string Command_Pull_Core = "Pull_Core";

        /// <summary>
        /// 拉数据区台账。
        /// </summary>
        public const string Command_Pull_Space = "Pull_Space";

        /// <summary>
        /// 拉画面帧。
        /// </summary>
        public const string Command_Pull_Frame = "Pull_Frame";

        /// <summary>
        /// 拉最近一次采集。
        /// </summary>
        public const string Command_Pull_Latest = "Pull_Latest";

        /// <summary>
        /// 拉日志缓冲。
        /// </summary>
        public const string Command_Pull_Logs = "Pull_Logs";

        /// <summary>
        /// 查询状态。
        /// </summary>
        public const string Command_Get_Status = "Get_Status";

        /// <summary>
        /// 开 debug。
        /// </summary>
        public const string Command_Debug_On = "Set_Debug 1";

        /// <summary>
        /// 关 debug。
        /// </summary>
        public const string Command_Debug_Off = "Set_Debug 0";

        /// <summary>
        /// 发一条命令并收一块响应——每命令单独开连接（服务端单连接串行）。
        /// </summary>
        /// <param name="pipe_name">命名管道名。</param>
        /// <param name="command">命令原文。</param>
        /// <param name="timeout_ms">连接超时（毫秒）。</param>
        /// <returns>响应块正文（不含哨兵行）。</returns>
        public static string Send(string pipe_name, string command, int timeout_ms)
        {
            UTF8Encoding encoding = new UTF8Encoding(false);
            using (NamedPipeClientStream client = new NamedPipeClientStream(".", pipe_name, PipeDirection.InOut))
            {
                client.Connect(timeout_ms);
                using (StreamReader reader = new StreamReader(client, encoding, false, 1024, true))
                using (StreamWriter writer = new StreamWriter(client, encoding, 1024, true))
                {
                    writer.NewLine = "\n";
                    writer.AutoFlush = true;
                    writer.WriteLine(command);
                    return Read_Block(reader);
                }
            }
        }

        /// <summary>
        /// 读一块响应——直到哨兵行或流结束。
        /// </summary>
        /// <param name="reader">会话读取器。</param>
        /// <returns>块正文。</returns>
        private static string Read_Block(StreamReader reader)
        {
            StringBuilder builder = new StringBuilder();
            while (true)
            {
                string? line = reader.ReadLine();
                if (line == null)
                {
                    break;
                }
                if (string.Equals(line, End_Marker, StringComparison.Ordinal) == true)
                {
                    break;
                }
                builder.Append(line);
                builder.Append("\n");
            }
            return builder.ToString();
        }
        /// <summary>
        /// 从状态响应里取详细模式开关——形如 <c>Debug：True</c> 一行；取不到返回 false。
        /// </summary>
        /// <param name="status_text">状态响应全文。</param>
        /// <param name="debug_on">取到的开关值。</param>
        /// <returns>是否取到。</returns>
        public static bool Try_Get_Debug(string status_text, out bool debug_on)
        {
            debug_on = false;
            if (string.IsNullOrEmpty(status_text) == true)
            {
                return false;
            }
            string[] lines = status_text.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.StartsWith(Status_Debug_Prefix, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                string value = line.Substring(Status_Debug_Prefix.Length).Trim();
                if (string.Equals(value, "True", StringComparison.Ordinal) == true)
                {
                    debug_on = true;
                    return true;
                }
                if (string.Equals(value, "False", StringComparison.Ordinal) == true)
                {
                    debug_on = false;
                    return true;
                }
                return false;
            }
            return false;
        }
    }
}
