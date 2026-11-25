namespace Keel_Main
{
    /// <summary>
    /// 最小日志单元——内核日志队列的元素，四字段全为文本，纯值语义。
    /// 时间戳与级别在写入时定形，此后不再变化。
    /// </summary>
    internal readonly struct Log_Entry
    {
        /// <summary>
        /// 时间戳文本（HH:mm:ss.fff）。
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
        /// 构造最小日志单元——四字段一次定形，此后不可变。
        /// </summary>
        /// <param name="time_text">时间戳文本。</param>
        /// <param name="level_text">级别文本。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="context">日志内容。</param>
        public Log_Entry(string time_text, string level_text, string from, string context)
        {
            _time_text = time_text;
            _level_text = level_text;
            _from = from;
            _context = context;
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
        /// 拼成落盘与拉取共用的行文本——[级别][时间][来源]:内容。
        /// </summary>
        /// <returns>行文本（不含换行）。</returns>
        public string To_Line()
        {
            return "[" + _level_text + "][" + _time_text + "][" + _from + "]:" + _context;
        }
    }
}
