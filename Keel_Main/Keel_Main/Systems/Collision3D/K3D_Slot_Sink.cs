namespace Keel_Main
{
    /// <summary>
    /// 槽位接收方——装配层注入的事件回调面（同 Entity 监听先例的注入式回调）。
    /// 事件派发模块（KEV）实现本接口；未绑定接收方时带 Key 的触发一律出声，不静默丢弃。
    /// 回调载荷为通用事件结构 <see cref="KEV_Event"/>——胶囊槽号 / 形状在 3D 胶囊机制内部转换后不外传。
    /// </summary>
    public interface K3D_Slot_Sink
    {
        /// <summary>
        /// 事件回调——生成 / 销毁 / 碰撞槽位触发时同步调用。
        /// </summary>
        /// <param name="e">通用事件载荷（Key · 来源 / 目标实体 · 接触点 · 方向）。</param>
        void On_Slot(KEV_Event e);
    }
}
