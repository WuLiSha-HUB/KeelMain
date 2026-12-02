using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// Cmd 表格——把 Commands 段渲染成五列（系统段 / 指令号 / Op / UnitID / Unit）。
    /// 行对象只创建一次：缺则建、多则删、错位重插、值变改格；切换实例整表重建。
    /// 行序与数据源一致（指令码升序）。
    /// </summary>
    internal sealed class KC_Command_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 指令码到列表项——行对象只创建一次。
        /// </summary>
        private readonly Dictionary<int, ListViewItem> _items;

        /// <summary>
        /// 上次填的实例 ID——切换即整表重建。
        /// </summary>
        private int _last_instance_id;

        /// <summary>
        /// 是否已填过至少一帧。
        /// </summary>
        private bool _has_instance;

        /// <summary>
        /// 上次内容的指纹——未变化即跳过整轮。
        /// </summary>
        private string _last_key;

        /// <summary>
        /// 构造表格——五列、整行选中、双缓冲。
        /// </summary>
        public KC_Command_List_View()
        {
            _items = new Dictionary<int, ListViewItem>();
            _last_instance_id = 0;
            _has_instance = false;
            _last_key = string.Empty;

            _list = new KC_Buffered_List_View();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = true;
            _list.MultiSelect = false;
            _list.Columns.Add("系统段", 80);
            _list.Columns.Add("指令号", 80);
            _list.Columns.Add("Op", 150);
            _list.Columns.Add("UnitID", 80);
            _list.Columns.Add("Unit", 400);
            Controls.Add(_list);
        }

        /// <summary>
        /// 填 Commands 段——切换实例整表重建；同一实例内按指令码增量增删改。
        /// </summary>
        /// <param name="instance_id">当前选中实例 ID。</param>
        /// <param name="snapshot">Core Info 快照；无选中为 null。</param>
        public void Fill(int instance_id, KC_Core_Snapshot? snapshot)
        {
            List<KC_Command_Row> rows = Build_Rows(snapshot);
            string key = Build_Key(rows);
            if (_has_instance == true && instance_id == _last_instance_id && string.Equals(key, _last_key, StringComparison.Ordinal) == true)
            {
                return;
            }
            if (_has_instance == false || instance_id != _last_instance_id)
            {
                _last_instance_id = instance_id;
                _has_instance = true;
                _last_key = key;
                Rebuild(rows);
                return;
            }
            _last_key = key;
            Apply_Incremental(rows);
        }

        /// <summary>
        /// 构造行序列——保持数据源顺序（指令码升序）。
        /// </summary>
        /// <param name="snapshot">快照；null 出空序列。</param>
        /// <returns>行序列。</returns>
        private static List<KC_Command_Row> Build_Rows(KC_Core_Snapshot? snapshot)
        {
            List<KC_Command_Row> rows = new List<KC_Command_Row>();
            if (snapshot == null)
            {
                return rows;
            }
            for (int i = 0; i < snapshot.Commands.Count; i = i + 1)
            {
                rows.Add(snapshot.Commands[i]);
            }
            return rows;
        }

        /// <summary>
        /// 拼内容指纹——任一字段变化都会改变它。
        /// </summary>
        /// <param name="rows">行序列。</param>
        /// <returns>指纹串。</returns>
        private static string Build_Key(List<KC_Command_Row> rows)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                builder.Append(rows[i].Op);
                builder.Append('|');
                builder.Append(rows[i].Unit_Id);
                builder.Append('|');
                builder.Append(rows[i].Name);
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>
        /// 整表重建——清空后全量填行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Rebuild(List<KC_Command_Row> rows)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            _items.Clear();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = Build_Item(rows[i]);
                _items.Add(rows[i].Op, item);
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }

        /// <summary>
        /// 增量更新——缺则建行、有则只改变化的格、出表则删行、错位则重插单行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Apply_Incremental(List<KC_Command_Row> rows)
        {
            _list.BeginUpdate();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem? item;
                if (_items.TryGetValue(rows[i].Op, out item) == false)
                {
                    item = Build_Item(rows[i]);
                    _items.Add(rows[i].Op, item);
                    _list.Items.Add(item);
                }
                else
                {
                    Update_Item(item, rows[i]);
                }
            }
            Remove_Missing(rows);
            Align_Order(rows);
            _list.EndUpdate();
        }

        /// <summary>
        /// 建行——五列一次填齐，行对象只此一次创建。
        /// </summary>
        /// <param name="row">寄存器行。</param>
        /// <returns>列表项。</returns>
        private static ListViewItem Build_Item(KC_Command_Row row)
        {
            ListViewItem item = new ListViewItem(row.System_Id.ToString());
            item.SubItems.Add(row.Command_Id.ToString());
            item.SubItems.Add(row.Op_Text);
            item.SubItems.Add(row.Unit_Id.ToString());
            item.SubItems.Add(row.Name);
            return item;
        }

        /// <summary>
        /// 更新行——逐格比对，只改变化的格。
        /// </summary>
        /// <param name="item">列表项。</param>
        /// <param name="row">寄存器行。</param>
        private static void Update_Item(ListViewItem item, KC_Command_Row row)
        {
            Set_Sub_Text(item, 0, row.System_Id.ToString());
            Set_Sub_Text(item, 1, row.Command_Id.ToString());
            Set_Sub_Text(item, 2, row.Op_Text);
            Set_Sub_Text(item, 3, row.Unit_Id.ToString());
            Set_Sub_Text(item, 4, row.Name);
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

        /// <summary>
        /// 移除已出表的行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Remove_Missing(List<KC_Command_Row> rows)
        {
            HashSet<int> alive = new HashSet<int>();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                alive.Add(rows[i].Op);
            }
            List<int> gone = new List<int>();
            foreach (KeyValuePair<int, ListViewItem> pair in _items)
            {
                if (alive.Contains(pair.Key) == false)
                {
                    gone.Add(pair.Key);
                }
            }
            for (int i = 0; i < gone.Count; i = i + 1)
            {
                ListViewItem item = _items[gone[i]];
                _list.Items.Remove(item);
                _items.Remove(gone[i]);
            }
        }

        /// <summary>
        /// 校正行序——与行序列一致；只对错位的行做移除重插。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Align_Order(List<KC_Command_Row> rows)
        {
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = _items[rows[i].Op];
                if (_list.Items.IndexOf(item) != i)
                {
                    _list.Items.Remove(item);
                    _list.Items.Insert(i, item);
                }
            }
        }
    }
}
