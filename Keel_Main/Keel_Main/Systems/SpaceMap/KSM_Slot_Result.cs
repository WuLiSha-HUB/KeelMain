namespace Keel_Main
{
    /// <summary>
    /// 槽位操作结果——一次性事件产物，与状态分属不同枚举。
    /// </summary>
    public enum KSM_Slot_Result
    {
        /// <summary>
        /// 操作成功——实体已落位或槽已按要求写入。
        /// </summary>
        Slot_OK,

        /// <summary>
        /// 该实体槽已占用——重复建槽被拒。
        /// </summary>
        Slot_Exists,

        /// <summary>
        /// 该实体槽为空——落位 / 读写属性 / 释放时未命中。
        /// </summary>
        Slot_Not_Found,

        /// <summary>
        /// 实体槽号越界——不在 <c>1..Slot_Capacity</c> 内，调用方给出了非法槽号。
        /// </summary>
        Slot_Entity_Out_Of_Range
    }
}
