namespace Keel_Tree
{
    /// <summary>
    /// 帧注入结果。
    /// </summary>
    public enum Push_Result : int
    {
        /// <summary>
        /// 已接受（帧已入池）。
        /// </summary>
        Push_Accepted = 0,

        /// <summary>
        /// 被拒——内核未运行或已进入关闭流程（不再接收）。
        /// </summary>
        Push_Rejected_Stopped = 1
    }
}
