namespace Keel_Main
{
    /// <summary>
    /// 状态机成员使用的数据区块 ID 单点——与 <c>docs/data-blocks.md</c> 的登记条目一一对应。
    /// 块 ID 一旦登记永不重用；类型与长度一经登记不可改，要改就开新 ID。
    /// </summary>
    public static class KST_Fsm_Blocks
    {
        /// <summary>
        /// 槽位状态块——每槽当前状态号，0 表示空槽。
        /// </summary>
        public const int Slot_State = 5000;

        /// <summary>
        /// 槽位驻留帧块——每槽入态后的驻留帧计数。
        /// </summary>
        public const int Slot_State_Frame = 5001;

        /// <summary>
        /// 槽位模板块——每槽模板序号（模板表下标 + 1），0 表示无。
        /// </summary>
        public const int Slot_Machine = 5002;

        /// <summary>
        /// 活跃槽计数块——免全表扫。
        /// </summary>
        public const int Used_Count = 5003;

        /// <summary>
        /// 槽上限——本成员定长池的容量，满则拒绝分配（扩容须开新块 ID）。
        /// </summary>
        public const int Slot_Capacity = 4096;
    }
}
