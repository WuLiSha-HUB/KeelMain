using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 详情页——选定一个内核实例后展示三段：Core 参数键值行、Unit 列表表格、Log 表格。
    /// 三段各按内容增量更新（不整块重建）；切换实例只重渲染缓存。
    /// </summary>
    internal sealed class KC_Detail_Page : UserControl
    {
        /// <summary>
        /// 实例选择框。
        /// </summary>
        private readonly ComboBox _picker;

        /// <summary>
        /// 开 debug 按钮。
        /// </summary>
        private readonly Button _debug_on_button;

        /// <summary>
        /// 关 debug 按钮。
        /// </summary>
        private readonly Button _debug_off_button;

        /// <summary>
        /// Core 参数键值面板。
        /// </summary>
        private readonly KC_Core_Panel _core_panel;

        /// <summary>
        /// Unit 列表表格。
        /// </summary>
        private readonly KC_Unit_List_View _unit_view;

        /// <summary>
        /// 指令寄存表。
        /// </summary>
        private readonly KC_Command_List_View _command_view;

        /// <summary>
        /// 画面帧表格。
        /// </summary>
        private readonly KC_Frame_List_View _frame_view;

        /// <summary>
        /// Log 表格。
        /// </summary>
        private readonly KC_Log_List_View _log_view;

        /// <summary>
        /// 上下分隔容器（Core + Unit 上 / Log 下）。
        /// </summary>
        private readonly SplitContainer _split_main;

        /// <summary>
        /// 上段分隔容器（Core 上 / Unit 下）。
        /// </summary>
        private readonly SplitContainer _split_top;

        /// <summary>
        /// Core 块初始高度（像素）——详情页上两块固定高度，余量归 Log。
        /// </summary>
        private const int Core_Height = 300;

        /// <summary>
        /// Unit 块初始高度（像素）。
        /// </summary>
        private const int Unit_Height = 300;

        /// <summary>
        /// 程序性重建期间抑制选中事件外抛。
        /// </summary>
        private bool _suppress_change;

        /// <summary>
        /// 上次下拉内容指纹——未变化即不重建。
        /// </summary>
        private string _last_picker_key;

        /// <summary>
        /// 构造详情页——顶栏选择与开关，主体上下三段。
        /// </summary>
        public KC_Detail_Page()
        {
            _suppress_change = false;
            _last_picker_key = string.Empty;

            _picker = new ComboBox();
            _picker.DropDownStyle = ComboBoxStyle.DropDownList;
            _picker.Width = 500;
            _picker.Location = new Point(8, 8);
            _picker.SelectedIndexChanged += On_Picker_Changed;

            _debug_on_button = new Button();
            _debug_on_button.Text = "开 debug";
            _debug_on_button.Width = 90;
            _debug_on_button.Height = 32;
            _debug_on_button.Location = new Point(8, 44);
            _debug_on_button.Click += On_Debug_On_Clicked;

            _debug_off_button = new Button();
            _debug_off_button.Text = "关 debug";
            _debug_off_button.Width = 90;
            _debug_off_button.Height = 32;
            _debug_off_button.Location = new Point(104, 44);
            _debug_off_button.Click += On_Debug_Off_Clicked;

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 80;
            toolbar.Controls.Add(_picker);
            toolbar.Controls.Add(_debug_on_button);
            toolbar.Controls.Add(_debug_off_button);

            _core_panel = new KC_Core_Panel();
            _core_panel.Dock = DockStyle.Fill;
            GroupBox core_group = new GroupBox();
            core_group.Text = "Core 参数";
            core_group.Dock = DockStyle.Fill;
            core_group.Controls.Add(_core_panel);

            _unit_view = new KC_Unit_List_View();
            _unit_view.Dock = DockStyle.Fill;

            _command_view = new KC_Command_List_View();
            _command_view.Dock = DockStyle.Fill;

            _frame_view = new KC_Frame_List_View();
            _frame_view.Dock = DockStyle.Fill;

            TabPage unit_tab = new TabPage("Unit");
            unit_tab.Controls.Add(_unit_view);
            TabPage command_tab = new TabPage("Cmd");
            command_tab.Controls.Add(_command_view);
            TabPage frame_tab = new TabPage("View");
            frame_tab.Controls.Add(_frame_view);

            TabControl unit_tabs = new TabControl();
            unit_tabs.Dock = DockStyle.Fill;
            unit_tabs.TabPages.Add(unit_tab);
            unit_tabs.TabPages.Add(command_tab);
            unit_tabs.TabPages.Add(frame_tab);

            GroupBox unit_group = new GroupBox();
            unit_group.Text = "单元与帧面";
            unit_group.Dock = DockStyle.Fill;
            unit_group.Controls.Add(unit_tabs);

            _log_view = new KC_Log_List_View();
            _log_view.Dock = DockStyle.Fill;
            GroupBox log_group = new GroupBox();
            log_group.Text = "Log";
            log_group.Dock = DockStyle.Fill;
            log_group.Controls.Add(_log_view);

            _split_top = new SplitContainer();
            _split_top.Dock = DockStyle.Fill;
            _split_top.Orientation = Orientation.Horizontal;
            _split_top.Panel1.Controls.Add(core_group);
            _split_top.Panel2.Controls.Add(unit_group);

            _split_main = new SplitContainer();
            _split_main.Dock = DockStyle.Fill;
            _split_main.Orientation = Orientation.Horizontal;
            _split_main.Panel1.Controls.Add(_split_top);
            _split_main.Panel2.Controls.Add(log_group);

            _split_top.FixedPanel = FixedPanel.Panel1;
            _split_main.FixedPanel = FixedPanel.Panel1;

            Controls.Add(_split_main);
            Controls.Add(toolbar);
            Load += On_Page_Loaded;
        }

        /// <summary>
        /// 用户切换选中实例时触发。
        /// </summary>
        public event EventHandler? Pid_Changed;

        /// <summary>
        /// 请求对当前实例开 debug。
        /// </summary>
        public event EventHandler? Debug_On_Requested;

        /// <summary>
        /// 请求对当前实例关 debug。
        /// </summary>
        public event EventHandler? Debug_Off_Requested;

        /// <summary>
        /// 当前选中的实例 ID；未选择为 -1。
        /// </summary>
        public int Selected_Id
        {
            get
            {
                Picker_Item? item = _picker.SelectedItem as Picker_Item;
                if (item == null)
                {
                    return -1;
                }
                return item.Instance_Id;
            }
        }

        /// <summary>
        /// 刷新实例下拉——内容未变即不动控件，保持原选中。
        /// </summary>
        /// <param name="sessions">会话列表（含已死实例）。</param>
        public void Fill(List<KC_Instance_Session> sessions)
        {
            string key = Build_Key(sessions);
            if (string.Equals(key, _last_picker_key, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_picker_key = key;
            int keep_id = Selected_Id;
            _suppress_change = true;
            _picker.Items.Clear();
            int keep_index = -1;
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                KC_Instance_Session session = sessions[i];
                Picker_Item item = new Picker_Item();
                item.Instance_Id = session.Instance_Id;
                StringBuilder text = new StringBuilder();
                text.Append('#');
                text.Append(session.Instance_Id);
                text.Append(" · ");
                text.Append(session.Pid);
                text.Append(" · ");
                text.Append(session.Process_Name);
                if (session.Online == true)
                {
                    text.Append(" · run");
                }
                else
                {
                    text.Append(" · dead");
                }
                item.Text = text.ToString();
                _picker.Items.Add(item);
                if (session.Instance_Id == keep_id)
                {
                    keep_index = i;
                }
            }
            if (keep_index >= 0)
            {
                _picker.SelectedIndex = keep_index;
            }
            else if (_picker.Items.Count == 1)
            {
                _picker.SelectedIndex = 0;
            }
            _suppress_change = false;
            if (_picker.SelectedItem == null)
            {
                Render(null);
            }
        }

        /// <summary>
        /// 页面载入——按固定像素高设定上两块；此后分割条可手拖，缩放时上两块保持像素高。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Page_Loaded(object? sender, EventArgs e)
        {
            _split_main.SplitterDistance = Core_Height + _split_top.SplitterWidth + Unit_Height;
            _split_top.SplitterDistance = Core_Height;
        }

        /// <summary>
        /// 按实例当前状态启用 / 禁用 debug 开关——离线两钮皆禁，状态未知两钮皆开，已知则禁掉不适用那个。
        /// </summary>
        /// <param name="session">会话；null 表示无选中。</param>
        private void Apply_Debug_Buttons(KC_Instance_Session? session)
        {
            if (session == null || session.Online == false)
            {
                _debug_on_button.Enabled = false;
                _debug_off_button.Enabled = false;
                return;
            }
            if (session.Debug_Known == false)
            {
                _debug_on_button.Enabled = true;
                _debug_off_button.Enabled = true;
                return;
            }
            _debug_on_button.Enabled = session.Debug_On == false;
            _debug_off_button.Enabled = session.Debug_On == true;
        }

        /// <summary>渲染一个会话——null 表示无选中；Core / 单元与帧面 / Log 各按内容增量更新。</summary>
        /// <param name="session">会话；无选中为 null。</param>
        public void Render(KC_Instance_Session? session)
        {
            Apply_Debug_Buttons(session);
            if (session == null)
            {
                _core_panel.Fill(null);
                _unit_view.Fill(-1, null);
                _command_view.Fill(-1, null);
                _frame_view.Fill(string.Empty);
                _log_view.Fill(-1, string.Empty);
                return;
            }
            KC_Core_Snapshot? snapshot = KC_Core_Snapshot.Parse(session.Core_Text);
            _core_panel.Fill(snapshot);
            _unit_view.Fill(session.Instance_Id, snapshot);
            _command_view.Fill(session.Instance_Id, snapshot);
            _frame_view.Fill(session.Frame_Text);
            _log_view.Fill(session.Instance_Id, session.Log_Text);
        }

        /// <summary>
        /// 拼下拉内容指纹——实例集合或状态变化才重建。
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
        /// 下拉选中变化——程序性重建不外抛，用户切换才外抛。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Picker_Changed(object? sender, EventArgs e)
        {
            if (_suppress_change == true)
            {
                return;
            }
            Raise_Pid_Changed();
        }

        /// <summary>
        /// 开 debug 按钮。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_On_Clicked(object? sender, EventArgs e)
        {
            Raise(Debug_On_Requested);
        }

        /// <summary>
        /// 关 debug 按钮。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_Off_Clicked(object? sender, EventArgs e)
        {
            Raise(Debug_Off_Requested);
        }

        /// <summary>
        /// 外抛选中变化。
        /// </summary>
        private void Raise_Pid_Changed()
        {
            Raise(Pid_Changed);
        }

        /// <summary>
        /// 外抛一个事件——无订阅者则忽略。
        /// </summary>
        /// <param name="handler">事件。</param>
        private void Raise(EventHandler? handler)
        {
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// 下拉项——携带实例 ID 与显示文本。
        /// </summary>
        private sealed class Picker_Item
        {
            /// <summary>
            /// 实例 ID。
            /// </summary>
            public int Instance_Id;

            /// <summary>
            /// 显示文本。
            /// </summary>
            public string Text = string.Empty;

            /// <summary>
            /// 下拉显示文本。
            /// </summary>
            /// <returns>显示文本。</returns>
            public override string ToString()
            {
                return Text;
            }
        }
    }
}
