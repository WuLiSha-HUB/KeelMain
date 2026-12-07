namespace Keel_Main
{
    /// <summary>
    /// 实体创建结果——创建路径的完整出口，不给「静默失败」留空档。
    /// </summary>
    public enum KE_Create_Result
    {
        /// <summary>
        /// 创建成功。
        /// </summary>
        Create_OK,

        /// <summary>
        /// 槽池已满——空闲栈为空。
        /// </summary>
        Create_Slot_Full,

        /// <summary>
        /// 模板未登记——实体键不在模板表内。
        /// </summary>
        Create_Key_Not_Found,

        /// <summary>
        /// 内核构造失败——单元类型键未登记、类别不符或产物为空。
        /// </summary>
        Create_Unit_Failed
    }
}
