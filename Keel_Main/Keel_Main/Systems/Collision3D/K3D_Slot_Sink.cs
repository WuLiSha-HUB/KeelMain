namespace Keel_Main
{
    /// <summary>
    /// 槽位接收方——装配层注入的槽位请求回调面（同 Entity 监听先例的注入式回调）。
    /// 事件派发模块（KEV）后续实现本接口；未绑定接收方时带 Key 的触发一律出声，不静默丢弃。
    /// </summary>
    public interface K3D_Slot_Sink
    {
        /// <summary>
        /// 槽位请求回调——生成 / 销毁 / 碰撞槽位触发时同步调用。
        /// </summary>
        /// <param name="request">槽位请求（槽位类别 · 组槽号 · 碰撞方组槽号 · Key）。</param>
        void On_Slot(K3D_Slot_Request request);
    }
}
