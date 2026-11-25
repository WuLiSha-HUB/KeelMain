using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 主窗口——观测台：左实例列表，右详情与日志；定时刷新实例。
    /// </summary>
    internal sealed class KC_Main_Window : Form
    {
        /// <summary>
        /// 发现器。
        /// </summary>
        private readonly KC_Discovery _discovery;

        /// <summary>
        /// 实例列表视图。
        /// </summary>
        private readonly KC_Instance_List_View _list_view;

        /// <summary>
        /// 详情文本（内核参数快照）。
        /// </summary>
        private readonly TextBox _detail;

        /// <summary>
        /// 日志流视图。
        /// </summary>
        private readonly KC_Log_Stream_View _log_view;

        /// <summary>
        /// 左侧分栏——用于延迟设分隔位置。
        /// </summary>
        private readonly SplitContainer _split;

        /// <summary>
        /// 刷新定时器。
        /// </summary>
        private readonly Timer _timer;
        /// <summary>
        /// 已自动开过 debug 的实例（按管道名）——新实例只开一次。
        /// </summary>
        private readonly HashSet<string> _debug_opened = new HashSet<string>();

        /// <summary>
        /// 构造主窗口——搭界面、起定时刷新。
        /// </summary>
        public KC_Main_Window()
        {
            Text = "Keel Console — 观测台";
            Width = 1180;
            Height = 720;
            StartPosition = FormStartPosition.CenterScreen;

            _discovery = new KC_Discovery();

            _list_view = new KC_Instance_List_View();
            _list_view.Dock = DockStyle.Fill;
            _list_view.Selected_Changed += On_Selected_Changed;

            _detail = new TextBox();
            _detail.Dock = DockStyle.Top;
            _detail.Height = 200;
            _detail.Multiline = true;
            _detail.ReadOnly = true;
            _detail.ScrollBars = ScrollBars.Vertical;
            _detail.WordWrap = false;
            _detail.Font = new Font("Consolas", 9F);

            _log_view = new KC_Log_Stream_View();
            _log_view.Dock = DockStyle.Fill;

            Panel right = new Panel();
            right.Dock = DockStyle.Fill;
            right.Controls.Add(_log_view);
            right.Controls.Add(_detail);

            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.FixedPanel = FixedPanel.Panel1;
            _split.Panel1.Controls.Add(_list_view);
            _split.Panel2.Controls.Add(right);

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 40;
            Button refresh_button = new Button();
            refresh_button.Text = "刷新";
            refresh_button.Width = 80;
            refresh_button.Location = new Point(8, 6);
            refresh_button.Click += On_Refresh_Clicked;
            Button debug_on_button = new Button();
            debug_on_button.Text = "开 debug";
            debug_on_button.Width = 90;
            debug_on_button.Location = new Point(96, 6);
            debug_on_button.Click += On_Debug_On_Clicked;
            Button debug_off_button = new Button();
            debug_off_button.Text = "关 debug";
            debug_off_button.Width = 90;
            debug_off_button.Location = new Point(194, 6);
            debug_off_button.Click += On_Debug_Off_Clicked;
            toolbar.Controls.Add(refresh_button);
            toolbar.Controls.Add(debug_on_button);
            toolbar.Controls.Add(debug_off_button);

            Controls.Add(_split);
            Controls.Add(toolbar);

            Load += On_Window_Loaded;

            _timer = new Timer();
            _timer.Interval = 1000;
            _timer.Tick += On_Tick;
            _timer.Start();

            Refresh_Instances();
        }

        /// <summary>
        /// 窗口载入——此时尺寸已定，设分栏位置。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Window_Loaded(object? sender, EventArgs e)
        {
            _split.SplitterDistance = 480;
        }

        /// <summary>
        /// 定时刷新——刷实例列表与当前详情。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Tick(object? sender, EventArgs e)
        {
            Refresh_Instances();
            Load_Selected();
        }

        /// <summary>
        /// 选中变化——切详情。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Selected_Changed(object? sender, EventArgs e)
        {
            Load_Selected();
        }

        /// <summary>
        /// 刷新按钮。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Refresh_Clicked(object? sender, EventArgs e)
        {
            Refresh_Instances();
            Load_Selected();
        }

        /// <summary>
        /// 开 debug 按钮。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_On_Clicked(object? sender, EventArgs e)
        {
            Send_To_Selected(KC_Channel_Client.Command_Debug_On);
        }

        /// <summary>
        /// 关 debug 按钮。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_Off_Clicked(object? sender, EventArgs e)
        {
            Send_To_Selected(KC_Channel_Client.Command_Debug_Off);
        }

        /// <summary>
        /// 向选中实例发一条命令——无选中等同无操作。
        /// </summary>
        /// <param name="command">命令原文。</param>
        private void Send_To_Selected(string command)
        {
            KC_Instance_Card? card = _list_view.Selected_Card;
            if (card == null)
            {
                return;
            }
            Try_Pull(card.Pipe_Name, command);
        }

        /// <summary>
        /// 刷实例列表。
        /// </summary>
        private void Refresh_Instances()
        {
            List<KC_Instance_Card> cards = _discovery.Scan();
            Apply_Auto_Debug(cards);
            _list_view.Fill(cards);
        }
        /// <summary>
        /// 自动开 debug——新发现的实例发一次开启指令（已开过的跳过）。
        /// </summary>
        /// <param name="cards">本次扫到的活实例。</param>
        private void Apply_Auto_Debug(List<KC_Instance_Card> cards)
        {
            for (int i = 0; i < cards.Count; i = i + 1)
            {
                KC_Instance_Card card = cards[i];
                if (_debug_opened.Contains(card.Pipe_Name) == true)
                {
                    continue;
                }
                _debug_opened.Add(card.Pipe_Name);
                Try_Pull(card.Pipe_Name, KC_Channel_Client.Command_Debug_On);
            }
        }

        /// <summary>
        /// 拉当前选中实例的详情与日志。
        /// </summary>
        private void Load_Selected()
        {
            KC_Instance_Card? card = _list_view.Selected_Card;
            if (card == null)
            {
                _detail.Text = string.Empty;
                _log_view.Set_Text(string.Empty);
                return;
            }
            _detail.Text = To_Windows_Newlines(Try_Pull(card.Pipe_Name, KC_Channel_Client.Command_Pull_Core));
            _log_view.Set_Text(To_Windows_Newlines(Try_Pull(card.Pipe_Name, KC_Channel_Client.Command_Pull_Logs)));
        }
        /// <summary>
        /// 把换行统一为 Windows 形式——多行 TextBox 显示需要 \r\n。
        /// </summary>
        /// <param name="text">原文。</param>
        /// <returns>统一换行后的文本。</returns>
        private static string To_Windows_Newlines(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        /// <summary>
        /// 发一次拉取——失败转成可显示的错误行。
        /// </summary>
        /// <param name="pipe_name">目标管道。</param>
        /// <param name="command">命令原文。</param>
        /// <returns>响应正文或错误行。</returns>
        private static string Try_Pull(string pipe_name, string command)
        {
            try
            {
                return KC_Channel_Client.Send(pipe_name, command, 500);
            }
            catch (IOException ex)
            {
                return "连接失败：" + ex.Message;
            }
            catch (TimeoutException ex)
            {
                return "连接超时：" + ex.Message;
            }
        }
    }
}
