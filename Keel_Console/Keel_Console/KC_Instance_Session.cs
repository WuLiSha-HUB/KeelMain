using System;
using System.Collections.Generic;
using System.Text;

namespace Keel_Console
{
    /// <summary>
    /// 单实例会话缓存——一个内核实例的卡信息、Core 串、日志全文与连接态。
    /// 实例消失后缓存保留（不再更新），供详情页回看。
    /// </summary>
    internal sealed class KC_Instance_Session
    {
        /// <summary>
        /// 日志行缓存。
        /// </summary>
        private readonly List<string> _log_lines;

        /// <summary>
        /// 日志全文本缓存（按下限重建）。
        /// </summary>
        private string _log_text;

        /// <summary>
        /// 日志文本是否需要重建。
        /// </summary>
        private bool _log_dirty;

        /// <summary>
        /// 构造会话——按 console 分配的实例 ID 与实例卡填初始信息。
        /// </summary>
        /// <param name="instance_id">console 分配的实例 ID。</param>
        /// <param name="card">实例卡。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public KC_Instance_Session(int instance_id, KC_Instance_Card card, long now_ms)
        {
            _log_lines = new List<string>();
            _log_text = string.Empty;
            _log_dirty = false;
            Instance_Id = instance_id;
            Pid = card.Pid;
            Process_Name = card.Process_Name;
            Pipe_Name = card.Pipe_Name;
            Start_Time_Ms = card.Start_Time_Ms;
            Heartbeat_Ms = card.Heartbeat_Ms;
            Online = true;
            Connected = false;
            Last_Error = string.Empty;
            Core_Text = string.Empty;
            Lost_Log_Count = 0;
            Updated_Ms = 0;
        }
        /// <summary>
        /// console 分配的实例 ID——本会话内一切查找与选择的主键，重启 console 后从 0 重新分配。
        /// </summary>
        public int Instance_Id { get; private set; }

        /// <summary>
        /// 进程 ID。
        /// </summary>
        public int Pid { get; private set; }

        /// <summary>
        /// 进程名。
        /// </summary>
        public string Process_Name { get; private set; }

        /// <summary>
        /// 通道名（命名管道）。
        /// </summary>
        public string Pipe_Name { get; private set; }

        /// <summary>
        /// 实例登记时刻（Unix 毫秒）——取自实例卡。
        /// </summary>
        public long Start_Time_Ms { get; private set; }

        /// <summary>
        /// 实例卡心跳时刻（Unix 毫秒）——取自最近一次扫描。
        /// </summary>
        public long Heartbeat_Ms { get; private set; }

        /// <summary>
        /// 是否仍被观测目录列为活实例。
        /// </summary>
        public bool Online { get; private set; }

        /// <summary>
        /// 最近一次请求是否成功。
        /// </summary>
        public bool Connected { get; private set; }

        /// <summary>
        /// 最近一次失败或异常提示——成功且无异常时为空串。
        /// </summary>
        public string Last_Error { get; private set; }

        /// <summary>
        /// 最近一次拉到的 Core Info 串。
        /// </summary>
        public string Core_Text { get; private set; }

        /// <summary>
        /// 最近一次成功请求的时刻（Unix 毫秒）；从未成功为 0。
        /// </summary>
        public long Updated_Ms { get; private set; }

        /// <summary>
        /// 当前日志行数。
        /// </summary>
        public int Log_Line_Count
        {
            get
            {
                return _log_lines.Count;
            }
        }

        /// <summary>
        /// 累计丢弃的日志行数——仅计因缓存上限截头丢掉的旧行。
        /// </summary>
        public int Lost_Log_Count { get; private set; }

        /// <summary>
        /// 日志全文——行间以 <c>\r\n</c> 连接，变化后才重建。
        /// </summary>
        public string Log_Text
        {
            get
            {
                if (_log_dirty == true)
                {
                    StringBuilder builder = new StringBuilder();
                    for (int i = 0; i < _log_lines.Count; i = i + 1)
                    {
                        builder.Append(_log_lines[i]);
                        builder.Append("\r\n");
                    }
                    _log_text = builder.ToString();
                    _log_dirty = false;
                }
                return _log_text;
            }
        }

        /// <summary>
        /// 用最新实例卡刷新身份与心跳，并标记为在线。
        /// </summary>
        /// <param name="card">实例卡。</param>
        public void Update_Card(KC_Instance_Card card)
        {
            Process_Name = card.Process_Name;
            Pipe_Name = card.Pipe_Name;
            Start_Time_Ms = card.Start_Time_Ms;
            Heartbeat_Ms = card.Heartbeat_Ms;
            Online = true;
        }

        /// <summary>
        /// 标记为离线——缓存保留，不再更新。
        /// </summary>
        public void Mark_Offline()
        {
            Online = false;
            Connected = false;
        }

        /// <summary>
        /// 记录一次成功的 Core 拉取。
        /// </summary>
        /// <param name="text">Core Info 串。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public void Set_Core_OK(string text, long now_ms)
        {
            Core_Text = text;
            Connected = true;
            Last_Error = string.Empty;
            Updated_Ms = now_ms;
        }

        /// <summary>
        /// 记录一次失败的 Core 拉取。
        /// </summary>
        /// <param name="error">失败原因。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public void Set_Core_Fail(string error, long now_ms)
        {
            Connected = false;
            Last_Error = error;
            Updated_Ms = now_ms;
        }

        /// <summary>
        /// 记录一次成功的日志拉取——按尾部锚合并增量，超出上限则截头。
        /// </summary>
        /// <param name="snapshot">服务端全量日志快照（一行一条）。</param>
        /// <param name="log_limit">缓存行数上限。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public void Set_Logs_OK(string snapshot, int log_limit, long now_ms)
        {
            string[] new_lines = Split_Lines(snapshot);
            int start = 0;
            bool broken = false;
            if (_log_lines.Count > 0 && new_lines.Length > 0)
            {
                string anchor = _log_lines[_log_lines.Count - 1];
                int anchor_index = -1;
                for (int i = new_lines.Length - 1; i >= 0; i = i - 1)
                {
                    if (string.Equals(new_lines[i], anchor, StringComparison.Ordinal) == true)
                    {
                        anchor_index = i;
                        break;
                    }
                }
                if (anchor_index >= 0)
                {
                    start = anchor_index + 1;
                }
                else
                {
                    broken = true;
                }
            }
            for (int i = start; i < new_lines.Length; i = i + 1)
            {
                _log_lines.Add(new_lines[i]);
            }
            int over = _log_lines.Count - log_limit;
            if (over > 0)
            {
                _log_lines.RemoveRange(0, over);
                Lost_Log_Count = Lost_Log_Count + over;
            }
            _log_dirty = true;
            Connected = true;
            if (broken == true)
            {
                Last_Error = "日志断档：上一批尾部未出现在新快照中（可能溢出）";
            }
            else
            {
                Last_Error = string.Empty;
            }
            Updated_Ms = now_ms;
        }

        /// <summary>
        /// 记录一次失败的日志拉取。
        /// </summary>
        /// <param name="error">失败原因。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public void Set_Logs_Fail(string error, long now_ms)
        {
            Connected = false;
            Last_Error = error;
            Updated_Ms = now_ms;
        }

        /// <summary>
        /// 切分快照为行数组——去掉行尾 <c>\r</c> 与末尾空行。
        /// </summary>
        /// <param name="snapshot">快照文本。</param>
        /// <returns>行数组。</returns>
        private static string[] Split_Lines(string snapshot)
        {
            if (string.IsNullOrEmpty(snapshot) == true)
            {
                return new string[0];
            }
            string[] raw = snapshot.Split('\n');
            int count = raw.Length;
            while (count > 0 && raw[count - 1].Trim().Length == 0)
            {
                count = count - 1;
            }
            string[] result = new string[count];
            for (int i = 0; i < count; i = i + 1)
            {
                result[i] = raw[i].TrimEnd('\r');
            }
            return result;
        }
        /// <summary>
        /// 实例当前是否开着详细模式——仅在 Debug_Known 为真时有意义。
        /// </summary>
        public bool Debug_On { get; private set; }
        /// <summary>
        /// 是否已从实例查询到详细模式状态。
        /// </summary>
        public bool Debug_Known { get; private set; }
        /// <summary>
        /// 记录一次成功的状态查询。
        /// </summary>
        /// <param name="debug_on">实例当前是否开着详细模式。</param>
        /// <param name="now_ms">当前时刻（Unix 毫秒）。</param>
        public void Set_Status_OK(bool debug_on, long now_ms)
        {
            Debug_On = debug_on;
            Debug_Known = true;
            Updated_Ms = now_ms;
        }
    }
}
