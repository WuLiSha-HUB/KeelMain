namespace Keel_SpaceMap
{
    /// <summary>
    /// 槽位操作结果——一次性事件产物，与状态分属不同枚举。
    /// </summary>
    public enum KSM_Slot_Result
    {
        /// <summary>
        /// 分配成功——实体已落位并写入槽。
        /// </summary>
        Slot_OK,

        /// <summary>
        /// 槽已满——已达 <c>Slot_Capacity</c> 上限，本次未写入。
        /// </summary>
        Slot_Full,

        /// <summary>
        /// 该实例号已占用一个槽——重复分配被拒。
        /// </summary>
        Slot_Exists,

        /// <summary>
        /// 该实例号没有槽——释放 / 读写位置时未命中。
        /// </summary>
        Slot_Not_Found
    }
}
