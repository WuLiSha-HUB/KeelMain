using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>实例列表视图——显示会话表里的全部实例，活动在先、已死在后。行对象只创建一次：内容变了改属性（逐格比对）、集合增减了增删单行、顺序变了重插单行——不再整表重建；纯展示视图，不外抛选中事件（不驱动别处）。</summary>
    internal sealed class KC_Instance_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 上次填充的内容指纹——未变化即跳过重建。
        /// </summary>
        private string _last_key;
        /// <summary>
        /// 会话 ID 到列表项——行对象只创建一次，此后一律改属性、不重建。
        /// </summary>
        private readonly Dictionary<int, ListViewItem> _items;

        /// <summary>
        /// 程序性重建期间抑制选中记录。
        /// </summary>
        private bool _suppress_change;

        /// <summary>
        /// 当前选中的会话——仅用于重建时还原选中行。
        /// </summary>
        private KC_Instance_Session? _selected;

        /// <summary>
        /// 构造列表视图——五列、整行选中。
        /// </summary>
        public KC_Instance_List_View()
        {
            _last_key = string.Empty;
            _suppress_change = false;
            _items = new Dictionary<int, ListViewItem>();

            _list = new KC_Buffered_List_View();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = false;
            _list.Columns.Add("ID", 50);
            _list.Columns.Add("Pid", 100);
            _list.Columns.Add("进程", 300);
            _list.Columns.Add("通道", 300);
            _list.Columns.Add("状态", 100);
            _list.SelectedIndexChanged += On_Selection_Changed;
            Controls.Add(_list);
        }

        /// <summary>填会话列表——增量更新：内容整体未变即直接返回；缺行则建、有行则只改变化的格、出表则删行、错位则重插单行；按实例 ID 还原选中。</summary>
        /// <param name="sessions">会话列表（活动在前）。</param>
        public void Fill(List<KC_Instance_Session> sessions)
        {
            string key = Build_Key(sessions);
            if (string.Equals(key, _last_key, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_key = key;
            _suppress_change = true;
            _list.BeginUpdate();
            // [段1] 逐条增量——缺则建行、有则只改变化的格
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                KC_Instance_Session session = sessions[i];
                ListViewItem? item;
                if (_items.TryGetValue(session.Instance_Id, out item) == false)
                {
                    item = Build_Item(session);
                    _items.Add(session.Instance_Id, item);
                    _list.Items.Add(item);
                }
                else
                {
                    Update_Item(item, session);
                }
            }
            // [段2] 移除已消失的会话行
            Remove_Missing(sessions);
            // [段3] 校正顺序——与传入顺序一致（活动在前）
            Align_Order(sessions);
            // [段4] 还原选中——行被移动过也按实例 ID 找回
            Restore_Selection();
            _list.EndUpdate();
            _suppress_change = false;
        }

        /// <summary>
        /// 拼内容指纹——任何一列变化都会改变它。
        /// </summary>
        /// <param name="sessions">会话列表。</param>
        /// <returns>指纹串。</returns>
        private static string Build_Key(List<KC_Instance_Session> sessions)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                KC_Instance_Session session = sessions[i];
                builder.Append(session.Instance_Id);
                builder.Append('|');
                builder.Append(session.Pid);
                builder.Append('|');
                builder.Append(session.Process_Name);
                builder.Append('|');
                builder.Append(session.Pipe_Name);
                builder.Append('|');
                if (session.Online == true)
                {
                    builder.Append("run");
                }
                else
                {
                    builder.Append("dead");
                }
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>
        /// 选中变化——只记录本地选中态，不外抛（列表不驱动其他页面）。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Selection_Changed(object? sender, EventArgs e)
        {
            if (_suppress_change == true)
            {
                return;
            }
            if (_list.SelectedItems.Count > 0)
            {
                _selected = _list.SelectedItems[0].Tag as KC_Instance_Session;
            }
            else
            {
                _selected = null;
            }
        }
        /// <summary>
        /// 建行——五列一次填齐，行对象只此一次创建。
        /// </summary>
        /// <param name="session">会话。</param>
        /// <returns>列表项。</returns>
        private static ListViewItem Build_Item(KC_Instance_Session session)
        {
            ListViewItem item = new ListViewItem(session.Instance_Id.ToString());
            item.SubItems.Add(session.Pid.ToString());
            item.SubItems.Add(session.Process_Name);
            item.SubItems.Add(session.Pipe_Name);
            if (session.Online == true)
            {
                item.SubItems.Add("run");
            }
            else
            {
                item.SubItems.Add("dead");
            }
            item.Tag = session;
            return item;
        }
        /// <summary>
        /// 更新行——逐格比对，只改变化的格。
        /// </summary>
        /// <param name="item">列表项。</param>
        /// <param name="session">会话。</param>
        private static void Update_Item(ListViewItem item, KC_Instance_Session session)
        {
            Set_Sub_Text(item, 0, session.Instance_Id.ToString());
            Set_Sub_Text(item, 1, session.Pid.ToString());
            Set_Sub_Text(item, 2, session.Process_Name);
            Set_Sub_Text(item, 3, session.Pipe_Name);
            string state_text = "dead";
            if (session.Online == true)
            {
                state_text = "run";
            }
            Set_Sub_Text(item, 4, state_text);
            item.Tag = session;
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
        /// 移除已消失的会话行——会话缓存保留已死实例，只有真正出表的才删行。
        /// </summary>
        /// <param name="sessions">会话列表。</param>
        private void Remove_Missing(List<KC_Instance_Session> sessions)
        {
            HashSet<int> alive = new HashSet<int>();
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                alive.Add(sessions[i].Instance_Id);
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
                if (_selected != null && _selected.Instance_Id == gone[i])
                {
                    _selected = null;
                }
            }
        }
        /// <summary>
        /// 校正行序——与传入顺序一致；只对错位的行做移除重插，不整表重建。
        /// </summary>
        /// <param name="sessions">会话列表。</param>
        private void Align_Order(List<KC_Instance_Session> sessions)
        {
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                ListViewItem item = _items[sessions[i].Instance_Id];
                if (_list.Items.IndexOf(item) != i)
                {
                    _list.Items.Remove(item);
                    _list.Items.Insert(i, item);
                }
            }
        }
        /// <summary>
        /// 还原选中——按实例 ID 找回选中行（重排后选中态可能被清）。
        /// </summary>
        private void Restore_Selection()
        {
            if (_selected == null)
            {
                return;
            }
            ListViewItem? item;
            if (_items.TryGetValue(_selected.Instance_Id, out item) == false)
            {
                return;
            }
            if (item.Selected == false)
            {
                item.Selected = true;
            }
        }
    }
}
