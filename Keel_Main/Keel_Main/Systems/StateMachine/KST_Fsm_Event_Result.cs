namespace Keel_Main
{
    /// <summary>
    /// 状态机事件输入结果。
    /// </summary>
    public enum KST_Fsm_Event_Result
    {
        /// <summary>
        /// 事件命中转移——状态已迁移、驻留帧已清零。
        /// </summary>
        Event_Accepted,

        /// <summary>
        /// 事件未命中——当前态无此转移（含任意态通配），状态不动。
        /// </summary>
        Event_No_Match,

        /// <summary>
        /// 槽号越界或空槽——无状态机实体可接收事件。
        /// </summary>
        Event_Slot_Empty
    }
}
