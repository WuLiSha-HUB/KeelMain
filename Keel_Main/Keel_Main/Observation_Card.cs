using System.Globalization;
using System.Text;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 观测实例卡——发现层的一张卡：一个内核实例的身份与通道地址。
    /// 值语义；序列化为规范格式（版本头 + 卡标题 + KV 行，值经保留字符替换）。
    /// </summary>
    internal struct Observation_Card
    {
        /// <summary>
        /// 进程 ID。
        /// </summary>
        public int Pid;

        /// <summary>
        /// 进程名（发布时必填）。
        /// </summary>
        public string? Process_Name;

        /// <summary>
        /// 进程内实例登记时刻（Unix 毫秒）。
        /// </summary>
        public long Start_Time_Ms;

        /// <summary>
        /// 通道地址（命名管道名；未挂通道时为空串）。
        /// </summary>
        public string? Pipe_Name;

        /// <summary>
        /// 最近心跳时刻（Unix 毫秒）。
        /// </summary>
        public long Heartbeat_Ms;

        /// <summary>
        /// 序列化为文本——版本头 + 卡标题 + 五条 KV（值经保留字符替换）。
        /// </summary>
        /// <returns>卡文本。</returns>
        public string To_Text()
        {
            StringBuilder builder = new StringBuilder();
            K_Text.Append_Version_Head(builder, Format_Keys.Kind_Obs_Card);
            K_Text.Append_Title(builder, Format_Keys.Title_Card, string.Empty);
            K_Text.Append_Value(builder, Format_Keys.Pid_Key, Pid.ToString(CultureInfo.InvariantCulture));
            K_Text.Append_Value(builder, Format_Keys.Process_Name_Key, Safe_Value(Process_Name));
            K_Text.Append_Value(builder, Format_Keys.Start_Time_Ms_Key, Start_Time_Ms.ToString(CultureInfo.InvariantCulture));
            K_Text.Append_Value(builder, Format_Keys.Pipe_Name_Key, Safe_Value(Pipe_Name));
            K_Text.Append_Value(builder, Format_Keys.Heartbeat_Ms_Key, Heartbeat_Ms.ToString(CultureInfo.InvariantCulture));
            return builder.ToString();
        }

        /// <summary>
        /// 值文本的保留字符替换——null 视为空串。
        /// </summary>
        /// <param name="text">原值。</param>
        /// <returns>替换后的值。</returns>
        private static string Safe_Value(string? text)
        {
            return Format_Chars.Sanitize(text ?? string.Empty, out _);
        }
    }
}
