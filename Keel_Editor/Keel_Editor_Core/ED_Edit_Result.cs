namespace Keel_Editor_Core
{
    /// <summary>
    /// 编辑与保存的结果码——模型层只产前两个，保存面（`ED_Set_Writer` / `ED_Deco_Writer`）产后三个。
    /// 拒绝一律带诊断（`ED_Edit_Model.Last_Error`），不静默返回。
    /// </summary>
    public enum ED_Edit_Result
    {
        /// <summary>
        /// 编辑动作已生效（内存态，未落盘）。
        /// </summary>
        Edit_OK = 0,

        /// <summary>
        /// 编辑动作被拒——原因记入 `Last_Error`，模型保持原状。
        /// </summary>
        Edit_Rejected = 1,

        /// <summary>
        /// 保存成功——两包已原子替换。
        /// </summary>
        Save_OK = 2,

        /// <summary>
        /// 保存前全量校验未通过——零写盘。
        /// </summary>
        Save_Validate_Failed = 3,

        /// <summary>
        /// 校验通过但写盘失败——原文件保留，原因记入诊断。
        /// </summary>
        Save_Write_Failed = 4
    }
}
