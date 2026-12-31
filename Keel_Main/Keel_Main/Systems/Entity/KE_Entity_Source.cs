namespace Keel_Main
{
    /// <summary>
    /// 实体服务的查询面——供通用系统反查实体，不经实体服务的实现类。
    /// 未命中一律返回 0 / 空串且不出声：查询命中空集是正常态。
    /// </summary>
    public interface KE_Entity_Source
    {
        /// <summary>
        /// 按实体槽号取单元实例号。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>单元实例号；未命中返回 0。</returns>
        int Get_Unit_Id(int entity_id);

        /// <summary>
        /// 按实体槽号取模板半径（千分位定点）。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>半径；未命中返回 0。</returns>
        long Get_Radius(int entity_id);

        /// <summary>
        /// 按实体槽号取模板通行能力（walk / fly）——通行能力是实体属性，不属于胶囊体。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>通行能力（walk / fly）；未命中返回空串。</returns>
        string Get_Pass_Level(int entity_id);
        /// <summary>
        /// 按实体槽号取实例朝向（千分位定点弧度制 · 0 = 正面朝 +X）——实体实例参数，3D 胶囊将来经归属实体读。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>朝向；未命中返回 0。</returns>
        int Get_Heading(int entity_id);

        /// <summary>
        /// 按实体槽号取该实体自己的 3D 胶囊组槽号（K174）。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>胶囊组槽号；未命中 / 未建返回 0。</returns>
        int Get_Collision_Slot(int entity_id);

        /// <summary>
        /// 该槽号当前是否有活跃实体。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>活跃返回 true。</returns>
        bool Has_Entity(int entity_id);
    }
}
