using System.Collections.Generic;
using System.Text;

namespace Keel_Editor
{
    /// <summary>
    /// 界面日志缓冲——过程与缺失的唯一留痕单点（口径 → docs/editor-ui.md §二 区域 6）。
    /// 出声点在写 GD.Print / PushWarning 的同时调这里；日志区按这里的条目渲染，不另存一份。
    /// 只承载装载 / 缺失资产 / 编辑动作 / 保存一类业务事件，不接程序缺陷面的「未绑定」类警告。
    /// </summary>
    public static class EDG_Log
    {
        /// <summary>
        /// 条目上限——超出丢最旧一条，避免长跑无界增长。
        /// </summary>
        public const int Max_Lines = 200;

        /// <summary>
        /// 级别：过程信息。
        /// </summary>
        public const string Level_Info = "INFO";

        /// <summary>
        /// 级别：缺失与拒绝。
        /// </summary>
        public const string Level_Warn = "WARN";

        /// <summary>
        /// 级别：装载失败一类硬错误。
        /// </summary>
        public const string Level_Err = "ERR";

        /// <summary>
        /// 条目行——已经是「序号 级别 ｜ 文本」的成品串，渲染侧不再拼。
        /// </summary>
        private static readonly List<string> _lines = new List<string>();

        /// <summary>
        /// 与 <see cref="_lines"/> 一一对应的级别表——角标按级别计数，不解析成品行。
        /// </summary>
        private static readonly List<string> _levels = new List<string>();

        /// <summary>
        /// 行序号——只增不减，清空后依然接着走，避免同一进程内序号重用。
        /// </summary>
        private static int _sequence;

        /// <summary>
        /// 变化计数——日志区据此判断要不要重绘（同值即无变化）。
        /// </summary>
        private static int _version;

        /// <summary>
        /// 变化计数——每次 Add / Clear 自增。
        /// </summary>
        /// <returns>当前版本号。</returns>
        public static int Get_Version()
        {
            return _version;
        }

        /// <summary>
        /// 当前条目数。
        /// </summary>
        /// <returns>条目数。</returns>
        public static int Get_Count()
        {
            return _lines.Count;
        }

        /// <summary>按线性序号取一条——越界返回空串（不抛、不给假内容）。</summary>
        /// <param name="index">线性下标（0 起）。</param>
        /// <returns>成品行；越界为空串。</returns>
        public static string Get_Line(int index)
        {
            if (index < 0 || index >= _lines.Count)
            {
                return string.Empty;
            }
            return _lines[index];
        }

        /// <summary>
        /// 全部条目拼成正文——日志区的正文出口。
        /// </summary>
        /// <returns>逐行正文；空缓冲返回提示行。</returns>
        public static string Get_Text()
        {
            if (_lines.Count == 0)
            {
                return "（暂无日志）";
            }
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < _lines.Count; i = i + 1)
            {
                if (i > 0)
                {
                    text.Append('\n');
                }
                text.Append(_lines[i]);
            }
            return text.ToString();
        }

        /// <summary>
        /// 追加一条——级别取三个常量之一；超上限丢最旧一条。
        /// </summary>
        /// <param name="level">级别（INFO / WARN / ERR）。</param>
        /// <param name="text">正文。</param>
        public static void Add(string level, string text)
        {
            _sequence = _sequence + 1;
            string line = _sequence.ToString() + " " + level + " ｜ " + text;
            _lines.Add(line);
            _levels.Add(level);
            if (_lines.Count > Max_Lines)
            {
                _lines.RemoveAt(0);
                _levels.RemoveAt(0);
            }
            _version = _version + 1;
        }

        /// <summary>
        /// WARN 条数——页签角标的计数源（只数 WARN，不含 ERR；ERR 归底栏错误位）。
        /// </summary>
        /// <returns>当前 WARN 条目数。</returns>
        public static int Get_Warn_Count()
        {
            int count = 0;
            for (int i = 0; i < _levels.Count; i = i + 1)
            {
                if (string.Equals(_levels[i], Level_Warn, System.StringComparison.Ordinal) == true)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 清空——冒烟与对照用；正常运行不调（日志是留痕，不是可随手抹的状态）。
        /// </summary>
        public static void Clear()
        {
            _lines.Clear();
            _levels.Clear();
            _version = _version + 1;
        }
    }
}
