using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// Log 表格——把日志条目渲染成五列（Type / Frame / Time / From / Context）。
    /// 追加式：同一实例内只追加新条目；切换实例或因截头导致首行变化时整表重建。
    /// </summary>
    internal sealed class KC_Log_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 上次填的实例 ID——切换即整表重建。
        /// </summary>
        private int _last_instance_id;

        /// <summary>
        /// 是否已填过至少一帧。
        /// </summary>
        private bool _has_instance;

        /// <summary>
        /// 已消费的行数（含被跳过的非条目行）。
        /// </summary>
        private int _rendered_count;

        /// <summary>
        /// 已渲染内容的首行文本——检测截头。
        /// </summary>
        private string _first_line;

        /// <summary>
        /// 构造表格——五列、整行选中、双缓冲。
        /// </summary>
        public KC_Log_List_View()
        {
            _last_instance_id = 0;
            _has_instance = false;
            _rendered_count = 0;
            _first_line = string.Empty;

            _list = new KC_Buffered_List_View();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = true;
            _list.MultiSelect = true;
            _list.Columns.Add("Type", 60);
            _list.Columns.Add("Frame", 100);
            _list.Columns.Add("Time", 140);
            _list.Columns.Add("From", 160);
            _list.Columns.Add("Context", 640);
            Controls.Add(_list);
        }

        /// <summary>
        /// 填日志——切换实例或截头即重建，否则只追加新条目。
        /// </summary>
        /// <param name="instance_id">当前选中实例 ID。</param>
        /// <param name="log_text">日志全文（行尾 <c>\r\n</c>）。</param>
        public void Fill(int instance_id, string log_text)
        {
            List<string> lines = Split_Lines(log_text);
            if (_has_instance == false || instance_id != _last_instance_id || lines.Count < _rendered_count || Is_Head_Changed(lines) == true)
            {
                Rebuild(instance_id, lines);
                return;
            }
            Append(lines);
        }

        /// <summary>
        /// 拆分非空行。
        /// </summary>
        /// <param name="text">日志全文。</param>
        /// <returns>非空行序列；空输入返回空序列。</returns>
        private static List<string> Split_Lines(string text)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(text) == true)
            {
                return lines;
            }
            string[] raw = text.Split('\n');
            for (int i = 0; i < raw.Length; i = i + 1)
            {
                string line = raw[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>
        /// 首行是否变化——变了说明旧条目被截头，需整表重建。
        /// </summary>
        /// <param name="lines">行序列。</param>
        /// <returns>变化返回 true。</returns>
        private bool Is_Head_Changed(List<string> lines)
        {
            if (_rendered_count == 0 || lines.Count == 0)
            {
                return false;
            }
            return string.Equals(lines[0], _first_line, StringComparison.Ordinal) == false;
        }

        /// <summary>
        /// 整表重建——清空后全量填。
        /// </summary>
        /// <param name="instance_id">实例 ID。</param>
        /// <param name="lines">行序列。</param>
        private void Rebuild(int instance_id, List<string> lines)
        {
            _last_instance_id = instance_id;
            _has_instance = true;
            _rendered_count = 0;
            _first_line = string.Empty;
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.EndUpdate();
            Append(lines);
        }

        /// <summary>
        /// 追加——从已消费位置起逐行解析成条目行；非条目行跳过但仍计入消费进度。
        /// </summary>
        /// <param name="lines">行序列。</param>
        private void Append(List<string> lines)
        {
            if (lines.Count <= _rendered_count)
            {
                return;
            }
            if (_rendered_count == 0)
            {
                _first_line = lines[0];
            }
            _list.BeginUpdate();
            for (int i = _rendered_count; i < lines.Count; i = i + 1)
            {
                KC_Log_Entry? entry = KC_Log_Entry.Parse(lines[i]);
                if (entry != null)
                {
                    _list.Items.Add(Build_Item(entry));
                }
            }
            _list.EndUpdate();
            _rendered_count = lines.Count;
        }

        /// <summary>
        /// 建行——五列一次填齐。
        /// </summary>
        /// <param name="entry">日志条目。</param>
        /// <returns>列表项。</returns>
        private static ListViewItem Build_Item(KC_Log_Entry entry)
        {
            ListViewItem item = new ListViewItem(entry.Level);
            item.SubItems.Add(entry.Frame);
            item.SubItems.Add(entry.Time);
            item.SubItems.Add(entry.From);
            item.SubItems.Add(entry.Context);
            return item;
        }
    }
}
