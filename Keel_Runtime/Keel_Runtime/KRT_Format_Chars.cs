namespace Keel_Runtime
{
    /// <summary>
    /// 保留字符表——五个顶层符号与换行族禁入 KV 的键与值。
    /// 命中即按「与 ASCII 原字符同形」的全角字符替换后继续写，不中断序列化。
    /// 替换有损（回读不等原值），故命中必须出声 + 计数——由调用方执行。
    /// 格式规范 → design-persist.md §五。
    /// </summary>
    public static class KRT_Format_Chars
    {
        /// <summary>
        /// 保留字符集（ASCII 原字符）。
        /// </summary>
        private static readonly char[] Forbidden = { ':', '|', '#', '<', '>', '\n', '\r' };

        /// <summary>
        /// 替换目标——与 ASCII 原字符同形（换行族取控制图片字符）。
        /// </summary>
        private static readonly char[] Replacement = { '：', '｜', '＃', '＜', '＞', '␊', '␍' };

        /// <summary>
        /// 文本是否含保留字符。
        /// </summary>
        /// <param name="text">待检文本。</param>
        /// <returns>含至少一个保留字符返回 true。</returns>
        public static bool Contains_Forbidden(string text)
        {
            if (text == null || text.Length == 0)
            {
                return false;
            }
            int length = text.Length;
            for (int i = 0; i < length; i = i + 1)
            {
                if (Index_Of_Forbidden(text[i]) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 按固定表替换保留字符——有损；替换个数经 <paramref name="replaced_count"/> 回报。
        /// </summary>
        /// <param name="text">原文本；null 视为空串。</param>
        /// <param name="replaced_count">被替换的字符个数。</param>
        /// <returns>替换后的文本。</returns>
        public static string Sanitize(string text, out int replaced_count)
        {
            replaced_count = 0;
            if (text == null || text.Length == 0)
            {
                return string.Empty;
            }
            char[]? buffer = null;
            int length = text.Length;
            for (int i = 0; i < length; i = i + 1)
            {
                int index = Index_Of_Forbidden(text[i]);
                if (index < 0)
                {
                    continue;
                }
                if (buffer == null)
                {
                    buffer = text.ToCharArray();
                }
                buffer[i] = Replacement[index];
                replaced_count = replaced_count + 1;
            }
            if (buffer == null)
            {
                return text;
            }
            return new string(buffer);
        }

        /// <summary>
        /// 查一个字符在保留字符表里的下标。
        /// </summary>
        /// <param name="value">待查字符。</param>
        /// <returns>下标；非常保留字符返回 -1。</returns>
        private static int Index_Of_Forbidden(char value)
        {
            int count = Forbidden.Length;
            for (int i = 0; i < count; i = i + 1)
            {
                if (Forbidden[i] == value)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
