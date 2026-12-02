using System.Collections.Generic;
using Keel_Main;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 日志替身——记录出声调用序列，供测试断言「谁出了什么声」，不落盘、不建目录。
    /// </summary>
    internal sealed class Log_Fake : I_Log
    {
        /// <summary>
        /// 已记录的出声条目——形如「级别|来源|内容」。
        /// </summary>
        private readonly List<string> _lines;

        /// <summary>
        /// 构造空替身。
        /// </summary>
        public Log_Fake()
        {
            _lines = new List<string>();
        }

        /// <summary>
        /// 已记录的出声条数。
        /// </summary>
        public int Count
        {
            get
            {
                return _lines.Count;
            }
        }

        /// <summary>
        /// 取第 i 条记录——越界返回空串。
        /// </summary>
        /// <param name="index">序号。</param>
        /// <returns>记录文本（级别|来源|内容）。</returns>
        public string Get_Line(int index)
        {
            if (index < 0 || index >= _lines.Count)
            {
                return string.Empty;
            }
            return _lines[index];
        }

        /// <summary>
        /// 写一条日志——只记账，不做任何 IO。
        /// </summary>
        /// <param name="level">级别。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="context">日志内容。</param>
        public void Log_Write(int level, string from, string context)
        {
            _lines.Add(level.ToString() + "|" + from + "|" + context);
        }
    }
}
