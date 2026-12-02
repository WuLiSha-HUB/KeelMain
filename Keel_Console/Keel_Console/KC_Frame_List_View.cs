using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// View 表格——把画面帧渲染成三列（段 / 键 / 值）。
    /// 段名可重复（多个 dogs 实体同段名），故不按主键增量：指纹未变跳过、行数变化整表重建、行数相同逐行改格。
    /// </summary>
    internal sealed class KC_Frame_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 上次内容的指纹——未变化即跳过整轮。
        /// </summary>
        private string _last_key;

        /// <summary>
        /// 是否已填过至少一帧。
        /// </summary>
        private bool _has_data;

        /// <summary>
        /// 构造表格——三列、整行选中、双缓冲。
        /// </summary>
        public KC_Frame_List_View()
        {
            _last_key = string.Empty;
            _has_data = false;

            _list = new KC_Buffered_List_View();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = true;
            _list.MultiSelect = false;
            _list.Columns.Add("段", 240);
            _list.Columns.Add("键", 200);
            _list.Columns.Add("值", 520);
            Controls.Add(_list);
        }

        /// <summary>
        /// 填画面帧——指纹未变跳过；行数变化整表重建，否则逐行改格。
        /// </summary>
        /// <param name="frame_text">画面帧串；空串表示无数据。</param>
        public void Fill(string frame_text)
        {
            List<KC_Frame_Row> rows = Build_Rows(frame_text);
            string key = Build_Key(rows);
            if (_has_data == true && string.Equals(key, _last_key, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_key = key;
            if (_has_data == false || _list.Items.Count != rows.Count)
            {
                _has_data = true;
                Rebuild(rows);
                return;
            }
            Apply_Cells(rows);
        }

        /// <summary>
        /// 从画面帧串构造行序列——空串出空序列。
        /// </summary>
        /// <param name="frame_text">画面帧串。</param>
        /// <returns>行序列。</returns>
        private static List<KC_Frame_Row> Build_Rows(string frame_text)
        {
            KC_Frame_Snapshot? snapshot = KC_Frame_Snapshot.Parse(frame_text);
            if (snapshot == null)
            {
                return new List<KC_Frame_Row>();
            }
            return snapshot.Rows;
        }

        /// <summary>
        /// 拼内容指纹——段 / 键 / 值任一变化都会改变它。
        /// </summary>
        /// <param name="rows">行序列。</param>
        /// <returns>指纹串。</returns>
        private static string Build_Key(List<KC_Frame_Row> rows)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                builder.Append(rows[i].Section);
                builder.Append('|');
                builder.Append(rows[i].Key);
                builder.Append('=');
                builder.Append(rows[i].Value);
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>
        /// 整表重建——清空后全量填行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Rebuild(List<KC_Frame_Row> rows)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = new ListViewItem(rows[i].Section);
                item.SubItems.Add(rows[i].Key);
                item.SubItems.Add(rows[i].Value);
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }

        /// <summary>
        /// 逐行改格——行数不变时只改变化的格。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Apply_Cells(List<KC_Frame_Row> rows)
        {
            _list.BeginUpdate();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = _list.Items[i];
                Set_Sub_Text(item, 0, rows[i].Section);
                Set_Sub_Text(item, 1, rows[i].Key);
                Set_Sub_Text(item, 2, rows[i].Value);
            }
            _list.EndUpdate();
        }

        /// <summary>
        /// 改一格文本——与现值相同即不动控件。
        /// </summary>
        /// <param name="item">列表项。</param>
        /// <param name="index">列序号。</param>
        /// <param name="text">目标文本。</param>
        private static void Set_Sub_Text(ListViewItem item, int index, string text)
        {
            if (string.Equals(item.SubItems[index].Text, text, StringComparison.Ordinal) == true)
            {
                return;
            }
            item.SubItems[index].Text = text;
        }
    }
}
