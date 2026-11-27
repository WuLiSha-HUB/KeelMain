namespace Keel_Console
{
    /// <summary>
    /// 单元行——Unit 面快照里的一个单元条目：类别 / 实例号 / 名字 / 类型序。
    /// </summary>
    internal struct KC_Unit_Row
    {
        /// <summary>
        /// 类别——state / modal / cats / dogs。
        /// </summary>
        public string Category;

        /// <summary>
        /// 单元实例号（内核全局单调，四类共序列）。
        /// </summary>
        public int Unit_Id;

        /// <summary>
        /// 单元名字（自报串，与画面帧段名同源）。
        /// </summary>
        public string Name;

        /// <summary>
        /// 类型内的实例序。
        /// </summary>
        public int Type_Id;
    }
}
