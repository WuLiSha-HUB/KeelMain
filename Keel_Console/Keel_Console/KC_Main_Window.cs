using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Keel_Console
{
    /// <summary>
    /// 主窗口——观测台：概览（实例列表 + 自信息）/ 详情（Core 与日志）/ 配置三页签。
    /// 数据由后台轮询泵维护，界面只渲染缓存（切换实例不触发重拉）。
    /// </summary>
    internal sealed class KC_Main_Window : Form
    {
        /// <summary>
        /// 实例扫描周期（毫秒）。
        /// </summary>
        private const int Scan_Interval_Ms = 1000;

        /// <summary>
        /// 界面渲染周期（毫秒）。
        /// </summary>
        private const int Render_Interval_Ms = 200;

        /// <summary>
        /// 手动命令超时（毫秒）。
        /// </summary>
        private const int Manual_Timeout_Ms = 500;

        /// <summary>
        /// console 配置。
        /// </summary>
        private readonly KC_Config _config;

        /// <summary>
        /// 发现器。
        /// </summary>
        private readonly KC_Discovery _discovery;

        /// <summary>
        /// 会话表。
        /// </summary>
        private readonly KC_Session_Store _store;

        /// <summary>
        /// 自信息。
        /// </summary>
        private readonly KC_App_Info _app_info;

        /// <summary>
        /// 后台轮询泵。
        /// </summary>
        private readonly KC_Poll_Pump _pump;

        /// <summary>
        /// 页签容器。
        /// </summary>
        private readonly TabControl _tabs;

        /// <summary>
        /// 概览页。
        /// </summary>
        private readonly KC_Home_Page _home_page;

        /// <summary>
        /// 详情页。
        /// </summary>
        private readonly KC_Detail_Page _detail_page;

        /// <summary>
        /// 配置页。
        /// </summary>
        private readonly KC_Config_Page _config_page;

        /// <summary>
        /// 扫描定时器。
        /// </summary>
        private readonly Timer _scan_timer;

        /// <summary>
        /// 渲染定时器。
        /// </summary>
        private readonly Timer _render_timer;

        /// <summary>
        /// 构造主窗口——装三页、起定时器；轮询在载入后启动。
        /// </summary>
        public KC_Main_Window()
        {
            Text = "Keel Console — 观测台";
            Width = 1200;
            Height = 1200;
            StartPosition = FormStartPosition.CenterScreen;

            _config = new KC_Config();
            _config.Load();
            _discovery = new KC_Discovery();
            _store = new KC_Session_Store();
            _app_info = new KC_App_Info();
            _pump = new KC_Poll_Pump(_store, _config);

            _home_page = new KC_Home_Page();
            _home_page.Dock = DockStyle.Fill;

            _detail_page = new KC_Detail_Page();
            _detail_page.Dock = DockStyle.Fill;
            _detail_page.Pid_Changed += On_Detail_Pid_Changed;
            _detail_page.Debug_On_Requested += On_Debug_On_Requested;
            _detail_page.Debug_Off_Requested += On_Debug_Off_Requested;

            _config_page = new KC_Config_Page();
            _config_page.Dock = DockStyle.Fill;
            _config_page.Save_Requested += On_Config_Save_Requested;
            _config_page.Load_From(_config);

            TabPage home_tab = new TabPage("概览");
            home_tab.Controls.Add(_home_page);
            TabPage detail_tab = new TabPage("详情");
            detail_tab.Controls.Add(_detail_page);
            TabPage config_tab = new TabPage("配置");
            config_tab.Controls.Add(_config_page);

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.TabPages.Add(home_tab);
            _tabs.TabPages.Add(detail_tab);
            _tabs.TabPages.Add(config_tab);

            Controls.Add(_tabs);

            _scan_timer = new Timer();
            _scan_timer.Interval = Scan_Interval_Ms;
            _scan_timer.Tick += On_Scan_Tick;

            _render_timer = new Timer();
            _render_timer.Interval = Render_Interval_Ms;
            _render_timer.Tick += On_Render_Tick;

            Load += On_Window_Loaded;
            FormClosed += On_Window_Closed;
        }

        /// <summary>
        /// 窗口载入——首扫、起轮询与定时器。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Window_Loaded(object? sender, EventArgs e)
        {
            Scan_Once();
            _pump.Start();
            _scan_timer.Start();
            _render_timer.Start();
        }

        /// <summary>
        /// 窗口关闭——停定时器、收轮询线程。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Window_Closed(object? sender, FormClosedEventArgs e)
        {
            _scan_timer.Stop();
            _render_timer.Stop();
            _pump.Dispose();
        }

        /// <summary>
        /// 扫描定时——刷发现与会话表。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Scan_Tick(object? sender, EventArgs e)
        {
            Scan_Once();
        }

        /// <summary>
        /// 渲染定时——按缓存重绘详情与自信息。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Render_Tick(object? sender, EventArgs e)
        {
            _detail_page.Render(_store.Get_Session(_detail_page.Selected_Id));
            Update_Home_Info();
        }

        /// <summary>
        /// 扫一次目录——同步会话表、刷两页显示面。
        /// </summary>
        private void Scan_Once()
        {
            List<KC_Instance_Card> cards = _discovery.Scan();
            for (int i = 0; i < cards.Count; i = i + 1)
            {
                _app_info.Note_Seen(cards[i].Pipe_Name);
            }
            _store.Sync_Cards(cards);
            List<KC_Instance_Session> sessions = _store.Get_Sessions();
            _home_page.Fill(sessions);
            _detail_page.Fill(sessions);
            Update_Home_Info();
        }

        /// <summary>
        /// 刷概览页的自信息汇总。
        /// </summary>
        private void Update_Home_Info()
        {
            string[] version_parts = KC_App_Info.Split_Version(KC_App_Info.Version_Text);
            _home_page.Set_Info_Item("版本", version_parts[0]);
            _home_page.Set_Info_Item("编译时间", KC_App_Info.Format_Build_Time(version_parts[1]));
            _home_page.Set_Info_Item("哈希", version_parts[2]);
            _home_page.Set_Info_Item("运行时长", _app_info.Get_Uptime_Text());
            _home_page.Set_Info_Item("活动实例", _store.Get_Online_Count().ToString(CultureInfo.InvariantCulture));
            _home_page.Set_Info_Item("累积发现", _app_info.Seen_Count.ToString(CultureInfo.InvariantCulture));
            _home_page.Set_Info_Item("观测目录", _discovery.Dir);
        }

        /// <summary>
        /// 详情页选中变化——只重渲染缓存。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Detail_Pid_Changed(object? sender, EventArgs e)
        {
            _detail_page.Render(_store.Get_Session(_detail_page.Selected_Id));
        }

        /// <summary>
        /// 开 debug 按钮——对选中实例发命令。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_On_Requested(object? sender, EventArgs e)
        {
            Send_To_Selected(KC_Channel_Client.Command_Debug_On);
        }

        /// <summary>
        /// 关 debug 按钮——对选中实例发命令。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Debug_Off_Requested(object? sender, EventArgs e)
        {
            Send_To_Selected(KC_Channel_Client.Command_Debug_Off);
        }

        /// <summary>向详情页选中实例发一条命令——无选中等同无操作；失败留 Trace 痕迹，同时由随后的轮询把错误反映到状态行。</summary>
        /// <param name="command">命令原文。</param>
        private void Send_To_Selected(string command)
        {
            KC_Instance_Session? session = _store.Get_Session(_detail_page.Selected_Id);
            if (session == null)
            {
                return;
            }
            try
            {
                KC_Channel_Client.Send(session.Pipe_Name, command, Manual_Timeout_Ms);
            }
            catch (IOException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 手动命令失败 ｜ " + command + " ｜ " + ex.Message);
            }
            catch (TimeoutException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 手动命令超时 ｜ " + command + " ｜ " + ex.Message);
            }
        }

        /// <summary>
        /// 配置页保存——写回配置对象并落盘。
        /// </summary>
        /// <param name="sender">事件源。</param>
        /// <param name="e">事件参数。</param>
        private void On_Config_Save_Requested(object? sender, EventArgs e)
        {
            _config_page.Save_To(_config);
            _config_page.Set_Status("已保存（轮询周期与日志上限对下一轮生效）");
            Update_Home_Info();
        }
    }
}
