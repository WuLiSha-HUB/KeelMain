using System.Collections.Generic;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 画面帧解析——把内核输出的纯文本切成「段落 → 键值」，供宿主渲染。
    /// 只解析不编排：显隐、布局、缩放全由调用方决定。
    /// </summary>
    public sealed class Host_Frame_Reader
    {
        /// <summary>
        /// 段头前缀（四个破折号）。
        /// </summary>
        private const string Section_Head_Prefix = "————";

        /// <summary>
        /// 段头后缀（六个破折号）。
        /// </summary>
        private const string Section_Head_Suffix = "——————";

        /// <summary>
        /// 解析结果：段落名 → （键 → 值）。
        /// </summary>
        private readonly Dictionary<string, Dictionary<string, string>> _sections;

        /// <summary>
        /// 解析一份画面帧。
        /// </summary>
        /// <param name="view">画面帧串。</param>
        public Host_Frame_Reader(string view)
        {
            _sections = new Dictionary<string, Dictionary<string, string>>(System.StringComparer.Ordinal);
            if (string.IsNullOrEmpty(view) == true)
            {
                return;
            }
            string[] lines = view.Split('\n');
            Dictionary<string, string>? current = null;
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
                    continue;
                }
                if (current == null)
                {
                    continue;
                }
                int separator = line.IndexOf('：');
                if (separator <= 0)
                {
                    continue;
                }
                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                current[key] = value;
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
        /// 识别段头行——形如「————段落名——————」。
        /// </summary>
        /// <param name="line">待判定行。</param>
        /// <param name="section_name">解析出的段落名。</param>
        /// <returns>是段头返回 true。</returns>
        private static bool Try_Parse_Section_Head(string line, out string section_name)
        {
            section_name = string.Empty;
            if (line.StartsWith(Section_Head_Prefix, System.StringComparison.Ordinal) == false)
            {
                return false;
            }
            if (line.EndsWith(Section_Head_Suffix, System.StringComparison.Ordinal) == false)
            {
                return false;
            }
            int name_length = line.Length - Section_Head_Prefix.Length - Section_Head_Suffix.Length;
            if (name_length <= 0)
            {
                return false;
            }
            section_name = line.Substring(Section_Head_Prefix.Length, name_length);
            return true;
        }
    }
}
