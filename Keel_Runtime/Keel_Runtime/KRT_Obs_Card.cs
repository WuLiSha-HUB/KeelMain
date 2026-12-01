using System.Globalization;
using System.Text;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 观测实例卡——发现层的一张卡：一个内核实例的身份与通道地址。
    /// 值语义；序列化为规范格式（版本头 + 卡标题 + KV 行，值经保留字符替换）。
    /// </summary>
    public struct KRT_Obs_Card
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
        /// 进程启动时刻（Unix 毫秒）——与 Pid 合判进程身份，防进程 ID 复用。
        /// </summary>
        public long Start_Time_Ms;

        /// <summary>
        /// 通道地址（命名管道名；未挂通道时为空串）。
        /// </summary>
        public string? Pipe_Name;

        /// <summary>
        /// 序列化为文本——版本头 + 卡标题 + 四条 KV（值经保留字符替换）。
        /// </summary>
        /// <returns>卡文本。</returns>
        public string To_Text()
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Obs_Card);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Card, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Pid_Key, Pid.ToString(CultureInfo.InvariantCulture));
            KRT_Text.Append_Value(builder, Format_Keys.Process_Name_Key, Safe_Value(Process_Name));
            KRT_Text.Append_Value(builder, Format_Keys.Start_Time_Ms_Key, Start_Time_Ms.ToString(CultureInfo.InvariantCulture));
            KRT_Text.Append_Value(builder, Format_Keys.Pipe_Name_Key, Safe_Value(Pipe_Name));
            return builder.ToString();
        }

        /// <summary>
        /// 值文本的保留字符替换——null 视为空串。
        /// </summary>
        /// <param name="text">原值。</param>
        /// <returns>替换后的值。</returns>
        private static string Safe_Value(string? text)
        {
            string source = string.Empty;
            if (text != null)
            {
                source = text;
            }
            return KRT_Format_Chars.Sanitize(source, out _);
        }
    }
}
