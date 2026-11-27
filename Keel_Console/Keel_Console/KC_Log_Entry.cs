namespace Keel_Console
{
    /// <summary>
    /// 日志条目——从日志条目行解析出的五段：级别 / 帧号 / 时间 / 来源 / 内容。
    /// 帧号段可为空（帧外写入的条目）。
    /// </summary>
    internal sealed class KC_Log_Entry
    {
        /// <summary>
        /// 条目序号（行 Key，全集自证）。
        /// </summary>
        public string Sequence = string.Empty;

        /// <summary>
        /// 级别——INFO / WARN / ERR。
        /// </summary>
        public string Level = string.Empty;

        /// <summary>
        /// 帧号——帧外条目为空串。
        /// </summary>
        public string Frame = string.Empty;

        /// <summary>
        /// 时间（HH_mm_ss.fff）。
        /// </summary>
        public string Time = string.Empty;

        /// <summary>
        /// 来源（模块名）。
        /// </summary>
        public string From = string.Empty;

        /// <summary>
        /// 内容——第五段及其后的全部（内容里被替换的竖线不参与切分）。
        /// </summary>
        public string Context = string.Empty;

        /// <summary>
        /// 解析一条日志行——「序号:级别|帧号|时间|来源|内容」；非条目行返回 null。
        /// </summary>
        /// <param name="line">日志行。</param>
        /// <returns>条目；非条目行返回 null。</returns>
        public static KC_Log_Entry? Parse(string line)
        {
            if (string.IsNullOrEmpty(line) == true)
            {
                return null;
            }
            if (KC_Text.Is_Title(line) == true)
            {
                return null;
            }
            string key;
            string value;
            if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
            {
                return null;
            }
            string[] parts = value.Split(KC_Text.Value_Separator);
            if (parts.Length < 5)
            {
                return null;
            }
            KC_Log_Entry entry = new KC_Log_Entry();
            entry.Sequence = key.Trim();
            entry.Level = parts[0].Trim();
            entry.Frame = parts[1].Trim();
            entry.Time = parts[2].Trim();
            entry.From = parts[3].Trim();
            string context = parts[4];
            for (int i = 5; i < parts.Length; i = i + 1)
            {
                context = context + KC_Text.Value_Separator + parts[i];
            }
            entry.Context = context.Trim();
            return entry;
        }
    }
}
