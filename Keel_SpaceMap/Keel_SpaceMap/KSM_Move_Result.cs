namespace Keel_SpaceMap
{
    /// <summary>
    /// 移动解析结果——只描述本次位移是否可走，不写回槽。
    /// </summary>
    public enum KSM_Move_Result
    {
        /// <summary>
        /// 位移完全可走——输出位移等于输入位移。
        /// </summary>
        Move_OK,

        /// <summary>
        /// 位移被静态网格或动态圆挡下一部分——输出位移为各轴允许的分量。
        /// </summary>
        Move_Blocked,

        /// <summary>
        /// 该实例号没有槽——无位置可解析。
        /// </summary>
        Move_Not_Found
    }
}
