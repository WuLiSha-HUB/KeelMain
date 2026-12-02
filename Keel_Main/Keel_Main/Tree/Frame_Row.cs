namespace Keel_Main
{
    /// <summary>
    /// 单帧指令集——每帧一个纯值结构体，空帧写 default（Slot_Count = 0）。
    /// 不含帧号字段：帧号由内核游标唯一承载，避免第二真相。
    /// 组成两侧：事件槽区（离散指令，走 Op 派发）+ 轴槽区（每玩家 2 轴的连续输入，随帧直读）。
    /// </summary>
    public struct Frame_Row
    {
        /// <summary>
        /// 事件槽上限——超出 Slot_Count 的槽内容一律不读取。
        /// </summary>
        public const int Slot_Max = 8;

        /// <summary>
        /// 玩家上限——轴槽数 = 玩家数 × 2；扩玩家按同规范顺延轴槽长度。
        /// </summary>
        public const int Player_Max = 3;

        /// <summary>
        /// 轴槽数——玩家序号 × 2 即该玩家的首轴下标，次轴为下标 + 1。
        /// </summary>
        public const int Axis_Slot_Count = Player_Max * 2;

        /// <summary>
        /// 本帧有效事件槽数，取值 0..Slot_Max；有效槽之外的槽内容一律不读取。
        /// </summary>
        public int Slot_Count;

        /// <summary>
        /// 事件槽区——离散指令，按槽序 0..Slot_Count-1 派发；内核只认指令码，不认指令语义。
        /// </summary>
        public Slot_Array Slots;

        /// <summary>
        /// 轴槽区——每玩家 2 个轴值（千分位定点），玩家序号 × 2 定位；无输入写 0。
        /// </summary>
        public Axis_Array Axis;
    }
}
