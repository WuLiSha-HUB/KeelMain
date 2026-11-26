using System;
using System.Collections.Generic;
using System.Globalization;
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
        /// 无新增日志时的条目数——服务端以 <c>Entry_Count</c> 表达，0 即无新增。
        /// </summary>
        public const int No_New_Count = 0;

        /// <summary>
        /// 拉内核参数快照。
        /// </summary>
        public const string Command_Pull_Core = "Command:Pull_Core";

        /// <summary>
        /// 拉数据区台账。
        /// </summary>
        public const string Command_Pull_Space = "Command:Pull_Space";

        /// <summary>
        /// 拉画面帧。
        /// </summary>
        public const string Command_Pull_Frame = "Command:Pull_Frame";

        /// <summary>
        /// 拉最近一次采集。
        /// </summary>
        public const string Command_Pull_Latest = "Command:Pull_Latest";

        /// <summary>
        /// 拉日志缓冲。
        /// </summary>
        public const string Command_Pull_Logs = "Command:Pull_Logs";

        /// <summary>
        /// 查询状态。
        /// </summary>
        public const string Command_Get_Status = "Command:Get_Status";

        /// <summary>
        /// 开 debug。
        /// </summary>
        public const string Command_Debug_On = "Command:Set_Debug|1";

        /// <summary>
        /// 关 debug。
        /// </summary>
        public const string Command_Debug_Off = "Command:Set_Debug|0";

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
                if (KC_Text.Is_Title(line) == true)
                {
                    if (string.Equals(KC_Text.Title_Name(line), KC_Text.Title_End, StringComparison.Ordinal) == true)
                    {
                        break;
                    }
                }
                builder.Append(line);
                builder.Append("\n");
            }
            return builder.ToString();
        }
        /// <summary>从状态响应里取详细模式开关——按规范 KV 行取 Debug 键（true / false）；取不到返回 false。</summary>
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
                string key;
                string value;
                if (KC_Text.Try_Parse_Kv(lines[i], out key, out value) == false)
                {
                    continue;
                }
                if (string.Equals(key, KC_Text.Debug_Key, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                return KC_Text.Try_Parse_Bool(value, out debug_on);
            }
            return false;
        }
        /// <summary>解析日志段正文——准入判据 = Key 为条目序号（十进制正整数，见 design-persist §8.1）；版本头 / 状态段等其它 KV 行一并滤掉。其余行原序追加。</summary>
        /// <param name="body">日志段正文（响应块内）。</param>
        /// <param name="into">条目行追加目标。</param>
        /// <returns>本次追加的条目数。</returns>
        public static int Parse_Log_Entries(string body, List<string> into)
        {
            if (string.IsNullOrEmpty(body) == true)
            {
                return 0;
            }
            int added = 0;
            string[] lines = body.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string key;
                string value;
                if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
                {
                    continue;
                }
                int entry_index;
                if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out entry_index) == false)
                {
                    continue;
                }
                if (entry_index <= 0)
                {
                    continue;
                }
                into.Add(line);
                added = added + 1;
            }
            return added;
        }
    }
}
