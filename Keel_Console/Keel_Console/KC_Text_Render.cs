using System;
using System.Text;

namespace Keel_Console
{
    /// <summary>
    /// 规范串 → 人类友好文本的渲染器——显示层专用。
    /// 内核只输出规范格式（`design-persist.md`），本类把它拆成段落与键值供人阅读：
    /// 版本头折叠为一行元信息、标题转段落头、KV 转全角冒号、日志条目三段拆开并对齐。
    /// </summary>
    internal static class KC_Text_Render
    {
        /// <summary>
        /// 显示层用的冒号——全角，与数据面的半角 KV 边界无关。
        /// </summary>
        private const string Display_Colon = "：";

        /// <summary>
        /// 段落头左装饰。
        /// </summary>
        private const string Section_Left = "—— ";

        /// <summary>
        /// 段落头右装饰。
        /// </summary>
        private const string Section_Right = " ——";

        /// <summary>
        /// 元信息行左装饰。
        /// </summary>
        private const string Meta_Left = "〔 ";

        /// <summary>
        /// 元信息行右装饰。
        /// </summary>
        private const string Meta_Right = " 〕";

        /// <summary>
        /// 日志来源列对齐宽度。
        /// </summary>
        private const int From_Column_Width = 20;

        /// <summary>
        /// 日志帧号前缀——帧内条目渲染为「帧15」。
        /// </summary>
        private const string Frame_Prefix = "帧";

        /// <summary>
        /// 键值行的缩进。
        /// </summary>
        private const string Value_Indent = "  ";

        /// <summary>
        /// 渲染 Info 类串（Core Info / Space Info / 画面帧）。
        /// 版本头（`#Keel` 及其下 KV）折叠为一行元信息；标题行转段落头；KV 行转「键：值」；其余原样。
        /// </summary>
        /// <param name="text">规范串。</param>
        /// <returns>人类友好文本。</returns>
        public static string Render_Info(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return string.Empty;
            }
            StringBuilder builder = new StringBuilder();
            string[] lines = text.Split('\n');
            bool in_version_head = false;
            bool meta_started = false;
            int meta_count = 0;
            string meta_text = string.Empty;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (KC_Text.Is_Title(line) == true)
                {
                    string name = KC_Text.Title_Name(line);
                    if (string.Equals(name, KC_Text.Version_Head, StringComparison.Ordinal) == true)
                    {
                        in_version_head = true;
                        meta_started = true;
                        meta_count = 0;
                        meta_text = string.Empty;
                        continue;
                    }
                    if (in_version_head == true)
                    {
                        in_version_head = false;
                        Append_Meta(builder, meta_text);
                    }
                    Append_Section(builder, name);
                    continue;
                }
                string key;
                string value;
                if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
                {
                    builder.Append(line);
                    builder.Append('\n');
                    continue;
                }
                if (in_version_head == true)
                {
                    if (meta_count > 0)
                    {
                        meta_text = meta_text + " · ";
                    }
                    meta_text = meta_text + key + " " + value;
                    meta_count = meta_count + 1;
                    continue;
                }
                builder.Append(Value_Indent);
                builder.Append(key);
                builder.Append(Display_Colon);
                builder.Append(value);
                builder.Append('\n');
            }
            if (in_version_head == true && meta_started == true)
            {
                Append_Meta(builder, meta_text);
            }
            return builder.ToString();
        }

        /// <summary>
        /// 渲染日志全文——逐条把条目行拆成「[级别] 时间 来源：内容」，非条目行原样保留。
        /// </summary>
        /// <param name="text">日志全文（多行，行尾 <c>\n</c>）。</param>
        /// <returns>人类友好文本。</returns>
        public static string Render_Log(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return string.Empty;
            }
            StringBuilder builder = new StringBuilder();
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                builder.Append(Render_Log_Line(line));
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>
        /// 渲染一条日志行——条目行拆为「[级别] 帧号 时间 来源：内容」，帧外条目省去帧号段；形态不符则原样返回。
        /// </summary>
        /// <param name="line">日志行。</param>
        /// <returns>渲染后的行。</returns>
        public static string Render_Log_Line(string line)
        {
            if (string.IsNullOrEmpty(line) == true)
            {
                return string.Empty;
            }
            if (KC_Text.Is_Title(line) == true)
            {
                return line;
            }
            string key;
            string value;
            if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
            {
                return line;
            }
            string[] parts = value.Split(KC_Text.Value_Separator);
            if (parts.Length < 5)
            {
                return line;
            }
            string level = parts[0].Trim();
            string frame = parts[1].Trim();
            string time = parts[2].Trim();
            string from = parts[3].Trim();
            StringBuilder context = new StringBuilder();
            for (int i = 4; i < parts.Length; i = i + 1)
            {
                if (i > 4)
                {
                    context.Append(KC_Text.Value_Separator);
                }
                context.Append(parts[i]);
            }
            StringBuilder builder = new StringBuilder();
            builder.Append('[');
            builder.Append(level);
            builder.Append("] ");
            if (frame.Length > 0)
            {
                builder.Append(Frame_Prefix);
                builder.Append(frame);
                builder.Append(' ');
            }
            builder.Append(time);
            builder.Append(' ');
            builder.Append(from.PadRight(From_Column_Width));
            builder.Append(Display_Colon);
            builder.Append(context.ToString().Trim());
            return builder.ToString();
        }

        /// <summary>
        /// 追加段落头——段前留一空行，形成视觉分段。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="name">段落名。</param>
        private static void Append_Section(StringBuilder builder, string name)
        {
            if (builder.Length > 0)
            {
                builder.Append('\n');
            }
            builder.Append(Section_Left);
            builder.Append(name);
            builder.Append(Section_Right);
            builder.Append('\n');
        }

        /// <summary>
        /// 追加版本头元信息行——折叠为一行，置于最前。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="meta_text">已拼好的元信息文本。</param>
        private static void Append_Meta(StringBuilder builder, string meta_text)
        {
            if (meta_text.Length == 0)
            {
                return;
            }
            builder.Append(Meta_Left);
            builder.Append(meta_text);
            builder.Append(Meta_Right);
            builder.Append('\n');
        }
    }
}
