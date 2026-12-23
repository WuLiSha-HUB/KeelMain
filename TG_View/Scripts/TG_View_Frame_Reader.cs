using System.Collections.Generic;

namespace TG_View
{
    /// <summary>
    /// 画面帧解析——把逻辑层输出的纯文本切成「段落 → 键值」，供外观层渲染。
    /// 只解析不编排：显隐、布局、缩放全由调用方决定。
    /// 本层自持一份解析实现（与观测 console 侧同策略），故对 Keel 零依赖。
    /// </summary>
    public sealed class TG_View_Frame_Reader
    {
        /// <summary>
        /// 标题标识符——行首为该字符即标题行（格式 → design-persist.md）。
        /// </summary>
        private const char Title_Mark = '#';

        /// <summary>
        /// KV 边界。
        /// </summary>
        private const char Key_Value_Separator = ':';

        /// <summary>
        /// 解析结果：段落名 → （键 → 值）。
        /// </summary>
        private readonly Dictionary<string, Dictionary<string, string>> _sections;

        /// <summary>
        /// 解析结果（行式）：段落名 → 按出现序的全部键值对——重复键逐行保留。
        /// </summary>
        private readonly Dictionary<string, List<KeyValuePair<string, string>>> _rows;

        /// <summary>
        /// 解析一份画面帧。
        /// </summary>
        /// <param name="view">画面帧串。</param>
        public TG_View_Frame_Reader(string view)
        {
            _sections = new Dictionary<string, Dictionary<string, string>>(System.StringComparer.Ordinal);
            _rows = new Dictionary<string, List<KeyValuePair<string, string>>>(System.StringComparer.Ordinal);
            if (string.IsNullOrEmpty(view) == true)
            {
                return;
            }
            string[] lines = view.Split('\n');
            Dictionary<string, string>? current = null;
            List<KeyValuePair<string, string>>? current_rows = null;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string section_name;
                if (Try_Parse_Section_Head(line, out section_name) == true)
                {
                    current = new Dictionary<string, string>(System.StringComparer.Ordinal);
                    _sections[section_name] = current;
                    current_rows = new List<KeyValuePair<string, string>>();
                    _rows[section_name] = current_rows;
                    continue;
                }
                if (current == null)
                {
                    continue;
                }
                int separator = line.IndexOf(Key_Value_Separator);
                if (separator <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                current[key] = value;
                if (current_rows != null)
                {
                    current_rows.Add(new KeyValuePair<string, string>(key, value));
                }
            }
        }

        /// <summary>
        /// 画面帧里是否存在某段落。
        /// </summary>
        /// <param name="section_name">段落名。</param>
        /// <returns>存在返回 true。</returns>
        public bool Has_Section(string section_name)
        {
            return _sections.ContainsKey(section_name);
        }

        /// <summary>
        /// 取某段落的键值。
        /// </summary>
        /// <param name="section_name">段落名。</param>
        /// <param name="key">键名。</param>
        /// <returns>值；段落或键缺失返回空串。</returns>
        public string Get_Value(string section_name, string key)
        {
            Dictionary<string, string>? section;
            if (_sections.TryGetValue(section_name, out section) == false || section == null)
            {
                return string.Empty;
            }
            string? value;
            if (section.TryGetValue(key, out value) == false || value == null)
            {
                return string.Empty;
            }
            return value;
        }

        /// <summary>
        /// 取某段落的整数值。
        /// </summary>
        /// <param name="section_name">段落名。</param>
        /// <param name="key">键名。</param>
        /// <returns>整数；缺失或不可解析返回 -1。</returns>
        public int Get_Int(string section_name, string key)
        {
            string text = Get_Value(section_name, key);
            int value;
            if (int.TryParse(text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out value) == false)
            {
                return -1;
            }
            return value;
        }
        /// <summary>
        /// 取某段落里某键的全部行值——按出现序，重复键逐行保留。
        /// </summary>
        /// <param name="section_name">段落名。</param>
        /// <param name="key">键名。</param>
        /// <returns>值数组；段落或键缺失返回空数组。</returns>
        public string[] Get_Rows(string section_name, string key)
        {
            List<string> values = new List<string>();
            List<KeyValuePair<string, string>>? rows;
            if (_rows.TryGetValue(section_name, out rows) == true && rows != null)
            {
                for (int i = 0; i < rows.Count; i = i + 1)
                {
                    if (string.Equals(rows[i].Key, key, System.StringComparison.Ordinal) == true)
                    {
                        values.Add(rows[i].Value);
                    }
                }
            }
            return values.ToArray();
        }

        /// <summary>
        /// 识别段头行——行首一个或多个「#」后跟段落名。
        /// </summary>
        /// <param name="line">待判定行。</param>
        /// <param name="section_name">解析出的段落名。</param>
        /// <returns>是段头返回 true。</returns>
        private static bool Try_Parse_Section_Head(string line, out string section_name)
        {
            section_name = string.Empty;
            if (line.Length < 2)
            {
                return false;
            }
            if (line[0] != Title_Mark)
            {
                return false;
            }
            int start = 0;
            while (start < line.Length && line[start] == Title_Mark)
            {
                start = start + 1;
            }
            if (start >= line.Length)
            {
                return false;
            }
            section_name = line.Substring(start);
            return true;
        }
    }
}
