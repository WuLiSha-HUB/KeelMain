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
    /// 运行目录管理——一次内核运行的产物根：从索引分配唯一 ID、建目录、按阈值清理旧目录。
    /// 日志与帧两族产物同住目录内；索引读写经命名互斥串行化（跨进程防抢号）。
    /// 索引形态 → design-persist.md §8.6；目录策略 → design-observation.md §5.1。
    /// </summary>
    public sealed class KRT_Run_Dir
    {
        /// <summary>
        /// 索引文件名——与运行目录并列。
        /// </summary>
        private const string Index_File_Name = "index.txt";

        /// <summary>
        /// 运行目录保留上限——索引条目数超过它才触发清理。
        /// </summary>
        private const int Max_Run_Dir_Count_Value = 110;

        /// <summary>
        /// 单次清理个数——超限时删最旧的一批。
        /// </summary>
        private const int Clean_Run_Dir_Count_Value = 10;

        /// <summary>
        /// 索引读写互斥名——跨进程串行化 ID 分配。
        /// </summary>
        private const string Mutex_Name = "Keel_Run_Index";

        /// <summary>
        /// 互斥等待上限（毫秒）——超时出声回落，不阻塞启动。
        /// </summary>
        private const int Mutex_Wait_Ms_Value = 2000;

        /// <summary>
        /// ID 零填充格式。
        /// </summary>
        private const string Id_Format = "D4";

        /// <summary>
        /// 索引条目——ID 与目录名成对。
        /// </summary>
        private struct Entry
        {
            /// <summary>
            /// 运行目录 ID。
            /// </summary>
            public int Id;

            /// <summary>
            /// 目录名。
            /// </summary>
            public string Name;
        }

        /// <summary>
        /// 文件 IO——目录操作与索引读写经它执行。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 是否启用——接入关时不建目录、不写索引。
        /// </summary>
        private readonly bool _enabled;

        /// <summary>
        /// 运行目录根——各次运行目录的父目录。
        /// </summary>
        private readonly string _root_path;

        /// <summary>
        /// 本次运行的目录绝对路径——接入关时为空串。
        /// </summary>
        private readonly string _run_dir_path;

        /// <summary>
        /// 本次清理删除的目录数。
        /// </summary>
        private readonly int _clean_deleted;

        /// <summary>
        /// 本次清理跳过的目录数——不存在或删除失败。
        /// </summary>
        private readonly int _clean_skipped;

        /// <summary>
        /// 索引读写的问题描述——成功为空串（由内核在日志出口就绪后出声）。
        /// </summary>
        private readonly string _error;

        /// <summary>
        /// 构造并准备运行目录——取索引水位分配 ID、登记并清理超限旧目录。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="enabled">是否启用——接入关时不出目录、不写索引。</param>
        public KRT_Run_Dir(I_File_IO file_io, bool enabled)
        {
            _file_io = file_io;
            _enabled = enabled;
            _root_path = Path.Combine(file_io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root, Keel_Dirs.Runtime_Log_Dir);
            _run_dir_path = string.Empty;
            _clean_deleted = 0;
            _clean_skipped = 0;
            _error = string.Empty;
            if (enabled == false)
            {
                return;
            }
            string name = string.Empty;
            int deleted = 0;
            int skipped = 0;
            string problem = string.Empty;
            _file_io.Create_Directory(_root_path);
            Mutex? mutex = null;
            bool held = false;
            try
            {
                mutex = new Mutex(false, Mutex_Name);
                held = mutex.WaitOne(Mutex_Wait_Ms_Value);
                if (held == false)
                {
                    problem = "索引互斥等待超时 ｜ 本次 ID 分配可能与其他实例冲突";
                }
                List<Entry> entries = new List<Entry>();
                int next_id = Resolve_Next_Id(entries);
                int id = next_id;
                name = Format_Name(id);
                Entry current = new Entry();
                current.Id = id;
                current.Name = name;
                entries.Add(current);
                Clean_Old_Dirs(entries, id, out deleted, out skipped);
                Save_Index(id + 1, entries);
            }
            catch (Exception ex)
            {
                problem = ex.GetType().Name + ": " + ex.Message;
            }
            finally
            {
                if (mutex != null && held == true)
                {
                    mutex.ReleaseMutex();
                }
                if (mutex != null)
                {
                    mutex.Dispose();
                }
            }
            if (name.Length == 0)
            {
                name = Format_Fallback_Name();
            }
            _run_dir_path = Path.Combine(_root_path, name);
            try
            {
                _file_io.Create_Directory(_run_dir_path);
            }
            catch (Exception ex)
            {
                if (problem.Length == 0)
                {
                    problem = "运行目录建立失败 ｜ " + ex.GetType().Name + ": " + ex.Message;
                }
            }
            _clean_deleted = deleted;
            _clean_skipped = skipped;
            _error = problem;
        }

        /// <summary>
        /// 运行目录根路径。
        /// </summary>
        public string Root_Path
        {
            get
            {
                return _root_path;
            }
        }

        /// <summary>
        /// 本次运行的目录绝对路径——接入关时为空串。
        /// </summary>
        public string Run_Dir_Path
        {
            get
            {
                return _run_dir_path;
            }
        }

        /// <summary>
        /// 本次清理删除的目录数。
        /// </summary>
        public int Clean_Deleted_Count
        {
            get
            {
                return _clean_deleted;
            }
        }

        /// <summary>
        /// 本次清理跳过的目录数。
        /// </summary>
        public int Clean_Skipped_Count
        {
            get
            {
                return _clean_skipped;
            }
        }

        /// <summary>
        /// 索引读写的问题描述——成功为空串。
        /// </summary>
        public string Error
        {
            get
            {
                return _error;
            }
        }

        /// <summary>
        /// 索引文件路径。
        /// </summary>
        private string Index_Path
        {
            get
            {
                return Path.Combine(_root_path, Index_File_Name);
            }
        }

        /// <summary>
        /// 解析下一个可用 ID——索引可用时取水位，索引缺失或损坏时从磁盘目录名重建。
        /// </summary>
        /// <param name="entries">输出——已登记的索引条目。</param>
        /// <returns>下一个可用 ID。</returns>
        private int Resolve_Next_Id(List<Entry> entries)
        {
            bool loaded = false;
            int water = 0;
            int max_id = 0;
            if (_file_io.Exists(Index_Path) == true)
            {
                try
                {
                    string text = _file_io.Read_Text(Index_Path);
                    string[] lines = text.Split('\n');
                    for (int i = 0; i < lines.Length; i = i + 1)
                    {
                        string line = lines[i].Trim();
                        string key;
                        string value;
                        if (KRT_Text.Try_Split_Key_Value(line, out key, out value) == false)
                        {
                            continue;
                        }
                        if (string.Equals(key, Format_Keys.Next_Id_Key, StringComparison.Ordinal) == true)
                        {
                            int parsed;
                            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) == true)
                            {
                                water = parsed;
                            }
                        }
                        else if (string.Equals(key, Format_Keys.Dir_Key, StringComparison.Ordinal) == true)
                        {
                            string[] parts = KRT_Text.Split_Values(value);
                            if (parts.Length == 2)
                            {
                                int id;
                                if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out id) == true)
                                {
                                    // 读取侧与写入侧同判据——目录名不合「ID_时间戳」全形态或与 ID 不一致的条目一并丢弃
                                    int name_id;
                                    if (Try_Parse_Name(parts[1], out name_id) == true && name_id == id)
                                    {
                                        Entry entry = new Entry();
                                        entry.Id = id;
                                        entry.Name = parts[1];
                                        entries.Add(entry);
                                        if (id > max_id)
                                        {
                                            max_id = id;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    loaded = true;
                }
                catch (Exception)
                {
                    entries.Clear();
                    loaded = false;
                }
            }
            if (loaded == false)
            {
                Rebuild_From_Disk(entries);
                for (int i = 0; i < entries.Count; i = i + 1)
                {
                    if (entries[i].Id > max_id)
                    {
                        max_id = entries[i].Id;
                    }
                }
                water = 0;
            }
            if (water <= max_id)
            {
                water = max_id + 1;
            }
            return water;
        }

        /// <summary>
        /// 从磁盘目录名重建条目——目录名形如「ID_时间戳」，解析失败者忽略（非本格式的旧目录）。
        /// </summary>
        /// <param name="entries">输出——重建出的条目。</param>
        private void Rebuild_From_Disk(List<Entry> entries)
        {
            string[] names = _file_io.List_Directories(_root_path);
            for (int i = 0; i < names.Length; i = i + 1)
            {
                int id;
                if (Try_Parse_Name(names[i], out id) == true)
                {
                    Entry entry = new Entry();
                    entry.Id = id;
                    entry.Name = names[i];
                    entries.Add(entry);
                }
            }
        }

        /// <summary>
        /// 清理超限旧目录——条目数超上限时删最旧的一批（不动本次新建的）。
        /// </summary>
        /// <param name="entries">索引条目（含本次新建）；被删条目随之移出。</param>
        /// <param name="current_id">本次运行的 ID——永不删除。</param>
        /// <param name="deleted">输出——删除成功数。</param>
        /// <param name="skipped">输出——跳过数（不存在或删除失败）。</param>
        private void Clean_Old_Dirs(List<Entry> entries, int current_id, out int deleted, out int skipped)
        {
            deleted = 0;
            skipped = 0;
            if (entries.Count <= Max_Run_Dir_Count_Value)
            {
                return;
            }
            entries.Sort(Compare_Entry);
            List<Entry> removed = new List<Entry>();
            int index = 0;
            while (index < entries.Count && deleted + skipped < Clean_Run_Dir_Count_Value)
            {
                Entry entry = entries[index];
                index = index + 1;
                if (entry.Id == current_id)
                {
                    continue;
                }
                string path = Path.Combine(_root_path, entry.Name);
                try
                {
                    if (_file_io.Directory_Exists(path) == false)
                    {
                        skipped = skipped + 1;
                        removed.Add(entry);
                    }
                    else
                    {
                        _file_io.Delete_Directory(path);
                        deleted = deleted + 1;
                        removed.Add(entry);
                    }
                }
                catch (Exception)
                {
                    skipped = skipped + 1;
                }
            }
            for (int i = 0; i < removed.Count; i = i + 1)
            {
                entries.Remove(removed[i]);
            }
        }

        /// <summary>
        /// 写索引——水位与目录清单全量重写（原子覆写）。
        /// </summary>
        /// <param name="next_id">下一个可用 ID。</param>
        /// <param name="entries">登记条目。</param>
        private void Save_Index(int next_id, List<Entry> entries)
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Run_Index);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Index, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Next_Id_Key, next_id.ToString(CultureInfo.InvariantCulture));
            entries.Sort(Compare_Entry);
            for (int i = 0; i < entries.Count; i = i + 1)
            {
                string[] values = new string[2];
                values[0] = entries[i].Id.ToString(CultureInfo.InvariantCulture);
                values[1] = entries[i].Name;
                KRT_Text.Append_Values(builder, Format_Keys.Dir_Key, values);
            }
            _file_io.Write_Text(Index_Path, builder.ToString());
        }

        /// <summary>
        /// 生成运行目录名——ID 零填充前缀 + 本地时间戳。
        /// </summary>
        /// <param name="id">运行目录 ID。</param>
        /// <returns>目录名。</returns>
        private static string Format_Name(int id)
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            return id.ToString(Id_Format, CultureInfo.InvariantCulture) + "_" + stamp;
        }

        /// <summary>
        /// 生成兜底目录名——索引链异常时仍保证本次运行有落脚目录。
        /// </summary>
        /// <returns>目录名。</returns>
        private static string Format_Fallback_Name()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            return "0000_" + stamp;
        }

        /// <summary>
        /// 解析目录名中的 ID——「ID_时间戳」前缀数字。
        /// </summary>
        /// <param name="name">目录名。</param>
        /// <param name="id">输出——解析出的 ID。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Parse_Name(string name, out int id)
        {
            id = 0;
            int separator = name.IndexOf('_');
            if (separator <= 0)
            {
                return false;
            }
            string head = name.Substring(0, separator);
            string rest = name.Substring(separator + 1);
            if (Is_Timestamp_Text(rest) == false)
            {
                return false;
            }
            return int.TryParse(head, NumberStyles.Integer, CultureInfo.InvariantCulture, out id);
        }
        /// <summary>
        /// 判定文本是否为时间戳形态——「yyyyMMdd_HHmmss」共 15 字符，第 8 位为下划线，其余为数字。
        /// 用于把旧格式目录名（纯时间戳，无 ID 前缀）排除在索引之外。
        /// </summary>
        /// <param name="text">待判定文本。</param>
        /// <returns>是时间戳形态返回 true。</returns>
        private static bool Is_Timestamp_Text(string text)
        {
            if (text.Length != 15)
            {
                return false;
            }
            if (text[8] != '_')
            {
                return false;
            }
            for (int i = 0; i < text.Length; i = i + 1)
            {
                if (i == 8)
                {
                    continue;
                }
                if (char.IsDigit(text[i]) == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 条目排序——按 ID 升序。
        /// </summary>
        /// <param name="left">左条目。</param>
        /// <param name="right">右条目。</param>
        /// <returns>比较结果。</returns>
        private static int Compare_Entry(Entry left, Entry right)
        {
            return left.Id.CompareTo(right.Id);
        }
    }
}
