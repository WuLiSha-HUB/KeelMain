namespace Keel_Main
{
    /// <summary>
    /// 本成员使用的数据区块 ID 单点——与 <c>docs/data-blocks.md</c> 的登记条目一一对应。
    /// 块 ID 一旦登记永不重用；类型与长度一经登记不可改，要改就开新 ID。
    /// </summary>
    public static class KE_Entity_Blocks
    {
        /// <summary>
        /// 槽位单元块——每槽一个单元实例号，0 表示空槽。
        /// </summary>
        public const int Slot_Unit_Id = 3000;

        /// <summary>
        /// 槽位模板块——每槽一个模板序号（模板表下标 + 1），0 表示无。
        /// </summary>
        public const int Slot_Key_Index = 3001;

        /// <summary>
        /// 槽位标志块——bit0 活跃。
        /// </summary>
        public const int Slot_Flags = 3002;

        /// <summary>
        /// 槽位朝向块——int 4096，千分位定点弧度制（0 = 正面朝 +X · 与 I_Deco_Set.Yaw 同形）；实体实例参数，本轮预留不消费。
        /// </summary>
        public const int Slot_Heading = 3005;

        /// <summary>
        /// 槽位胶囊槽号块——int 4096，该实体自己的 3D 胶囊组槽号（0 = 未建 · K174 · 注入动量寻路用）。
        /// </summary>
        public const int Slot_Collision = 3006;

        /// <summary>
        /// 槽上限——本成员定长池的容量，满则拒绝分配（扩容须开新块 ID）。
        /// </summary>
        public const int Entity_Slot_Max = 4096;
    }
}
