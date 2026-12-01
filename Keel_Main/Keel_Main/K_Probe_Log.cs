using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 内核探针账本——系统层探针指令的落账处，由内核服务单元 K_Cats_Core_Service 转交。
    /// 指令只登记「本帧结束后取什么」，取值统一在帧末全部阶段跑完后进行；
    /// 不写数据区、不碰帧序与注册表，因此开了探针与不开探针的世界状态逐字节相同。
    /// </summary>
    internal sealed class K_Probe_Log
    {
        /// <summary>
        /// 账本容量——超出后丢弃最早条目，永远保留最后 512 条。
        /// </summary>
        private const int Max_Entry_Count = 512;

        /// <summary>
        /// 单帧最多登记的请求数（等于帧结构槽数上限）。
        /// </summary>
        private const int Max_Request_Per_Frame = 3;

        /// <summary>
        /// 取值来源——内核自身的三类观测输出。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 已写入的账本条目（按发生顺序）。
        /// </summary>
        private readonly List<string> _entries;

        /// <summary>
        /// 本帧待取值的种类。
        /// </summary>
        private readonly List<int> _pending_kinds;

        /// <summary>
        /// 本帧待取值的标签（对应指令的 Arg_1）。
        /// </summary>
        private readonly List<int> _pending_labels;

        /// <summary>
        /// 账本与待办表互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 本帧待落盘的快照请求条数——快照不进账本，帧末由内核取值落盘。
        /// </summary>
        private int _pending_snapshot_count;
        /// <summary>
        /// 统一出声出口——内核注入。
        /// </summary>
        private I_Log _log;

        /// <summary>
        /// 构造探针账本。
        /// </summary>
        /// <param name="core">取值来源。</param>
        /// <param name="log">统一出声出口。</param>
        public K_Probe_Log(I_Core core, I_Log log)
        {
            _core = core;
            _log = log;
            _entries = new List<string>();
            _pending_kinds = new List<int>();
            _pending_labels = new List<int>();
            _lock = new object();
        }

        /// <summary>
        /// 本帧是否有待取值的请求。
        /// </summary>
        /// <returns>有待办返回 true。</returns>
        public bool Has_Pending()
        {
            lock (_lock)
            {
                return _pending_kinds.Count > 0;
            }
        }

        /// <summary>
        /// 接收一条探针指令——只登记请求，不在此刻取值。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">本槽。</param>
        public void Handle_Command(Frame_Span span, Frame_Slot slot)
        {
            int kind = slot.Op & 0xFFFF;
            if (kind == Probe_Ids.Probe_Command_Snapshot)
            {
                // 快照不进账本——登记请求，帧末由内核在帧外取值落盘
                lock (_lock)
                {
                    _pending_snapshot_count = _pending_snapshot_count + 1;
                }
                return;
            }
            lock (_lock)
            {
                if (_pending_kinds.Count >= Max_Request_Per_Frame)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Probe_Log", "单帧探针请求超限，本条被丢弃 ｜ frame=" + span.Frame_Index.ToString() + " ｜ kind=" + kind.ToString());
                    return;
                }
                _pending_kinds.Add(kind);
                _pending_labels.Add(slot.Arg_1);
            }
        }

        /// <summary>
        /// 帧末取值——在全部阶段跑完后调用，把本帧请求逐条取值写入账本。
        /// </summary>
        /// <param name="frame_index">本帧帧号。</param>
        public void Flush(int frame_index)
        {
            lock (_lock)
            {
                int count = _pending_kinds.Count;
                if (count == 0)
                {
                    return;
                }
                for (int i = 0; i < count; i = i + 1)
                {
                    string entry = Build_Entry(_pending_kinds[i], _pending_labels[i], frame_index);
                    if (entry.Length == 0)
                    {
                        continue;
                    }
                    _entries.Add(entry);
                    while (_entries.Count > Max_Entry_Count)
                    {
                        _entries.RemoveAt(0);
                    }
                }
                _pending_kinds.Clear();
                _pending_labels.Clear();
            }
        }

        /// <summary>
        /// 读账本——Probe 头 + 逐条取值全文。
        /// </summary>
        /// <returns>规范化串。</returns>
        public string Get_Log()
        {
            lock (_lock)
            {
                StringBuilder builder = new StringBuilder();
                KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Probe_Log);
                KRT_Text.Append_Title(builder, Format_Keys.Title_Probe, string.Empty);
                KRT_Text.Append_Value(builder, Format_Keys.Entry_Count_Key, _entries.Count.ToString());
                for (int i = 0; i < _entries.Count; i = i + 1)
                {
                    builder.Append(_entries[i]);
                }
                return builder.ToString();
            }
        }

        /// <summary>
        /// 清空账本——多次测试复用同一实例时使用。
        /// </summary>
        public void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
                _pending_kinds.Clear();
                _pending_labels.Clear();
            }
        }

        /// <summary>
        /// 按种类取一次值并组装成账本条目——未知种类出声并返回空串。
        /// </summary>
        /// <param name="kind">探针种类（指令号）。</param>
        /// <param name="label">标签（指令的 Arg_1）。</param>
        /// <param name="frame_index">本帧帧号。</param>
        /// <returns>账本条目；未知种类返回空串。</returns>
        private string Build_Entry(int kind, int label, int frame_index)
        {
            if (kind == Probe_Ids.Probe_Command_Core_Info)
            {
                return Build_Head(label, Format_Keys.Kind_Core_Info, frame_index) + Demote_Titles(_core.Get_Core_Info());
            }
            if (kind == Probe_Ids.Probe_Command_Space_Info)
            {
                return Build_Head(label, Format_Keys.Kind_Space_Info, frame_index) + Demote_Titles(_core.Data.Get_Space_Info());
            }
            if (kind == Probe_Ids.Probe_Command_Frame_View)
            {
                return Build_Head(label, Format_Keys.Kind_Frame_View, frame_index) + Demote_Titles(_core.Get_Frame_View());
            }
            if (kind == Probe_Ids.Probe_Command_Dump_All)
            {
                StringBuilder builder = new StringBuilder();
                builder.Append(Build_Head(label, "Dump_All", frame_index));
                builder.Append(Demote_Titles(_core.Get_Core_Info()));
                builder.Append(Demote_Titles(_core.Data.Get_Space_Info()));
                builder.Append(Demote_Titles(_core.Get_Frame_View()));
                return builder.ToString();
            }
            _log.Log_Write(Log_Levels.Log_Level_Warn, "K_Probe_Log", "未知探针种类 ｜ frame=" + frame_index.ToString() + " ｜ kind=" + kind.ToString());
            return string.Empty;
        }

        /// <summary>
        /// 组装条目头——「————Probe——————」+ 标签行。
        /// </summary>
        /// <param name="label">标签值。</param>
        /// <param name="kind_name">种类名。</param>
        /// <param name="frame_index">帧号。</param>
        /// <returns>条目头。</returns>
        private static string Build_Head(int label, string kind_name, int frame_index)
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Title(builder, "Entry", string.Empty);
            KRT_Text.Append_Value(builder, "Label", label.ToString());
            KRT_Text.Append_Value(builder, "Kind_Name", kind_name);
            KRT_Text.Append_Value(builder, Format_Keys.Frame_Index_Key, frame_index.ToString());
            return builder.ToString();
        }
        /// <summary>
        /// 把一段序列化文本的标题降一级——用于嵌入探针条目的内层串，避免与外层标题同级。
        /// </summary>
        /// <param name="text">原文本。</param>
        /// <returns>标题前多一个标题标识的文本。</returns>
        private static string Demote_Titles(string text)
        {
            if (text == null || text.Length == 0)
            {
                return string.Empty;
            }
            StringBuilder builder = new StringBuilder();
            string[] lines = text.Split(Format_Keys.Line_End);
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i];
                if (line.Length > 0 && line[0] == Format_Keys.Title_Mark)
                {
                    builder.Append(Format_Keys.Title_Mark);
                }
                builder.Append(line);
                if (i < lines.Length - 1)
                {
                    builder.Append(Format_Keys.Line_End);
                }
            }
            return builder.ToString();
        }
        /// <summary>
        /// 本帧是否有待落盘的快照请求。
        /// </summary>
        /// <returns>有请求返回 true。</returns>
        public bool Has_Pending_Snapshot()
        {
            lock (_lock)
            {
                return _pending_snapshot_count > 0;
            }
        }
        /// <summary>
        /// 取走并清空本帧的快照请求条数——帧外落盘后调用。
        /// </summary>
        /// <returns>请求条数。</returns>
        public int Take_Snapshot_Count()
        {
            lock (_lock)
            {
                int count = _pending_snapshot_count;
                _pending_snapshot_count = 0;
                return count;
            }
        }
    }
}
