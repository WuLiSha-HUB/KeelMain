using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 内核日志模块——统一出声出口的实现：内存队列 + 双游标 + 帧外批量落盘。
    /// 内核自身与未来宿主、外观层、全局日志一律经本模块发声；落盘与拉取都在内核帧外进行。
    /// </summary>
    internal sealed class K_Log : I_Log, IDisposable
    {
        /// <summary>
        /// 日志目录保留个数——启动时清理，超出者全部删除。
        /// </summary>
        private const int Max_Log_Dir_Count_Value = 10;

        /// <summary>
        /// 单次拉取上限（条）。
        /// </summary>
        private const int Pull_Max_Count_Value = 100;

        /// <summary>
        /// 落盘周期（毫秒）。
        /// </summary>
        private const int Flush_Interval_Ms_Value = 1000;



        /// <summary>
        /// 全量日志文件名。
        /// </summary>
        private const string Log_File_Name = "logs.txt";

        /// <summary>
        /// 错误速查文件名——只收 ERR 级。
        /// </summary>
        private const string Err_File_Name = "err.txt";

        /// <summary>
        /// INFO 级文本。
        /// </summary>
        private const string Level_Text_Info = "INFO";

        /// <summary>
        /// WARN 级文本。
        /// </summary>
        private const string Level_Text_Warn = "WARN";

        /// <summary>
        /// ERR 级文本。
        /// </summary>
        private const string Level_Text_Err = "ERR";

        /// <summary>
        /// 队列与游标的互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 日志队列——无上限、单调递增、不回收。
        /// </summary>
        private readonly List<Log_Entry> _queue;

        /// <summary>
        /// 文件 IO——落盘与目录清理经它执行。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 是否启用落盘——接入关时不落盘、不建目录。
        /// </summary>
        private readonly bool _enabled;

        /// <summary>
        /// 本实例的日志目录——接入关时为空串。
        /// </summary>
        private readonly string _log_dir_path;

        /// <summary>
        /// 落盘游标——已写入磁盘的条数。
        /// </summary>
        private int _drain_cursor;

        /// <summary>
        /// 拉取游标——已被通道取走的条数。
        /// </summary>
        private int _pull_cursor;

        /// <summary>
        /// 落盘失败累计次数——失败时不静默，在下次成功落盘时随日志一并写出。
        /// </summary>
        private int _failed_append_count;
        /// <summary>
        /// 内容被保留字符替换的累计个数——汇总出声后归零。
        /// </summary>
        private int _sanitized_count;
        /// <summary>
        /// 全量日志文件是否已写过版本头。
        /// </summary>
        private bool _logs_head_written;
        /// <summary>
        /// 错误速查文件是否已写过版本头。
        /// </summary>
        private bool _err_head_written;

        /// <summary>
        /// 落盘定时器。
        /// </summary>
        private Timer? _timer;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造日志模块——接入开时准备目录并启动帧外落盘定时器。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="enabled">是否启用落盘与目录。</param>
        public K_Log(I_File_IO file_io, bool enabled)
        {
            _lock = new object();
            _queue = new List<Log_Entry>();
            _file_io = file_io;
            _enabled = enabled;
            _drain_cursor = 0;
            _pull_cursor = 0;
            _failed_append_count = 0;
            _sanitized_count = 0;
            _logs_head_written = false;
            _err_head_written = false;
            _timer = null;
            _disposed = false;
            if (enabled == true)
            {
                _log_dir_path = Prepare_Dir();
                _timer = new Timer(On_Flush_Tick, null, Flush_Interval_Ms_Value, Flush_Interval_Ms_Value);
            }
            else
            {
                _log_dir_path = string.Empty;
            }
        }

        /// <summary>
        /// 本实例的日志目录绝对路径——接入关时为空串。
        /// </summary>
        public string Log_Dir_Path
        {
            get
            {
                return _log_dir_path;
            }
        }

        /// <summary>
        /// 队列当前长度——每次写入自增。
        /// </summary>
        internal int Queue_Length
        {
            get
            {
                lock (_lock)
                {
                    return _queue.Count;
                }
            }
        }

        /// <summary>
        /// 落盘游标。
        /// </summary>
        internal int Drain_Cursor
        {
            get
            {
                lock (_lock)
                {
                    return _drain_cursor;
                }
            }
        }

        /// <summary>
        /// 拉取游标。
        /// </summary>
        internal int Pull_Cursor
        {
            get
            {
                lock (_lock)
                {
                    return _pull_cursor;
                }
            }
        }

        /// <summary>
        /// 写一条日志——时间戳在入口处生成，级别非 1/2/3 一律按 INFO 处理。
        /// </summary>
        /// <param name="level">级别：1 INFO / 2 WARN / 3 ERR。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="context">日志内容。</param>
        public void Log_Write(int level, string from, string context)
        {
            string level_text = Resolve_Level_Text(level);
            string time_text = DateTime.Now.ToString("HH_mm_ss.fff");
            Log_Entry entry = new Log_Entry(time_text, level_text, from, context);
            lock (_lock)
            {
                if (_disposed == true)
                {
                    return;
                }
                _queue.Add(entry);
            }
        }

        /// <summary>
        /// 拉取增量日志——自拉取游标起最多 <see cref="Pull_Max_Count_Value"/> 条。
        /// </summary>
        /// <param name="count">本次拉取条数；无新增为 0。</param>
        /// <returns>条目行文本（一行一条，含行尾换行）；无新增为空串。</returns>
        internal string Pull_Logs(out int count)
        {
            lock (_lock)
            {
                int available = _queue.Count - _pull_cursor;
                if (available <= 0)
                {
                    count = 0;
                    return string.Empty;
                }
                int take = available;
                if (take > Pull_Max_Count_Value)
                {
                    take = Pull_Max_Count_Value;
                }
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < take; i = i + 1)
                {
                    Log_Entry entry = _queue[_pull_cursor + i];
                    string line = entry.To_Entry_Line(_pull_cursor + i + 1, out _);
                    builder.Append(line);
                    builder.Append(Format_Keys.Line_End);
                }
                _pull_cursor = _pull_cursor + take;
                count = take;
                return builder.ToString();
            }
        }

        /// <summary>
        /// 关闭日志模块——停落盘定时器并做最后一次落盘。
        /// </summary>
        public void Dispose()
        {
            Timer? timer;
            lock (_lock)
            {
                if (_disposed == true)
                {
                    return;
                }
                _disposed = true;
                timer = _timer;
                _timer = null;
            }
            if (timer != null)
            {
                timer.Dispose();
            }
            if (_enabled == true)
            {
                Flush_Once();
            }
        }

        /// <summary>
        /// 落盘定时回调——帧外执行。
        /// </summary>
        /// <param name="state">忽略。</param>
        private void On_Flush_Tick(object? state)
        {
            Flush_Once();
        }

        /// <summary>
        /// 落盘一次——自落盘游标起追加写全量日志与错误速查；失败回退游标，下轮重试。
        /// </summary>
        private void Flush_Once()
        {
            int start;
            string logs_text;
            string err_text;
            lock (_lock)
            {
                start = _drain_cursor;
                if (start >= _queue.Count)
                {
                    return;
                }
                StringBuilder logs = new StringBuilder();
                StringBuilder errs = new StringBuilder();
                for (int i = start; i < _queue.Count; i = i + 1)
                {
                    Log_Entry entry = _queue[i];
                    int sanitized;
                    string line = entry.To_Entry_Line(i + 1, out sanitized);
                    if (sanitized > 0)
                    {
                        _sanitized_count = _sanitized_count + sanitized;
                    }
                    logs.Append(line);
                    logs.Append(Format_Keys.Line_End);
                    if (string.Equals(entry.Level_Text, Level_Text_Err, StringComparison.Ordinal) == true)
                    {
                        errs.Append(line);
                        errs.Append(Format_Keys.Line_End);
                    }
                }
                logs_text = logs.ToString();
                err_text = errs.ToString();
            }
            bool ok = Try_Append(logs_text, err_text);
            lock (_lock)
            {
                if (ok == true)
                {
                    _drain_cursor = _queue.Count;
                    if (_failed_append_count > 0 || _sanitized_count > 0)
                    {
                        // 汇总文案自带全角分隔符——若用半角竖线，本条自身会产生替换计数、下批再报，形成自激
                        string notice = "落盘异常汇总 ｜ 失败=" + _failed_append_count.ToString(CultureInfo.InvariantCulture)
                            + " ｜ 保留字符替换=" + _sanitized_count.ToString(CultureInfo.InvariantCulture);
                        Log_Entry notice_entry = new Log_Entry(DateTime.Now.ToString("HH_mm_ss.fff"), Level_Text_Warn, "K_Log", notice);
                        _queue.Add(notice_entry);
                    }
                    _failed_append_count = 0;
                    _sanitized_count = 0;
                }
                else
                {
                    _drain_cursor = start;
                    _failed_append_count = _failed_append_count + 1;
                }
            }
        }

        /// <summary>
        /// 尝试追加写两个文件——任一步失败即整体按失败处理（下轮重试）。
        /// </summary>
        /// <param name="logs_text">全量日志文本。</param>
        /// <param name="err_text">错误速查文本。</param>
        /// <returns>成功返回 true。</returns>
        private bool Try_Append(string logs_text, string err_text)
        {
            try
            {
                if (logs_text.Length > 0)
                {
                    if (_logs_head_written == false)
                    {
                        _file_io.Append_Text(Log_File_Path, Build_File_Head());
                        _logs_head_written = true;
                    }
                    _file_io.Append_Text(Log_File_Path, logs_text);
                }
                if (err_text.Length > 0)
                {
                    if (_err_head_written == false)
                    {
                        _file_io.Append_Text(Err_File_Path, Build_File_Head());
                        _err_head_written = true;
                    }
                    _file_io.Append_Text(Err_File_Path, err_text);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
        /// <summary>
        /// 组装日志文件的版本头——版本头 + 日志标题行（条目行随其后追加）。
        /// </summary>
        /// <returns>头部文本（含行尾）。</returns>
        private static string Build_File_Head()
        {
            StringBuilder builder = new StringBuilder();
            K_Text.Append_Version_Head(builder, Format_Keys.Kind_Log);
            K_Text.Append_Title(builder, Format_Keys.Title_Log, string.Empty);
            return builder.ToString();
        }

        /// <summary>
        /// 全量日志文件路径。
        /// </summary>
        private string Log_File_Path
        {
            get
            {
                return Path.Combine(_log_dir_path, Log_File_Name);
            }
        }

        /// <summary>
        /// 错误速查文件路径。
        /// </summary>
        private string Err_File_Path
        {
            get
            {
                return Path.Combine(_log_dir_path, Err_File_Name);
            }
        }

        /// <summary>
        /// 级别文本解析——非 1/2/3 一律按 INFO。
        /// </summary>
        /// <param name="level">级别值。</param>
        /// <returns>级别文本。</returns>
        private static string Resolve_Level_Text(int level)
        {
            if (level == Log_Levels.Log_Level_Warn)
            {
                return Level_Text_Warn;
            }
            if (level == Log_Levels.Log_Level_Err)
            {
                return Level_Text_Err;
            }
            return Level_Text_Info;
        }

        /// <summary>
        /// 准备本次运行的日志目录——先清旧目录，再建唯一时间戳目录。
        /// </summary>
        /// <returns>目录绝对路径。</returns>
        private string Prepare_Dir()
        {
            string root = Path.Combine(_file_io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, Keel_Dirs.Runtime_Log_Dir);
            Clean_Old_Dirs(root);
            string dir = Resolve_New_Dir(root);
            _file_io.Create_Directory(dir);
            return dir;
        }

        /// <summary>
        /// 清理旧日志目录——为本次运行腾位，删到只剩 N-1 个（含本次新建的正好 N 个）。
        /// </summary>
        /// <param name="root">日志根目录。</param>
        private void Clean_Old_Dirs(string root)
        {
            try
            {
                string[] names = _file_io.List_Directories(root);
                int keep = Max_Log_Dir_Count_Value - 1;
                if (names.Length <= keep)
                {
                    return;
                }
                List<string> sorted = new List<string>(names);
                sorted.Sort(StringComparer.Ordinal);
                int extra = sorted.Count - keep;
                for (int i = 0; i < extra; i = i + 1)
                {
                    _file_io.Delete_Directory(Path.Combine(root, sorted[i]));
                }
            }
            catch (Exception ex)
            {
                Log_Write(Log_Levels.Log_Level_Err, "K_Log", "日志目录清理失败 ｜ " + ex.Message);
            }
        }

        /// <summary>
        /// 解析本次运行的日志目录名——时间戳目录已存在时追加递增序号。
        /// </summary>
        /// <param name="root">日志根目录。</param>
        /// <returns>目录绝对路径。</returns>
        private string Resolve_New_Dir(string root)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string candidate = Path.Combine(root, stamp);
            int suffix = 1;
            while (_file_io.Directory_Exists(candidate) == true)
            {
                suffix = suffix + 1;
                candidate = Path.Combine(root, stamp + "_" + suffix.ToString());
            }
            return candidate;
        }
    }
}
