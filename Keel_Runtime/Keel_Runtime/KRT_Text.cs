using System;
using System.Text;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 序列化拼串与切分工具——标题行 / KV 行 / 多值行 / 版本头。
    /// 读写共用一份实现（design-persist.md §五 纪律 3）；运行环境层与内核共用（写读同一实现，禁双份）。
    /// 值的保留字符替换由调用方经 KRT_Format_Chars 完成后再传入。
    /// </summary>
    public static class KRT_Text
    {
        /// <summary>
        /// 协议串缓存——取 Tree 程序集版本的主次两段（如 0.9）。
        /// </summary>
        private static readonly string Protocol_Value = Build_Protocol();

        /// <summary>
        /// 协议串——版本头里 Protocol 键的取值。
        /// </summary>
        public static string Protocol_Text
        {
            get
            {
                return Protocol_Value;
            }
        }

        /// <summary>
        /// 追加版本头——版本头标题 + Protocol / Kind 两条 KV。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="kind">载体种类（Format_Keys 的 Kind_* 常量）。</param>
        public static void Append_Version_Head(StringBuilder builder, string kind)
        {
            Append_Title(builder, Format_Keys.Version_Head, string.Empty);
            Append_Value(builder, Format_Keys.Protocol_Key, Protocol_Value);
            Append_Value(builder, Format_Keys.Kind_Key, kind);
        }

        /// <summary>
        /// 追加标题行——「#标题」；前缀用于嵌套降级（如探针条目内的内层串降为二级）。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="title">标题名。</param>
        /// <param name="mark_prefix">标题标识前缀（一级传空串）。</param>
        public static void Append_Title(StringBuilder builder, string title, string mark_prefix)
        {
            builder.Append(mark_prefix);
            builder.Append(Format_Keys.Title_Mark);
            builder.Append(title);
            builder.Append(Format_Keys.Line_End);
        }

        /// <summary>
        /// 追加一条 KV 行——「键:值」；值为空串即空值行（「键:」）。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="key">键名。</param>
        /// <param name="value">值文本（调用方已做保留字符替换）。</param>
        public static void Append_Value(StringBuilder builder, string key, string value)
        {
            builder.Append(key);
            builder.Append(Format_Keys.Key_Value_Separator);
            if (value != null)
            {
                builder.Append(value);
            }
            builder.Append(Format_Keys.Line_End);
        }

        /// <summary>
        /// 追加一条多值 KV 行——值之间用多值分隔符连接；零个值即空值行。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="key">键名。</param>
        /// <param name="values">值文本数组（调用方已做保留字符替换）。</param>
        public static void Append_Values(StringBuilder builder, string key, string[] values)
        {
            builder.Append(key);
            builder.Append(Format_Keys.Key_Value_Separator);
            if (values != null)
            {
                int count = values.Length;
                for (int i = 0; i < count; i = i + 1)
                {
                    if (i > 0)
                    {
                        builder.Append(Format_Keys.Value_Separator);
                    }
                    if (values[i] != null)
                    {
                        builder.Append(values[i]);
                    }
                }
            }
            builder.Append(Format_Keys.Line_End);
        }
        /// <summary>
        /// 追加一条 KV 行并先做保留字符替换——命中即出声 + 计数后才写入。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="key">键名。</param>
        /// <param name="value">原值文本。</param>
        /// <param name="log">出声出口。</param>
        /// <param name="from">出声来源标识。</param>
        public static void Append_Safe_Value(StringBuilder builder, string key, string value, I_Log log, string from)
        {
            int replaced;
            string safe = KRT_Format_Chars.Sanitize(value, out replaced);
            Report_Replaced(log, from, key, replaced);
            Append_Value(builder, key, safe);
        }
        /// <summary>
        /// 追加一条多值 KV 行并先逐值做保留字符替换——命中即出声 + 计数后才写入。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="key">键名。</param>
        /// <param name="values">原值数组。</param>
        /// <param name="log">出声出口。</param>
        /// <param name="from">出声来源标识。</param>
        public static void Append_Safe_Values(StringBuilder builder, string key, string[] values, I_Log log, string from)
        {
            string[] source;
            if (values == null)
            {
                source = new string[0];
            }
            else
            {
                source = values;
            }
            int count = source.Length;
            string[] safe = new string[count];
            int total = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                int replaced;
                safe[i] = KRT_Format_Chars.Sanitize(source[i], out replaced);
                total = total + replaced;
            }
            Report_Replaced(log, from, key, total);
            Append_Values(builder, key, safe);
        }
        /// <summary>
        /// 替换命中出声——不静默改数据。
        /// </summary>
        /// <param name="log">出声出口。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="key">键名。</param>
        /// <param name="replaced_count">替换个数。</param>
        private static void Report_Replaced(I_Log log, string from, string key, int replaced_count)
        {
            if (replaced_count <= 0 || log == null)
            {
                return;
            }
            log.Log_Write(Log_Levels.Log_Level_Warn, from, "保留字符被替换 ｜ key=" + key + " ｜ count=" + replaced_count.ToString());
        }

        /// <summary>
        /// 切分一行 KV——按首个 KV 边界切分。
        /// </summary>
        /// <param name="line">待切分行。</param>
        /// <param name="key">切出的键。</param>
        /// <param name="value">切出的值（可能为空串）。</param>
        /// <returns>是合法 KV 行返回 true。</returns>
        public static bool Try_Split_Key_Value(string line, out string key, out string value)
        {
            key = string.Empty;
            value = string.Empty;
            if (line == null || line.Length == 0)
            {
                return false;
            }
            int separator = line.IndexOf(Format_Keys.Key_Value_Separator);
            if (separator <= 0)
            {
                return false;
            }
            key = line.Substring(0, separator);
            value = line.Substring(separator + 1);
            return true;
        }

        /// <summary>
        /// 识别标题行——行首为标题标识符即标题行，整行为一个 Key。
        /// </summary>
        /// <param name="line">待判定行。</param>
        /// <param name="title">解析出的标题名（已剥标题标识前缀）。</param>
        /// <returns>是标题行返回 true。</returns>
        public static bool Try_Parse_Title(string line, out string title)
        {
            title = string.Empty;
            if (line == null || line.Length == 0)
            {
                return false;
            }
            int start = 0;
            while (start < line.Length && line[start] == Format_Keys.Title_Mark)
            {
                start = start + 1;
            }
            if (start == 0 || start >= line.Length)
            {
                return false;
            }
            title = line.Substring(start);
            return true;
        }

        /// <summary>
        /// 按多值分隔符切分一条值。
        /// </summary>
        /// <param name="value">值文本。</param>
        /// <returns>切分结果；空值返回零长度数组。</returns>
        public static string[] Split_Values(string value)
        {
            if (value == null || value.Length == 0)
            {
                return new string[0];
            }
            return value.Split(Format_Keys.Value_Separator);
        }

        /// <summary>
        /// 取协议串的主版本段——MAJOR 一致性校验用。
        /// </summary>
        /// <param name="protocol">协议串（形如 0.9）。</param>
        /// <returns>主版本段。</returns>
        public static string Get_Major(string protocol)
        {
            if (protocol == null)
            {
                return string.Empty;
            }
            int dot = protocol.IndexOf('.');
            if (dot <= 0)
            {
                return protocol;
            }
            return protocol.Substring(0, dot);
        }

        /// <summary>
        /// 生成协议串——取 Tree 程序集版本的主次两段。
        /// </summary>
        /// <returns>协议串（形如 0.9）。</returns>
        private static string Build_Protocol()
        {
            Version? version = typeof(Format_Keys).Assembly.GetName().Version;
            if (version == null)
            {
                return "0";
            }
            return version.Major.ToString() + "." + version.Minor.ToString();
        }
    }
}
