using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 详情页——选定一个内核实例后展示其 Core 参数与日志。
    /// 切换只重渲染缓存；选中态一经确定不随刷新改变。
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
        /// Core 参数文本框。
        /// </summary>
        private readonly TextBox _core_box;

        /// <summary>
        /// 日志文本框。
        /// </summary>
        private readonly TextBox _log_box;

        /// <summary>
        /// 上下分隔容器（Core 上 / 日志下）。
        /// </summary>
        private readonly SplitContainer _split;

        /// <summary>
        /// 程序性重建期间抑制选中事件外抛。
        /// </summary>
        private bool _suppress_change;

        /// <summary>
        /// 上次下拉内容指纹——未变化即不重建。
        /// </summary>
        private string _last_picker_key;

        /// <summary>
        /// 上次写入 Core 框的文本——未变化即跳过重设。
        /// </summary>
        private string _last_core_text;

        /// <summary>
        /// 上次写入日志框的文本引用——未变化即跳过重设。
        /// </summary>
        private string _last_log_text;

        /// <summary>
        /// 构造详情页——顶栏选择与开关，主体上下两段。
        /// </summary>
        public KC_Detail_Page()
        {
            _suppress_change = false;
            _last_picker_key = string.Empty;
            _last_core_text = string.Empty;
            _last_log_text = string.Empty;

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

            _core_box = new TextBox();
            _core_box.Dock = DockStyle.Fill;
            _core_box.Multiline = true;
            _core_box.ReadOnly = true;
            _core_box.ScrollBars = ScrollBars.Vertical;
            _core_box.WordWrap = false;
            _core_box.Font = new Font("Consolas", 9F);

            GroupBox core_group = new GroupBox();
            core_group.Text = "Core 参数";
            core_group.Dock = DockStyle.Fill;
            core_group.Controls.Add(_core_box);

            _log_box = new TextBox();
            _log_box.Dock = DockStyle.Fill;
            _log_box.Multiline = true;
            _log_box.ReadOnly = true;
            _log_box.ScrollBars = ScrollBars.Both;
            _log_box.WordWrap = false;
            _log_box.Font = new Font("Consolas", 9F);

            GroupBox log_group = new GroupBox();
            log_group.Text = "Log 流";
            log_group.Dock = DockStyle.Fill;
            log_group.Controls.Add(_log_box);

            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.Orientation = Orientation.Horizontal;
            _split.Panel1.Controls.Add(core_group);
            _split.Panel2.Controls.Add(log_group);

            Controls.Add(_split);
            Controls.Add(toolbar);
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

        /// <summary>
        /// 渲染一个会话——null 表示无选中；内容未变的部分不动控件。
        /// </summary>
        /// <param name="session">会话；无选中为 null。</param>
        public void Render(KC_Instance_Session? session)
        {
            Apply_Debug_Buttons(session);
            if (session == null)
            {
                Set_Core_Text(string.Empty);
                Set_Log_Text(string.Empty);
                return;
            }
            Set_Core_Text(To_Windows_Newlines(KC_Text_Render.Render_Info(session.Core_Text)));
            Set_Log_Text(To_Windows_Newlines(KC_Text_Render.Render_Log(session.Log_Text)));
        }

        /// <summary>
        /// 设 Core 框文本——未变化即跳过。
        /// </summary>
        /// <param name="text">文本。</param>
        private void Set_Core_Text(string text)
        {
            if (string.Equals(_last_core_text, text, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_core_text = text;
            _core_box.Text = text;
        }

        /// <summary>
        /// 设日志框文本——未变化即跳过。
        /// </summary>
        /// <param name="text">文本。</param>
        private void Set_Log_Text(string text)
        {
            if (string.Equals(_last_log_text, text, StringComparison.Ordinal) == true)
            {
                return;
            }
            _last_log_text = text;
            _log_box.Text = text;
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
        /// 把换行统一为 Windows 形式——多行 TextBox 只认 CRLF。
        /// </summary>
        /// <param name="text">原文。</param>
        /// <returns>统一换行后的文本。</returns>
        private static string To_Windows_Newlines(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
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
