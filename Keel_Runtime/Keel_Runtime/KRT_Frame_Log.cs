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
    /// 帧落盘模块——滚动窗口回收帧的稀疏落盘：只写有内容的帧，空帧整帧不落。
    /// 帧内不做 IO：内核线程只入队，落盘由帧外定时器批量追加；失败出声、不阻断内核。
    /// 回读由 K_Frame_Reader 承担（复现链 → design-keel.md §5.3）。格式规范 → design-persist.md §8.5。
    /// </summary>
    public sealed class KRT_Frame_Log : IDisposable
    {
        /// <summary>
        /// 帧数据文件名。
        /// </summary>
        private const string Frame_File_Name = "frames.txt";

        /// <summary>
        /// 录像头文件名——独立一份，只写一次。
        /// </summary>
        private const string Head_File_Name = "framehead.txt";

        /// <summary>
        /// 落盘周期（毫秒）。
        /// </summary>
        private const int Flush_Interval_Ms_Value = 1000;

        /// <summary>
        /// 待落盘条目——帧号与其帧内容成对。
        /// </summary>
        private struct Pending_Frame
        {
            /// <summary>
            /// 事实帧号。
            /// </summary>
            public int Frame_Index;

            /// <summary>
            /// 帧内容。
            /// </summary>
            public Frame_Row Row;
        }

        /// <summary>
        /// 队列的互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 待落盘队列——按提交序追加，落盘后自队首移除。
        /// </summary>
        private readonly List<Pending_Frame> _queue;

        /// <summary>
        /// 文件 IO。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 出声出口。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 是否启用落盘——接入关时不落盘、不写文件。
        /// </summary>
        private readonly bool _enabled;

        /// <summary>
        /// 本次运行的目录——与日志同目录；接入关时为空串。
        /// </summary>
        private readonly string _dir_path;

        /// <summary>
        /// 落盘定时器——接入关时为 null。
        /// </summary>
        private Timer? _timer;

        /// <summary>
        /// 帧文件版本头是否已写——首帧落盘时写一次。
        /// </summary>
        private bool _head_written;

        /// <summary>
        /// 录像头是否已写——只写一次。
        /// </summary>
        private bool _frame_head_written;

        /// <summary>
        /// 落盘失败累计次数——不静默，随下次成功落盘一并出声。
        /// </summary>
        private int _failed_count;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造帧落盘模块。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="log">出声出口。</param>
        /// <param name="enabled">是否启用落盘——随观测接入。</param>
        /// <param name="dir_path">本次运行目录（与日志同目录；接入关或为空串即不启用）。</param>
        public KRT_Frame_Log(I_File_IO file_io, I_Log log, bool enabled, string dir_path)
        {
            _lock = new object();
            _queue = new List<Pending_Frame>();
            _file_io = file_io;
            _log = log;
            bool active = enabled;
            if (string.IsNullOrEmpty(dir_path) == true)
            {
                active = false;
            }
            _enabled = active;
            if (active == true)
            {
                _dir_path = dir_path;
            }
            else
            {
                _dir_path = string.Empty;
            }
            _timer = null;
            _head_written = false;
            _frame_head_written = false;
            _failed_count = 0;
            _disposed = false;
            if (_enabled == true)
            {
                _timer = new Timer(On_Flush_Tick, null, Flush_Interval_Ms_Value, Flush_Interval_Ms_Value);
            }
        }

        /// <summary>
        /// 是否启用落盘。
        /// </summary>
        public bool Enabled
        {
            get
            {
                return _enabled;
            }
        }

        /// <summary>
        /// 提交一帧——空帧（无有效槽且六轴全 0）整帧丢弃，不落盘。
        /// </summary>
        /// <param name="frame_index">事实帧号。</param>
        /// <param name="row">帧内容。</param>
        public void Append(int frame_index, Frame_Row row)
        {
            if (_enabled == false || _disposed == true)
            {
                return;
            }
            if (Has_Content(row) == false)
            {
                return;
            }
            Pending_Frame pending = new Pending_Frame();
            pending.Frame_Index = frame_index;
            pending.Row = row;
            lock (_lock)
            {
                _queue.Add(pending);
            }
        }

        /// <summary>
        /// 写录像头——启动参数与结构常量，只写一次（首次调用生效）。
        /// 不含装配配置（装配由代码承载，2026-11-27 裁决）——复现靠「同版本内核 + 同代码 + 种子 + 帧池」。
        /// </summary>
        /// <param name="seed">实际使用的随机数种子。</param>
        /// <param name="step_ms">逻辑步长（毫秒）。</param>
        /// <param name="pool_watermark">内存保留上限帧数。</param>
        /// <param name="pool_reclaim_count">单次回收帧数。</param>
        public void Write_Head_Once(string seed, int step_ms, int pool_watermark, int pool_reclaim_count)
        {
            if (_enabled == false || _disposed == true)
            {
                return;
            }
            lock (_lock)
            {
                if (_frame_head_written == true)
                {
                    return;
                }
                _frame_head_written = true;
            }
            try
            {
                StringBuilder builder = new StringBuilder();
                KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Frame_Head);
                KRT_Text.Append_Title(builder, Format_Keys.Title_Head, string.Empty);
                KRT_Text.Append_Safe_Value(builder, Format_Keys.Seed_Key, seed, _log, "KRT_Frame_Log");
                KRT_Text.Append_Value(builder, Format_Keys.Step_Ms_Key, step_ms.ToString(CultureInfo.InvariantCulture));
                KRT_Text.Append_Value(builder, Format_Keys.Slot_Max_Key, Frame_Row.Slot_Max.ToString(CultureInfo.InvariantCulture));
                KRT_Text.Append_Value(builder, Format_Keys.Axis_Slot_Count_Key, Frame_Row.Axis_Slot_Count.ToString(CultureInfo.InvariantCulture));
                KRT_Text.Append_Value(builder, Format_Keys.Player_Max_Key, Frame_Row.Player_Max.ToString(CultureInfo.InvariantCulture));
                KRT_Text.Append_Value(builder, Format_Keys.Pool_Watermark_Key, pool_watermark.ToString(CultureInfo.InvariantCulture));
                KRT_Text.Append_Value(builder, Format_Keys.Pool_Reclaim_Count_Key, pool_reclaim_count.ToString(CultureInfo.InvariantCulture));
                _file_io.Write_Text(Head_File_Path, builder.ToString());
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "KRT_Frame_Log", "录像头写入失败 ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        /// <summary>
        /// 关闭帧落盘模块——停定时器并做最后一次落盘。
        /// </summary>
        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed == true)
                {
                    return;
                }
                _disposed = true;
            }
            Timer? timer = _timer;
            if (timer != null)
            {
                timer.Dispose();
                _timer = null;
            }
            Flush_Once();
        }

        /// <summary>
        /// 落盘定时回调——帧外执行。
        /// </summary>
        /// <param name="state">未使用。</param>
        private void On_Flush_Tick(object? state)
        {
            Flush_Once();
        }

        /// <summary>
        /// 落盘一次——自队首起拼接并追加写帧数据文件；失败即计数出声，不阻断内核。
        /// </summary>
        public void Flush_Once()
        {
            string text;
            int count;
            lock (_lock)
            {
                count = _queue.Count;
                if (count == 0)
                {
                    return;
                }
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < count; i = i + 1)
                {
                    Append_Frame_Text(builder, _queue[i]);
                }
                text = builder.ToString();
            }
            bool ok = Try_Append(text);
            lock (_lock)
            {
                if (ok == true)
                {
                    _queue.RemoveRange(0, count);
                    if (_failed_count > 0)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Warn, "KRT_Frame_Log", "帧落盘重试成功 ｜ 累计失败=" + _failed_count.ToString(CultureInfo.InvariantCulture));
                        _failed_count = 0;
                    }
                }
                else
                {
                    _failed_count = _failed_count + 1;
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "KRT_Frame_Log", "帧落盘失败 ｜ 待写=" + count.ToString(CultureInfo.InvariantCulture) + " ｜ 累计失败=" + _failed_count.ToString(CultureInfo.InvariantCulture));
                }
            }
        }

        /// <summary>
        /// 尝试追加写帧数据文件——首次先写版本头。
        /// </summary>
        /// <param name="text">帧文本。</param>
        /// <returns>成功返回 true。</returns>
        private bool Try_Append(string text)
        {
            try
            {
                if (_head_written == false)
                {
                    StringBuilder head = new StringBuilder();
                    KRT_Text.Append_Version_Head(head, Format_Keys.Kind_Frame_Log);
                    _file_io.Append_Text(Frame_File_Path, head.ToString());
                    _head_written = true;
                }
                _file_io.Append_Text(Frame_File_Path, text);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// 拼接一帧的文本——帧标题 + 稀疏 KV（只写有数据的槽与轴）。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="pending">待写条目。</param>
        private static void Append_Frame_Text(StringBuilder builder, Pending_Frame pending)
        {
            KRT_Text.Append_Title(builder, pending.Frame_Index.ToString(CultureInfo.InvariantCulture), string.Empty);
            Frame_Row row = pending.Row;
            int slot_count = row.Slot_Count;
            for (int i = 0; i < slot_count; i = i + 1)
            {
                Frame_Slot slot = row.Slots[i];
                if (slot.Op == 0)
                {
                    continue;
                }
                string[] values = new string[5];
                values[0] = i.ToString(CultureInfo.InvariantCulture);
                values[1] = slot.Owner.ToString(CultureInfo.InvariantCulture);
                values[2] = slot.Op.ToString(CultureInfo.InvariantCulture);
                values[3] = slot.Arg_1.ToString(CultureInfo.InvariantCulture);
                values[4] = slot.Arg_2.ToString(CultureInfo.InvariantCulture);
                KRT_Text.Append_Values(builder, Format_Keys.Slot_Key, values);
            }
            for (int i = 0; i < Frame_Row.Axis_Slot_Count; i = i + 1)
            {
                int axis_value = row.Axis[i];
                if (axis_value == 0)
                {
                    continue;
                }
                string[] values = new string[2];
                values[0] = i.ToString(CultureInfo.InvariantCulture);
                values[1] = axis_value.ToString(CultureInfo.InvariantCulture);
                KRT_Text.Append_Values(builder, Format_Keys.Axis_Key, values);
            }
        }

        /// <summary>
        /// 判定帧是否有内容——任一有效槽的指令码非 0，或任一轴值非 0。
        /// </summary>
        /// <param name="row">帧内容。</param>
        /// <returns>有内容返回 true。</returns>
        private static bool Has_Content(Frame_Row row)
        {
            int slot_count = row.Slot_Count;
            for (int i = 0; i < slot_count; i = i + 1)
            {
                if (row.Slots[i].Op != 0)
                {
                    return true;
                }
            }
            for (int i = 0; i < Frame_Row.Axis_Slot_Count; i = i + 1)
            {
                if (row.Axis[i] != 0)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 帧数据文件路径。
        /// </summary>
        private string Frame_File_Path
        {
            get
            {
                return Path.Combine(_dir_path, Frame_File_Name);
            }
        }

        /// <summary>
        /// 录像头文件路径。
        /// </summary>
        private string Head_File_Path
        {
            get
            {
                return Path.Combine(_dir_path, Head_File_Name);
            }
        }
        /// <summary>
        /// 写一份状态快照——帧号 + 单元结构段 + 数据区整区文本，落运行目录的 snapshot_&lt;帧号&gt;.txt。
        /// 快照即复原输入：文件在即快照在，外部按文件存在与否判定；不随落盘队列批处理，写完即存。
        /// </summary>
        /// <param name="frame_index">取快照时的帧号（已执行到该帧）。</param>
        /// <param name="units_text">单元结构段全文（含 `#Units` 标题行），原样插入快照。</param>
        /// <param name="pack_text">数据区整区文本（含版本头的完整包文本，复原时原样喂回）。</param>
        public void Write_Snapshot(int frame_index, string units_text, string pack_text)
        {
            if (_enabled == false || _disposed == true)
            {
                return;
            }
            try
            {
                StringBuilder builder = new StringBuilder();
                KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Snapshot);
                KRT_Text.Append_Title(builder, Format_Keys.Title_Snapshot, string.Empty);
                KRT_Text.Append_Value(builder, Format_Keys.Frame_Index_Key, frame_index.ToString(CultureInfo.InvariantCulture));
                if (string.IsNullOrEmpty(units_text) == false)
                {
                    builder.Append(units_text);
                    if (units_text[units_text.Length - 1] != Format_Keys.Line_End)
                    {
                        builder.Append(Format_Keys.Line_End);
                    }
                }
                string body = pack_text;
                string pack_title = Format_Keys.Title_Mark + Format_Keys.Title_Pack;
                int pack_index = pack_text.IndexOf(pack_title, System.StringComparison.Ordinal);
                if (pack_index >= 0)
                {
                    body = pack_text.Substring(pack_index);
                }
                builder.Append(body);
                _file_io.Write_Text(Snapshot_File_Path(frame_index), builder.ToString());
            }
            catch (Exception ex)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "KRT_Frame_Log", "快照写入失败 ｜ frame=" + frame_index.ToString(CultureInfo.InvariantCulture) + " ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
        }
        /// <summary>
        /// 快照文件路径——snapshot_&lt;帧号&gt;.txt；一次运行可落多份，帧号即排序键。
        /// </summary>
        /// <param name="frame_index">帧号。</param>
        /// <returns>路径。</returns>
        private string Snapshot_File_Path(int frame_index)
        {
            return System.IO.Path.Combine(_dir_path, "snapshot_" + frame_index.ToString(CultureInfo.InvariantCulture) + ".txt");
        }
    }
}
