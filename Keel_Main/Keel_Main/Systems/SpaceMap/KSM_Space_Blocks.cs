namespace Keel_Main
{
    /// <summary>
    /// 本成员使用的地区块 ID 单点——与 <c>docs/data-blocks.md</c> 的登记条目一一对应。
    /// 块 ID 一旦登记永不重用；类型与长度一经登记不可改，要改就开新 ID。
    /// </summary>
    public static class KSM_Space_Blocks
    {
        /// <summary>
        /// 槽位标志块——下标即实体槽号，<c>0</c> 表示空槽、<c>1</c> 表示占用。
        /// </summary>
        public const int Slot_Flags = 2010;

        /// <summary>
        /// 槽位坐标块——每槽三个 long：X / Y / Z（千分位定点），实体槽号 × 3 即起始下标。
        /// </summary>
        public const int Slot_Pos = 2011;

        /// <summary>
        /// 槽位半径块——每槽一个 int（千分位定点）；创建时从模板拷入，此后是密集计算唯一读源。
        /// </summary>
        public const int Slot_Radius = 2012;

        /// <summary>
        /// 活跃实体计数块——单值，随创建 / 销毁增减，免全表扫。
        /// </summary>
        public const int Used_Count = 2013;

        /// <summary>
        /// 每槽的坐标分量个数——X / Y / Z。
        /// </summary>
        public const int Slot_Long_Count = 3;

        /// <summary>
        /// 槽容量——下标即实体槽号，故与实体服务的槽数（4096）齐平；超出即号越界，不是「满」。
        /// </summary>
        public const int Slot_Capacity = 4096;
    }
}
