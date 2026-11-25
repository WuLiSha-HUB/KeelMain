using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 实例列表视图——显示会话表里的全部实例，活动在先、已死在后。
    /// 内容未变即不重建；纯展示视图，不外抛选中事件（不驱动别处）。
    /// </summary>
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

            _list = new ListView();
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

        /// <summary>
        /// 填会话列表——内容未变即不动控件，按实例 ID 还原选中。
        /// </summary>
        /// <param name="sessions">会话列表（活动在前）。</param>
        public void Fill(List<KC_Instance_Session> sessions)
        {
            string key = Build_Key(sessions);
            if (string.Equals(key, _last_key, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_key = key;
            int keep_id = -1;
            if (_selected != null)
            {
                keep_id = _selected.Instance_Id;
            }
            _suppress_change = true;
            _list.BeginUpdate();
            _list.Items.Clear();
            KC_Instance_Session? restored = null;
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                KC_Instance_Session session = sessions[i];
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
                _list.Items.Add(item);
                if (session.Instance_Id == keep_id)
                {
                    item.Selected = true;
                    restored = session;
                }
            }
            _list.EndUpdate();
            _suppress_change = false;
            _selected = restored;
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
    }
}
