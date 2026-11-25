using System;
using System.Diagnostics;

namespace Keel_Main
{
    /// <summary>
    /// 日志级别——两级：诊断（可截断）与告警（不可静默）。
    /// </summary>
    internal enum Log_Level
    {
        /// <summary>
        /// 诊断级——调试事件流；观测模块可截断、不转发。
        /// </summary>
        Diagnostic,

        /// <summary>
        /// 告警级——单元异常 / 水位超限 / 慢帧；观测关也必须出声。
        /// </summary>
        Alarm
    }

    /// <summary>
    /// 内核统一出声出口——全部内核日志经此发出。
    /// 未挂接收端时回落 <see cref="Trace"/>（保持既有可见性）；观测模块挂载后经 <see cref="Set_Sink"/> 接管转发。
    /// </summary>
    internal sealed class K_Log_Port
    {
        /// <summary>
        /// 日志接收端——观测模块挂载后接管转发；为 null 时仅落 Trace。
        /// </summary>
        private Action<Log_Level, string>? _sink;

        /// <summary>
        /// 设日志接收端——观测模块挂载后接管转发；传 null 只落 Trace。
        /// </summary>
        /// <param name="sink">接收委托（级别 + 消息）。</param>
        public void Set_Sink(Action<Log_Level, string>? sink)
        {
            _sink = sink;
        }

        /// <summary>
        /// 发诊断级日志——调试事件流，可被观测模块截断。
        /// </summary>
        /// <param name="message">消息全文（模块 | 动词 | 参数）。</param>
        public void Diagnostic(string message)
        {
            Emit(Log_Level.Diagnostic, message);
        }

        /// <summary>
        /// 发告警级日志——异常 / 水位 / 慢帧，不可静默。
        /// </summary>
        /// <param name="message">消息全文（模块 | 动词 | 参数）。</param>
        public void Alarm(string message)
        {
            Emit(Log_Level.Alarm, message);
        }

        /// <summary>
        /// 实际发出——先落 Trace（兜底可见性，告警走 Error、诊断走 Warning），再交付接收端（若有）。
        /// </summary>
        /// <param name="level">日志级别。</param>
        /// <param name="message">消息全文。</param>
        private void Emit(Log_Level level, string message)
        {
            if (level == Log_Level.Alarm)
            {
                Trace.TraceError(message);
            }
            else
            {
                Trace.TraceWarning(message);
            }
            Action<Log_Level, string>? sink = _sink;
            if (sink != null)
            {
                sink(level, message);
            }
        }
    }
}
