namespace Keel_Main
{
    /// <summary>
    /// 3D 判定组创建结果——创建路径的完整出口，不给「静默失败」留空档。
    /// </summary>
    public enum K3D_Create_Result
    {
        /// <summary>
        /// 创建成功——槽位已写入并已触发生成时槽位。
        /// </summary>
        Create_OK,

        /// <summary>
        /// 槽池已满——无空闲槽号。
        /// </summary>
        Create_Slot_Full,

        /// <summary>
        /// 包键未登记——不在包表内。
        /// </summary>
        Create_Pack_Not_Found,

        /// <summary>
        /// 组键未登记——不在该包的组类型集内。
        /// </summary>
        Create_Group_Not_Found
    }
}
