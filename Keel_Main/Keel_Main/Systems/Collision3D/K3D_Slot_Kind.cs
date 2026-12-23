namespace Keel_Main
{
    /// <summary>
    /// 组实体的三个事件槽位——生成时 / 销毁时 / 碰撞时。
    /// </summary>
    public enum K3D_Slot_Kind
    {
        /// <summary>
        /// 生成时——创建组实体时同步触发。
        /// </summary>
        Born,

        /// <summary>
        /// 销毁时——销毁组实体时同步触发。
        /// </summary>
        Dead,

        /// <summary>
        /// 碰撞时——组 × 组 结算命中时同步触发（同对一次存在期至多一次）。
        /// </summary>
        Hit
    }
}
