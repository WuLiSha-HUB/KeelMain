namespace Keel_SpaceMap
{
    /// <summary>
    /// 落位结果——分配时的落位判定取值。
    /// </summary>
    public enum KSM_Spawn_Result
    {
        /// <summary>
        /// 输入位置直接可用——静态可站且无动态重叠。
        /// </summary>
        Spawn_OK,

        /// <summary>
        /// 输入位置不可用，已移到最近的可站位置。
        /// </summary>
        Spawn_Adjusted,

        /// <summary>
        /// 全图没有既静态可站又无重叠的位置，已退让为最近的可站位置（可能与前一个实体重叠）。
        /// </summary>
        Spawn_Overlapped,

        /// <summary>
        /// 全图没有可站位置，已按兜底规则落在原点（0, 0, 0）。
        /// </summary>
        Spawn_Fallback
    }
}
