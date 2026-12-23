namespace Keel_Main
{
    /// <summary>
    /// 状态机创建结果——创建路径的完整出口，不给「静默失败」留空档。
    /// </summary>
    public enum KST_Fsm_Create_Result
    {
        /// <summary>
        /// 创建成功。
        /// </summary>
        Create_OK,

        /// <summary>
        /// 槽池已满——无空闲槽号。
        /// </summary>
        Create_Slot_Full,

        /// <summary>
        /// 机器键未登记——不在机器模板表内。
        /// </summary>
        Create_Key_Not_Found
    }
}
