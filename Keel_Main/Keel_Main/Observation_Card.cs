using System.Globalization;
using System.Text;

namespace Keel_Main
{
    /// <summary>
    /// 观测实例卡——发现层的一张卡：一个内核实例的身份与通道地址。
    /// 值语义；序列化为文本键值（全角冒号，一行一条）。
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
        /// 序列化为文本——键：值，全角冒号，一行一条。
        /// </summary>
        /// <returns>卡文本。</returns>
        public string To_Text()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("Pid：");
            builder.Append(Pid.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Process_Name：");
            builder.Append(Process_Name ?? string.Empty);
            builder.Append("\n");
            builder.Append("Start_Time_Ms：");
            builder.Append(Start_Time_Ms.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Pipe_Name：");
            builder.Append(Pipe_Name ?? string.Empty);
            builder.Append("\n");
            builder.Append("Heartbeat_Ms：");
            builder.Append(Heartbeat_Ms.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            return builder.ToString();
        }
    }
}
