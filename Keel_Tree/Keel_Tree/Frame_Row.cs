namespace Keel_Tree
{
    /// <summary>
    /// 单帧指令集——每帧一个纯值结构体，空帧写 default（Slot_Count = 0）。
    /// 不含帧号字段：帧号由内核游标唯一承载，避免第二真相。
    /// </summary>
    public struct Frame_Row
    {
        /// <summary>
        /// 本帧有效槽数，取值 0..3；有效槽之外的槽内容一律不读取。
        /// </summary>
        public int Slot_Count;

        /// <summary>
        /// 第 0 号槽。
        /// </summary>
        public Frame_Slot Slot_0;

        /// <summary>
        /// 第 1 号槽。
        /// </summary>
        public Frame_Slot Slot_1;

        /// <summary>
        /// 第 2 号槽。
        /// </summary>
        public Frame_Slot Slot_2;
    }
}
