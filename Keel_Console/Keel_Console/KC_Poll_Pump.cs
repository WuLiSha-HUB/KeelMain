using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Keel_Console
{
    /// <summary>
    /// 轮询泵——后台线程按周期对每个在线实例拉 Core 与日志，写入会话缓存。
    /// 与当前选中无关：未显示详情时缓存同样保持最新。
    /// </summary>
    internal sealed class KC_Poll_Pump : IDisposable
    {
        /// <summary>
        /// 单次请求超时（毫秒）。
        /// </summary>
        private const int Request_Timeout_Ms = 500;

        /// <summary>
        /// 会话表。
        /// </summary>
        private readonly KC_Session_Store _store;

        /// <summary>
        /// 配置——轮询周期与自动开 debug。
        /// </summary>
        private readonly KC_Config _config;

        /// <summary>
        /// 已自动开过 debug 的实例通道名。
        /// </summary>
        private readonly HashSet<string> _debug_opened;

        /// <summary>
        /// 轮询线程。
        /// </summary>
        private Thread? _thread;

        /// <summary>
        /// 停止标志。
        /// </summary>
        private volatile bool _stop;

        /// <summary>
        /// 是否已释放。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造轮询泵——尚未启动。
        /// </summary>
        /// <param name="store">会话表。</param>
        /// <param name="config">配置。</param>
        public KC_Poll_Pump(KC_Session_Store store, KC_Config config)
        {
            _store = store;
            _config = config;
            _debug_opened = new HashSet<string>();
            _stop = false;
            _disposed = false;
        }

        /// <summary>
        /// 启动轮询——后台线程周期取数。
        /// </summary>
        public void Start()
        {
            if (_disposed == true)
            {
                return;
            }
            _thread = new Thread(Loop);
            _thread.IsBackground = true;
            _thread.Name = "Keel_Console_Poll";
            _thread.Start();
        }

        /// <summary>
        /// 停止轮询——置标志并回收线程。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            _stop = true;
            Thread? thread = _thread;
            if (thread != null)
            {
                thread.Join(1000);
                _thread = null;
            }
        }

        /// <summary>
        /// 轮询主循环——按周期跑一轮，间隔按配置。
        /// </summary>
        private void Loop()
        {
            while (_stop == false)
            {
                Poll_Once();
                int interval = _config.Poll_Ms;
                if (interval < 100)
                {
                    interval = 100;
                }
                int slept = 0;
                while (_stop == false && slept < interval)
                {
                    Thread.Sleep(100);
                    slept = slept + 100;
                }
            }
        }

        /// <summary>跑一轮——对每个在线实例取 Core / 日志 / 状态。</summary>
        private void Poll_Once()
        {
            List<KC_Instance_Session> sessions = _store.Get_Online_Sessions();
            for (int i = 0; i < sessions.Count; i = i + 1)
            {
                if (_stop == true)
                {
                    return;
                }
                KC_Instance_Session session = sessions[i];
                if (_config.Auto_Debug == true && _debug_opened.Contains(session.Pipe_Name) == false)
                {
                    _debug_opened.Add(session.Pipe_Name);
                    Send_Quietly(session.Pipe_Name, KC_Channel_Client.Command_Debug_On);
                }
                Pull_Core(session);
                Pull_Frame(session);
                Pull_Logs(session);
                Pull_Status(session);
            }
        }

        /// <summary>
        /// 拉一次 Core 并写入会话。
        /// </summary>
        /// <param name="session">目标会话。</param>
        private void Pull_Core(KC_Instance_Session session)
        {
            long now_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try
            {
                string text = KC_Channel_Client.Send(session.Pipe_Name, KC_Channel_Client.Command_Pull_Core, Request_Timeout_Ms);
                session.Set_Core_OK(text, now_ms);
            }
            catch (IOException ex)
            {
                session.Set_Core_Fail("连接失败：" + ex.Message, now_ms);
            }
            catch (TimeoutException ex)
            {
                session.Set_Core_Fail("连接超时：" + ex.Message, now_ms);
            }
        }
        /// <summary>
        /// 拉一次画面帧并写入会话。
        /// </summary>
        /// <param name="session">目标会话。</param>
        private void Pull_Frame(KC_Instance_Session session)
        {
            long now_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try
            {
                string text = KC_Channel_Client.Send(session.Pipe_Name, KC_Channel_Client.Command_Pull_Frame, Request_Timeout_Ms);
                session.Set_Frame_OK(text, now_ms);
            }
            catch (IOException ex)
            {
                session.Set_Frame_Fail("连接失败：" + ex.Message, now_ms);
            }
            catch (TimeoutException ex)
            {
                session.Set_Frame_Fail("连接超时：" + ex.Message, now_ms);
            }
        }

        /// <summary>
        /// 拉一次日志并并入会话缓存。
        /// </summary>
        /// <param name="session">目标会话。</param>
        private void Pull_Logs(KC_Instance_Session session)
        {
            long now_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try
            {
                string text = KC_Channel_Client.Send(session.Pipe_Name, KC_Channel_Client.Command_Pull_Logs, Request_Timeout_Ms);
                session.Set_Logs_OK(text, _config.Log_Limit, now_ms);
            }
            catch (IOException ex)
            {
                session.Set_Logs_Fail("连接失败：" + ex.Message, now_ms);
            }
            catch (TimeoutException ex)
            {
                session.Set_Logs_Fail("连接超时：" + ex.Message, now_ms);
            }
        }
        /// <summary>
        /// 拉一次状态——取详细模式开关；失败保留上次已知值，只留 Trace 痕迹。
        /// </summary>
        /// <param name="session">目标会话。</param>
        private void Pull_Status(KC_Instance_Session session)
        {
            long now_ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            try
            {
                string text = KC_Channel_Client.Send(session.Pipe_Name, KC_Channel_Client.Command_Get_Status, Request_Timeout_Ms);
                bool debug_on;
                if (KC_Channel_Client.Try_Get_Debug(text, out debug_on) == true)
                {
                    session.Set_Status_OK(debug_on, now_ms);
                }
            }
            catch (IOException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 状态查询失败 ｜ " + session.Pipe_Name + " ｜ " + ex.Message);
            }
            catch (TimeoutException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 状态查询超时 ｜ " + session.Pipe_Name + " ｜ " + ex.Message);
            }
        }

        /// <summary>发一条不关心结果的命令——失败只留 Trace 痕迹，不打断轮询。</summary>
        /// <param name="pipe_name">通道名。</param>
        /// <param name="command">命令原文。</param>
        private static void Send_Quietly(string pipe_name, string command)
        {
            try
            {
                KC_Channel_Client.Send(pipe_name, command, Request_Timeout_Ms);
            }
            catch (IOException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 自动开 debug 失败 ｜ " + pipe_name + " ｜ " + ex.Message);
            }
            catch (TimeoutException ex)
            {
                System.Diagnostics.Trace.TraceWarning("Keel_Console ｜ 自动开 debug 超时 ｜ " + pipe_name + " ｜ " + ex.Message);
            }
        }
    }
}
