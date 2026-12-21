namespace Keel_Editor_Core
{
    /// <summary>
    /// 地图编辑与保存的结果码——模型层产前两个（`ED_Map_Edit_Model` 原子写面），保存面（`ED_Map_Writer`）产后三个。
    /// 拒绝一律带诊断（`Last_Error` / `error`），不静默返回。
    /// </summary>
    public enum ED_Map_Edit_Result
    {
        /// <summary>
        /// 写入已生效（内存态）——含钳制后写入。
        /// </summary>
        Edit_OK = 0,

        /// <summary>
        /// 写入被拒——原因记入 `Last_Error`，槽位保持原状。
        /// </summary>
        Edit_Rejected = 1,

        /// <summary>
        /// 保存成功——地图已原子替换且重装回读一致。
        /// </summary>
        Save_OK = 2,

        /// <summary>
        /// 保存前编码失败——零写盘。
        /// </summary>
        Save_Validate_Failed = 3,

        /// <summary>
        /// 写盘或重装回读失败——原文件保留，原因记入诊断。
        /// </summary>
        Save_Write_Failed = 4
    }
}
