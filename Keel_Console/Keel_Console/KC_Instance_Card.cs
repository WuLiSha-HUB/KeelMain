using System.Globalization;

namespace Keel_Console
{
    /// <summary>
    /// 实例卡——从观测目录读到的外部内核实例身份。
    /// </summary>
    internal sealed class KC_Instance_Card
    {
        /// <summary>
        /// 进程 ID。
        /// </summary>
        public int Pid { get; set; }

        /// <summary>
        /// 进程名。
        /// </summary>
        public string Process_Name { get; set; } = string.Empty;

        /// <summary>
        /// 登记时刻（Unix 毫秒）。
        /// </summary>
        public long Start_Time_Ms { get; set; }

        /// <summary>
        /// 通道地址（命名管道名）。
        /// </summary>
        public string Pipe_Name { get; set; } = string.Empty;

        /// <summary>
        /// 最近心跳时刻（Unix 毫秒）。
        /// </summary>
        public long Heartbeat_Ms { get; set; }

        /// <summary>
        /// 解析卡文本——键：值，一行一条；缺字段回落默认。
        /// </summary>
        /// <param name="text">卡文本。</param>
        /// <returns>实例卡；进程 ID 无法解析时返回 null。</returns>
        public static KC_Instance_Card? Parse(string text)
        {
            KC_Instance_Card card = new KC_Instance_Card();
            bool has_pid = false;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].Trim();
                int index = line.IndexOf('：');
                if (index <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, index);
                string value = line.Substring(index + 1);
                if (key == "Pid")
                {
                    int pid;
                    if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out pid) == true)
                    {
                        card.Pid = pid;
                        has_pid = true;
                    }
                }
                else if (key == "Process_Name")
                {
                    card.Process_Name = value;
                }
                else if (key == "Start_Time_Ms")
                {
                    long start_time;
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out start_time) == true)
                    {
                        card.Start_Time_Ms = start_time;
                    }
                }
                else if (key == "Pipe_Name")
                {
                    card.Pipe_Name = value;
                }
                else if (key == "Heartbeat_Ms")
                {
                    long heartbeat;
                    if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out heartbeat) == true)
                    {
                        card.Heartbeat_Ms = heartbeat;
                    }
                }
            }
            if (has_pid == false)
            {
                return null;
            }
            return card;
        }
    }
}
