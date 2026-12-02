namespace Keel_Main
{
    /// <summary>
    /// 日志级别常量——内核日志分级的唯一口径。
    /// 接口入参为 int：1 / 2 / 3 分别对应 INFO / WARN / ERR；其余值一律按 INFO 处理。
    /// </summary>
    public static class Log_Levels
    {
        /// <summary>
        /// 信息级——对人观测有价值的常规事件。
        /// </summary>
        public const int Log_Level_Info = 1;

        /// <summary>
        /// 告警级——不影响运行但需留意的异常征兆。
        /// </summary>
        public const int Log_Level_Warn = 2;

        /// <summary>
        /// 错误级——影响运行的错误，除全量日志外另落错误速查。
        /// </summary>
        public const int Log_Level_Err = 3;
    }

    /// <summary>
    /// 内核统一出声出口——全部内核日志经此发出，是内核唯一的日志入口与出口。
    /// 由内核实现并挂在内核实例上；调用方只依赖本接口，不感知队列、落盘与观测通道。
    /// </summary>
    public interface I_Log
    {
        /// <summary>
        /// 写一条日志——时间戳由实现方在入口处生成，调用方不传时间。
        /// </summary>
        /// <param name="level">级别：1 INFO / 2 WARN / 3 ERR；其余值按 INFO 处理。</param>
        /// <param name="from">来源标识（模块名）。</param>
        /// <param name="context">日志内容。</param>
        void Log_Write(int level, string from, string context);
    }
}
