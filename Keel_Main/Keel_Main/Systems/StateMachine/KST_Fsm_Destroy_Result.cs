namespace Keel_Main
{
    /// <summary>
    /// 状态机销毁结果。
    /// </summary>
    public enum KST_Fsm_Destroy_Result
    {
        /// <summary>
        /// 销毁成功。
        /// </summary>
        Destroy_OK,

        /// <summary>
        /// 槽号越界或空槽——未找到可销毁的状态机实体。
        /// </summary>
        Destroy_Not_Found
    }
}
