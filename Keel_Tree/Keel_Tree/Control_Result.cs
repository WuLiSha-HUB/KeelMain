namespace Keel_Tree
{
    /// <summary>
    /// 控制面动作结果——state 切换 / modal 压栈 / modal 弹栈共用一枚枚举。
    /// 动作已排入帧末生效队列或已在装配期立即生效：<see cref="Control_OK"/>。
    /// </summary>
    public enum Control_Result
    {
        /// <summary>
        /// 动作已接受。
        /// </summary>
        Control_OK,

        /// <summary>
        /// 入参非法（如单元为 null）。
        /// </summary>
        Control_Fail_Invalid,

        /// <summary>
        /// modal 栈为空，无可弹出。
        /// </summary>
        Control_Fail_Empty,

        /// <summary>
        /// 登记键已被占用（同一系统段 / 同一所有者重复登记）。
        /// </summary>
        Control_Fail_Duplicate
    }
}
