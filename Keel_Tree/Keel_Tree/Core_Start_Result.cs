namespace Keel_Tree
{
    /// <summary>
    /// 内核启动结果——一次性事件产物，与运行状态分属两个枚举。
    /// </summary>
    public enum Core_Start_Result : int
    {
        /// <summary>
        /// 启动成功。
        /// </summary>
        Start_OK = 0,

        /// <summary>
        /// 启动失败（本实例已释放，不可再次启动）。
        /// </summary>
        Start_FAIL = 1,

        /// <summary>
        /// 内核已在运行，本次启动请求被忽略。
        /// </summary>
        Start_ALREADY = 2
    }
}
