using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace Keel_Console
{
    /// <summary>
    /// console 配置——自定义 KV 文本（全角冒号、<c>#</c> 行首注释），落 console 目录。
    /// 首次读取时文件不存在即写入默认值。
    /// </summary>
    internal sealed class KC_Config
    {
        /// <summary>
        /// 自动开详细模式——发现实例即发一次开启指令。
        /// </summary>
        public bool Auto_Debug { get; set; } = true;

        /// <summary>
        /// 轮询周期（毫秒）。
        /// </summary>
        public int Poll_Ms { get; set; } = 1000;

        /// <summary>
        /// 日志累积上限（行）——超出截头。
        /// </summary>
        public int Log_Limit { get; set; } = 5000;

        /// <summary>
        /// 读配置——文件不存在或不可读时写一份默认值再返回。
        /// </summary>
        /// <param name="path">配置文件路径；null 用 <see cref="KC_Paths.Config_File"/>。</param>
        public void Load(string? path = null)
        {
            string target = Resolve(path);
            if (File.Exists(target) == false)
            {
                Save(path);
                return;
            }
            string[] lines;
            try
            {
                lines = File.ReadAllLines(target, Encoding.UTF8);
            }
            catch (IOException)
            {
                Save(path);
                return;
            }
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                if (line.StartsWith("#", StringComparison.Ordinal) == true)
                {
                    continue;
                }
                int index = line.IndexOf('：');
                if (index <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, index).Trim();
                string value = line.Substring(index + 1).Trim();
                if (string.Equals(key, "Auto_Debug", StringComparison.Ordinal) == true)
                {
                    Auto_Debug = Parse_Bool(value, Auto_Debug);
                }
                else if (string.Equals(key, "Poll_Ms", StringComparison.Ordinal) == true)
                {
                    Poll_Ms = Parse_Int(value, Poll_Ms, 100, 60000);
                }
                else if (string.Equals(key, "Log_Limit", StringComparison.Ordinal) == true)
                {
                    Log_Limit = Parse_Int(value, Log_Limit, 100, 100000);
                }
            }
        }

        /// <summary>
        /// 写配置——目录不存在即建。
        /// </summary>
        /// <param name="path">配置文件路径；null 用 <see cref="KC_Paths.Config_File"/>。</param>
        public void Save(string? path = null)
        {
            string target = Resolve(path);
            StringBuilder builder = new StringBuilder();
            builder.Append("# Keel Console 配置\n");
            builder.Append("# 本文件由 console 读写，手工修改后重启 GUI 生效\n");
            builder.Append("Auto_Debug：");
            if (Auto_Debug == true)
            {
                builder.Append("1");
            }
            else
            {
                builder.Append("0");
            }
            builder.Append("\n");
            builder.Append("Poll_Ms：");
            builder.Append(Poll_Ms.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            builder.Append("Log_Limit：");
            builder.Append(Log_Limit.ToString(CultureInfo.InvariantCulture));
            builder.Append("\n");
            try
            {
                string? dir = Path.GetDirectoryName(target);
                if (string.IsNullOrEmpty(dir) == false)
                {
                    Directory.CreateDirectory(dir);
                }
                UTF8Encoding encoding = new UTF8Encoding(false);
                File.WriteAllText(target, builder.ToString(), encoding);
            }
            catch (IOException ex)
            {
                // 写失败不阻断 console 运行——用内存默认值继续，但留痕
                System.Diagnostics.Trace.TraceWarning("Keel_Console | 配置保存失败 | " + target + " | " + ex.Message);
            }
        }

        /// <summary>
        /// 解析目标路径——显式路径优先，否则用默认单点。
        /// </summary>
        /// <param name="path">显式路径；null 取默认。</param>
        /// <returns>配置文件绝对路径。</returns>
        private static string Resolve(string? path)
        {
            if (path == null)
            {
                return KC_Paths.Config_File;
            }
            return path;
        }

        /// <summary>
        /// 解析开关值——仅 <c>1</c>/<c>0</c> 有效，其余回落。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="fallback">回落值。</param>
        /// <returns>解析结果。</returns>
        private static bool Parse_Bool(string value, bool fallback)
        {
            if (string.Equals(value, "1", StringComparison.Ordinal) == true)
            {
                return true;
            }
            if (string.Equals(value, "0", StringComparison.Ordinal) == true)
            {
                return false;
            }
            return fallback;
        }

        /// <summary>
        /// 解析整数——越界或非法回落默认值。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="fallback">回落值。</param>
        /// <param name="min">下界（含）。</param>
        /// <param name="max">上界（含）。</param>
        /// <returns>解析结果。</returns>
        private static int Parse_Int(string value, int fallback, int min, int max)
        {
            int parsed;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) == false)
            {
                return fallback;
            }
            if (parsed < min || parsed > max)
            {
                return fallback;
            }
            return parsed;
        }
    }
}
