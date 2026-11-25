using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Keel_Console
{
    /// <summary>
    /// console 自信息——版本、启动时刻、运行时长、累计见到的内核实例数。
    /// </summary>
    internal sealed class KC_App_Info
    {
        /// <summary>
        /// 已见过的实例通道名——按管道名去重计数。
        /// </summary>
        private readonly HashSet<string> _seen_pipes;

        /// <summary>
        /// 构造自信息——记启动时刻。
        /// </summary>
        public KC_App_Info()
        {
            _seen_pipes = new HashSet<string>();
            Start_Time_Ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        /// <summary>
        /// 启动时刻（Unix 毫秒）。
        /// </summary>
        public long Start_Time_Ms { get; private set; }

        /// <summary>
        /// 累计见到的实例数——按通道名去重，实例消失后不复减。
        /// </summary>
        public int Seen_Count
        {
            get
            {
                return _seen_pipes.Count;
            }
        }

        /// <summary>
        /// console 版本文本——取程序集信息版本（含编译时刻），缺失时回落文件版本。
        /// </summary>
        public static string Version_Text
        {
            get
            {
                Assembly assembly = typeof(KC_App_Info).Assembly;
                AssemblyInformationalVersionAttribute? attr = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
                if (attr != null && string.IsNullOrEmpty(attr.InformationalVersion) == false)
                {
                    return attr.InformationalVersion;
                }
                Version? file_version = assembly.GetName().Version;
                if (file_version != null)
                {
                    return file_version.ToString();
                }
                return "unknown";
            }
        }

        /// <summary>
        /// 登记一次见到——按通道名去重。
        /// </summary>
        /// <param name="pipe_name">实例通道名。</param>
        public void Note_Seen(string pipe_name)
        {
            if (string.IsNullOrEmpty(pipe_name) == true)
            {
                return;
            }
            _seen_pipes.Add(pipe_name);
        }
        /// <summary>
        /// 拆分版本串为版本 / 编译时间 / 哈希三段——缺关键分隔符即三段皆回落「解析失败」。
        /// </summary>
        /// <param name="text">版本串（形如 <c>0.1.0+20261125164113.abc…</c>）。</param>
        /// <returns>三元素数组：版本 · 编译时间 · 哈希。</returns>
        public static string[] Split_Version(string text)
        {
            string[] failed = { "解析失败", "解析失败", "解析失败" };
            if (string.IsNullOrEmpty(text) == true)
            {
                return failed;
            }
            int plus = text.IndexOf('+');
            if (plus <= 0)
            {
                return failed;
            }
            string version = text.Substring(0, plus);
            string rest = text.Substring(plus + 1);
            int dot = rest.IndexOf('.');
            if (dot <= 0)
            {
                return failed;
            }
            string build_time = rest.Substring(0, dot);
            string hash = rest.Substring(dot + 1);
            if (build_time.Length == 0 || hash.Length == 0)
            {
                return failed;
            }
            string[] result = { version, build_time, hash };
            return result;
        }
        /// <summary>
        /// 把 14 位编译时间戳格式化为「xxxx年xx月xx日xx:xx:xx」——非 14 位数字即原样返回。
        /// </summary>
        /// <param name="text">编译时间段原文。</param>
        /// <returns>格式化文本；格式不符时返回原文。</returns>
        public static string Format_Build_Time(string text)
        {
            if (string.IsNullOrEmpty(text) == true || text.Length != 14)
            {
                return text;
            }
            for (int i = 0; i < text.Length; i = i + 1)
            {
                if (char.IsDigit(text[i]) == false)
                {
                    return text;
                }
            }
            return text.Substring(0, 4)
                + "年" + text.Substring(4, 2)
                + "月" + text.Substring(6, 2)
                + "日" + text.Substring(8, 2)
                + ":" + text.Substring(10, 2)
                + ":" + text.Substring(12, 2);
        }

        /// <summary>
        /// 运行时长文本——不足一天给 <c>HH:mm:ss</c>，超过给 <c>N 天 HH:mm:ss</c>。
        /// </summary>
        /// <returns>运行时长文本。</returns>
        public string Get_Uptime_Text()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            long elapsed_ms = now - Start_Time_Ms;
            if (elapsed_ms < 0)
            {
                elapsed_ms = 0;
            }
            long total_seconds = elapsed_ms / 1000;
            long days = total_seconds / 86400;
            long hours = (total_seconds % 86400) / 3600;
            long minutes = (total_seconds % 3600) / 60;
            long seconds = total_seconds % 60;
            string time_text = Pad2(hours) + ":" + Pad2(minutes) + ":" + Pad2(seconds);
            if (days > 0)
            {
                return days.ToString(CultureInfo.InvariantCulture) + " 天 " + time_text;
            }
            return time_text;
        }

        /// <summary>
        /// 两位补零。
        /// </summary>
        /// <param name="value">数值。</param>
        /// <returns>两位文本。</returns>
        private static string Pad2(long value)
        {
            return value.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
