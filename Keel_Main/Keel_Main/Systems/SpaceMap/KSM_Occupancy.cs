namespace Keel_Main
{
    /// <summary>
    /// 动态占位查询——落位与移动解析需要知道「这个圆形区域是否与已放置实体重叠」。
    /// 由实体槽池实现；纯算法层只依赖这个窄接口，不认识数据区。
    /// </summary>
    public interface KSM_Occupancy
    {
        /// <summary>
        /// 给定圆形区域是否与已放置实体重叠。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="exclude_entity_id">需要排除的实体槽号（移动解析时排除自身）；0 表示不排除。</param>
        /// <returns>重叠返回 true。</returns>
        bool Overlaps(KSM_Point center, long radius, int exclude_entity_id);
    }
}
