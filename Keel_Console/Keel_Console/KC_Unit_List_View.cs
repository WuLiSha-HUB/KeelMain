using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// Unit 表格——把 Units 段渲染成四列（Type / UnitID / Name / TypeID）。
    /// 行对象只创建一次：缺则建、多则删、错位重插、值变改格；切换实例整表重建（不同实例的实例号会重复）。
    /// 行序与数据源一致：state → modal → cats → dogs。
    /// </summary>
    internal sealed class KC_Unit_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 实例号到列表项——行对象只创建一次。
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
        /// 构造表格——四列、整行选中、双缓冲。
        /// </summary>
        public KC_Unit_List_View()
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
            _list.Columns.Add("Type", 80);
            _list.Columns.Add("UnitID", 80);
            _list.Columns.Add("Name", 360);
            _list.Columns.Add("TypeID", 80);
            Controls.Add(_list);
        }

        /// <summary>
        /// 填 Units 段——切换实例整表重建；同一实例内按实例号增量增删改。
        /// </summary>
        /// <param name="instance_id">当前选中实例 ID。</param>
        /// <param name="snapshot">Core Info 快照；无选中为 null。</param>
        public void Fill(int instance_id, KC_Core_Snapshot? snapshot)
        {
            List<KC_Unit_Row> rows = Build_Rows(snapshot);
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
        /// 构造行序列——state → modal → cats → dogs，各类内部保持数据源顺序。
        /// </summary>
        /// <param name="snapshot">快照；null 出空序列。</param>
        /// <returns>行序列。</returns>
        private static List<KC_Unit_Row> Build_Rows(KC_Core_Snapshot? snapshot)
        {
            List<KC_Unit_Row> rows = new List<KC_Unit_Row>();
            if (snapshot == null)
            {
                return rows;
            }
            if (snapshot.Has_State == true)
            {
                rows.Add(snapshot.State);
            }
            if (snapshot.Has_Modal_Top == true)
            {
                rows.Add(snapshot.Modal_Top);
            }
            for (int i = 0; i < snapshot.Cats.Count; i = i + 1)
            {
                rows.Add(snapshot.Cats[i]);
            }
            for (int i = 0; i < snapshot.Dogs.Count; i = i + 1)
            {
                rows.Add(snapshot.Dogs[i]);
            }
            return rows;
        }

        /// <summary>
        /// 拼内容指纹——任一字段变化都会改变它。
        /// </summary>
        /// <param name="rows">行序列。</param>
        /// <returns>指纹串。</returns>
        private static string Build_Key(List<KC_Unit_Row> rows)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                builder.Append(rows[i].Unit_Id);
                builder.Append('|');
                builder.Append(rows[i].Category);
                builder.Append('|');
                builder.Append(rows[i].Name);
                builder.Append('|');
                builder.Append(rows[i].Type_Id);
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>
        /// 整表重建——清空后全量填行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Rebuild(List<KC_Unit_Row> rows)
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            _items.Clear();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = Build_Item(rows[i]);
                _items.Add(rows[i].Unit_Id, item);
                _list.Items.Add(item);
            }
            _list.EndUpdate();
        }

        /// <summary>
        /// 增量更新——缺则建行、有则只改变化的格、出表则删行、错位则重插单行。
        /// </summary>
        /// <param name="rows">行序列。</param>
        private void Apply_Incremental(List<KC_Unit_Row> rows)
        {
            _list.BeginUpdate();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem? item;
                if (_items.TryGetValue(rows[i].Unit_Id, out item) == false)
                {
                    item = Build_Item(rows[i]);
                    _items.Add(rows[i].Unit_Id, item);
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
        /// 建行——四列一次填齐，行对象只此一次创建。
        /// </summary>
        /// <param name="row">单元行。</param>
        /// <returns>列表项。</returns>
        private static ListViewItem Build_Item(KC_Unit_Row row)
        {
            ListViewItem item = new ListViewItem(row.Category);
            item.SubItems.Add(row.Unit_Id.ToString());
            item.SubItems.Add(row.Name);
            item.SubItems.Add(row.Type_Id.ToString());
            return item;
        }

        /// <summary>
        /// 更新行——逐格比对，只改变化的格。
        /// </summary>
        /// <param name="item">列表项。</param>
        /// <param name="row">单元行。</param>
        private static void Update_Item(ListViewItem item, KC_Unit_Row row)
        {
            Set_Sub_Text(item, 0, row.Category);
            Set_Sub_Text(item, 1, row.Unit_Id.ToString());
            Set_Sub_Text(item, 2, row.Name);
            Set_Sub_Text(item, 3, row.Type_Id.ToString());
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
        private void Remove_Missing(List<KC_Unit_Row> rows)
        {
            HashSet<int> alive = new HashSet<int>();
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                alive.Add(rows[i].Unit_Id);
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
        private void Align_Order(List<KC_Unit_Row> rows)
        {
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                ListViewItem item = _items[rows[i].Unit_Id];
                if (_list.Items.IndexOf(item) != i)
                {
                    _list.Items.Remove(item);
                    _list.Items.Insert(i, item);
                }
            }
        }
    }
}
