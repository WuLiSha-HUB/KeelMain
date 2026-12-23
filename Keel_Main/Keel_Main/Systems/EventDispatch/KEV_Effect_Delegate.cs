namespace Keel_Main
{
    /// <summary>
    /// 事件效果委托——按 Key 寻路命中后带槽位请求调用。
    /// 自定义委托而非 Action：与 <see cref="Unit_Command_Delegate"/> 同规，签名含槽位请求且不依赖泛型。
    /// </summary>
    /// <param name="request">槽位请求（槽位类别 · 组槽号 · 碰撞方组槽号 · Key）。</param>
    public delegate void KEV_Effect_Delegate(K3D_Slot_Request request);
}
