using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 内核日志模块——统一出声出口的实现：内存队列 + 双游标 + 帧外批量落盘。
    /// 内核自身与未来宿主、外观层、全局日志一律经本模块发声；落盘与拉取都在内核帧外进行。
    /// </summary>
    public sealed class KRT_Log : I_Log, IDisposable
    {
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
        private readonly List<KRT_Log_Entry> _queue;

        /// <summary>
        /// 文件 IO——落盘与目录清理经它执行。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 事实帧号提供器——写条目时由内核查询当前帧号；缺省或返回 null 即帧外写入（条目该段留空）。
        /// </summary>
        private readonly Func<int?>? _frame_index_provider;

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
        /// 汇总出声的跃迁状态——处于告警态时为 true；仅在由「无」转「有」时出声一次（上升沿），持续期间静默。
        /// </summary>
        private bool _summary_active;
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
        /// 构造日志模块——目录由运行目录管理分配，接入开时启动帧外落盘定时器。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="enabled">是否启用落盘。</param>
        /// <param name="dir_path">本次运行的目录——接入关时为空串。</param>
        /// <param name="frame_index_provider">事实帧号提供器——帧外写入传 null。</param>
        public KRT_Log(I_File_IO file_io, bool enabled, string dir_path, Func<int?>? frame_index_provider)
        {
            _lock = new object();
            _queue = new List<KRT_Log_Entry>();
            _file_io = file_io;
            _frame_index_provider = frame_index_provider;
            _enabled = enabled;
            _drain_cursor = 0;
            _pull_cursor = 0;
            _failed_append_count = 0;
            _sanitized_count = 0;
            _summary_active = false;
            _logs_head_written = false;
            _err_head_written = false;
            _timer = null;
            _disposed = false;
            if (enabled == true)
            {
                _log_dir_path = dir_path;
                _timer = new Timer(On_Flush_Tick, null, Flush_Interval_Ms_Value, Flush_Interval_Ms_Value);
            }
            else
            {
                _log_dir_path = string.Empty;
            }
        }

        /// <summary>
        /// 队列当前长度——每次写入自增。
        /// </summary>
        public int Queue_Length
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
        public int Drain_Cursor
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
        public int Pull_Cursor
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
        /// 写一条日志——时间戳与帧号在入口处取定，级别非 1/2/3 一律按 INFO 处理。
        /// </summary>
        /// <param name="level">级别：1 INFO / 2 WARN / 3 ERR。</param>
        /// <param name="from">来源标识。</param>
        /// <param name="context">日志内容。</param>
        public void Log_Write(int level, string from, string context)
        {
            string level_text = Resolve_Level_Text(level);
            string time_text = DateTime.Now.ToString("HH_mm_ss.fff");
            int? frame_index = null;
            if (_frame_index_provider != null)
            {
                frame_index = _frame_index_provider();
            }
            KRT_Log_Entry entry = new KRT_Log_Entry(frame_index, time_text, level_text, from, context);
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
        public string Pull_Logs(out int count)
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
                    KRT_Log_Entry entry = _queue[_pull_cursor + i];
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
        /// 汇总出声为上升沿语义——仅由「无」转「有」时报一次，持续告警期间静默（测试可直接驱动本入口）。
        /// </summary>
        public void Flush_Once()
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
                    KRT_Log_Entry entry = _queue[i];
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
                    bool has_issue = _failed_append_count > 0 || _sanitized_count > 0;
                    if (has_issue == true)
                    {
                        // 上升沿出声——仅由「无」转「有」时报一次，持续告警期间静默
                        if (_summary_active == false)
                        {
                            // 汇总文案自带全角分隔符——若用半角竖线，本条自身会产生替换计数、下批再报，形成自激
                            string notice = "落盘异常汇总 ｜ 失败=" + _failed_append_count.ToString(CultureInfo.InvariantCulture)
                                + " ｜ 保留字符替换=" + _sanitized_count.ToString(CultureInfo.InvariantCulture);
                            KRT_Log_Entry notice_entry = new KRT_Log_Entry(null, DateTime.Now.ToString("HH_mm_ss.fff"), Level_Text_Warn, "KRT_Log", notice);
                            _queue.Add(notice_entry);
                            _summary_active = true;
                        }
                    }
                    else
                    {
                        _summary_active = false;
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
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Log);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Log, string.Empty);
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

    }
}
