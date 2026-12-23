namespace Keel_Main
{
    /// <summary>
    /// 3D 判定组销毁结果。
    /// </summary>
    public enum K3D_Destroy_Result
    {
        /// <summary>
        /// 销毁成功——槽位已清空并已触发销毁时槽位。
        /// </summary>
        Destroy_OK,

        /// <summary>
        /// 槽号越界或空槽——无组实体可销毁。
        /// </summary>
        Destroy_Not_Found
    }
}
