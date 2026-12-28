namespace Keel_Main
{
    /// <summary>
    /// 事件效果委托——按 Key 寻路命中后带通用事件载荷调用。
    /// 自定义委托而非 Action：与 <see cref="Unit_Command_Delegate"/> 同规，签名含事件载荷且不依赖泛型。
    /// </summary>
    /// <param name="e">通用事件载荷（Key · 来源 / 目标实体 · 接触点 · 方向）。</param>
    public delegate void KEV_Effect_Delegate(KEV_Event e);
}
