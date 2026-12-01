using System.Globalization;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 最小日志单元——内核日志队列的元素，四字段全为文本，纯值语义。
    /// 时间戳与级别在写入时定形，此后不再变化。
    /// </summary>
    public readonly struct KRT_Log_Entry
    {
        /// <summary>
        /// 事实帧号——写入时所在帧；帧外写入为 null（条目行该段留空）。
        /// </summary>
        private readonly int? _frame_index;

        /// <summary>
        /// 时间戳文本（HH_mm_ss.fff）。
        /// </summary>
        private readonly string _time_text;

        /// <summary>
        /// 级别文本（INFO / WARN / ERR）。
        /// </summary>
        private readonly string _level_text;

        /// <summary>
        /// 来源标识（模块名）。
        /// </summary>
        private readonly string _from;

        /// <summary>
        /// 日志内容。
        /// </summary>
        private readonly string _context;

        /// <summary>
        /// 构造最小日志单元——五字段一次定形，此后不可变。
        /// </summary>
        /// <param name="frame_index">事实帧号；帧外写入传 null。</param>
        /// <param name="time_text">时间戳文本。</param>
        /// <param name="level_text">级别文本。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="context">日志内容。</param>
        public KRT_Log_Entry(int? frame_index, string time_text, string level_text, string from, string context)
        {
            _frame_index = frame_index;
            _time_text = time_text;
            _level_text = level_text;
            _from = from;
            _context = context;
        }

        /// <summary>
        /// 事实帧号——帧外写入为 null。
        /// </summary>
        public int? Frame_Index
        {
            get
            {
                return _frame_index;
            }
        }

        /// <summary>
        /// 时间戳文本。
        /// </summary>
        public string Time_Text
        {
            get
            {
                return _time_text;
            }
        }

        /// <summary>
        /// 级别文本。
        /// </summary>
        public string Level_Text
        {
            get
            {
                return _level_text;
            }
        }

        /// <summary>
        /// 来源标识。
        /// </summary>
        public string From
        {
            get
            {
                return _from;
            }
        }

        /// <summary>
        /// 日志内容。
        /// </summary>
        public string Context
        {
            get
            {
                return _context;
            }
        }

        /// <summary>
        /// 拼成规范条目行——序号:级别|帧号|时间|来源|内容（value 内三级解析）。
        /// 帧号段帧内写帧号、帧外留空；各段经保留字符替换（有损），替换个数经 <paramref name="sanitized_count"/> 回报。
        /// </summary>
        /// <param name="index">条目序号（1 起，全局单调）。</param>
        /// <param name="sanitized_count">被替换的字符数合计。</param>
        /// <returns>条目行文本（不含换行）。</returns>
        public string To_Entry_Line(int index, out int sanitized_count)
        {
            int count = 0;
            int part = 0;
            string safe_level = KRT_Format_Chars.Sanitize(_level_text, out part);
            count = count + part;
            string safe_time = KRT_Format_Chars.Sanitize(_time_text, out part);
            count = count + part;
            string safe_from = KRT_Format_Chars.Sanitize(_from, out part);
            count = count + part;
            string safe_context = KRT_Format_Chars.Sanitize(_context, out part);
            count = count + part;
            sanitized_count = count;
            string frame_text = string.Empty;
            if (_frame_index.HasValue == true)
            {
                frame_text = _frame_index.Value.ToString(CultureInfo.InvariantCulture);
            }
            return index.ToString(CultureInfo.InvariantCulture)
                + Format_Keys.Key_Value_Separator
                + safe_level + Format_Keys.Value_Separator
                + frame_text + Format_Keys.Value_Separator
                + safe_time + Format_Keys.Value_Separator
                + safe_from + Format_Keys.Value_Separator
                + safe_context;
        }
    }
}
