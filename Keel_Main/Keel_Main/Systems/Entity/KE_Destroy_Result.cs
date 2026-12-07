namespace Keel_Main
{
    /// <summary>
    /// 实体销毁结果——销毁路径的完整出口。
    /// </summary>
    public enum KE_Destroy_Result
    {
        /// <summary>
        /// 销毁成功。
        /// </summary>
        Destroy_OK,

        /// <summary>
        /// 槽号未命中——越界或该槽当前不活跃。
        /// </summary>
        Destroy_Not_Found
    }
}
