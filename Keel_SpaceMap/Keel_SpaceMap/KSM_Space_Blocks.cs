namespace Keel_SpaceMap
{
    /// <summary>
    /// 本成员使用的地区块 ID 单点——与 <c>docs/data-blocks.md</c> 的登记条目一一对应。
    /// 块 ID 一旦登记永不重用；类型与长度一经登记不可改，要改就开新 ID。
    /// </summary>
    public static class KSM_Space_Blocks
    {
        /// <summary>
        /// 实体槽位块——每槽一个实例号，0 表示空槽。
        /// </summary>
        public const int Slot_Id = 2000;

        /// <summary>
        /// 实体槽数据块——每槽四个 long：X / Y / Z / 半径（千分位定点）。
        /// </summary>
        public const int Slot_Data = 2001;

        /// <summary>
        /// 每槽的 long 分量个数——X / Y / Z / 半径。
        /// </summary>
        public const int Slot_Long_Count = 4;

        /// <summary>
        /// 槽上限——本成员定长池的容量，满则拒绝分配。
        /// </summary>
        public const int Slot_Capacity = 64;
    }
}
