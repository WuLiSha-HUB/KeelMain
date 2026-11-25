using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 实例列表视图——显示观测目录发现的活实例。
    /// </summary>
    internal sealed class KC_Instance_List_View : UserControl
    {
        /// <summary>
        /// 内部列表控件。
        /// </summary>
        private readonly ListView _list;

        /// <summary>
        /// 构造列表视图——四列详情、整行选中。
        /// </summary>
        public KC_Instance_List_View()
        {
            _list = new ListView();
            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.HideSelection = false;
            _list.MultiSelect = false;
            _list.Columns.Add("Pid", 80);
            _list.Columns.Add("进程", 140);
            _list.Columns.Add("通道", 220);
            _list.SelectedIndexChanged += On_Selection_Changed;
            Controls.Add(_list);
        }

        /// <summary>
        /// 选中实例变化时触发（无选中时也触发，携带 null 语义）。
        /// </summary>
        public event EventHandler? Selected_Changed;

        /// <summary>
        /// 当前选中实例；无选中为 null。
        /// </summary>
        public KC_Instance_Card? Selected_Card { get; private set; }

        /// <summary>
        /// 填实例列表——按 Pid 尽量还原选中。
        /// </summary>
        /// <param name="cards">活实例列表。</param>
        public void Fill(List<KC_Instance_Card> cards)
        {
            int keep_pid = -1;
            if (Selected_Card != null)
            {
                keep_pid = Selected_Card.Pid;
            }
            _list.BeginUpdate();
            _list.Items.Clear();
            for (int i = 0; i < cards.Count; i = i + 1)
            {
                KC_Instance_Card card = cards[i];
                ListViewItem item = new ListViewItem(card.Pid.ToString());
                item.SubItems.Add(card.Process_Name);
                item.SubItems.Add(card.Pipe_Name);
                item.Tag = card;
                _list.Items.Add(item);
                if (card.Pid == keep_pid)
                {
                    item.Selected = true;
                }
            }
            _list.EndUpdate();
            if (cards.Count == 0)
            {
                Selected_Card = null;
            }
        }

        /// <summary>
        /// 选中变化——刷新当前卡片并外抛。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Selection_Changed(object? sender, EventArgs e)
        {
            if (_list.SelectedItems.Count > 0)
            {
                Selected_Card = _list.SelectedItems[0].Tag as KC_Instance_Card;
            }
            else
            {
                Selected_Card = null;
            }
            EventHandler? handler = Selected_Changed;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
