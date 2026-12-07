namespace Keel_Main
{
    /// <summary>
    /// 通用系统对实体的接收面——实体服务在创建 / 销毁时同步通知，系统据此登记与注销自己的索引。
    /// 通知发生在实体服务的调用栈内（不排队到帧末）：销毁通知早于清槽，系统仍可取到该实体的键与半径。
    /// </summary>
    public interface KE_Entity_Listener
    {
        /// <summary>
        /// 实体已创建——槽位与单元实例号均已就位。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="unit_id">单元实例号。</param>
        void On_Created(int entity_id, int unit_id);

        /// <summary>
        /// 实体即将销毁——槽位尚未清空，可读该实体的键与半径。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        void On_Destroyed(int entity_id);
    }
}
