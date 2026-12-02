namespace Keel_Main
{
    /// <summary>
    /// 内核运行状态——持续值，可随时读取。
    /// </summary>
    public enum Core_State : int
    {
        /// <summary>
        /// 内核线程未启动或已停止。
        /// </summary>
        Stopped = 0,

        /// <summary>
        /// 内核线程存活（含关闭前的队列排空阶段——此时它确实在跑）。
        /// </summary>
        Running = 1
    }
}
