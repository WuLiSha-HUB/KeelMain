namespace Keel_Tree
{
    /// <summary>
    /// 单元指令处理委托——内核按指令码找到单元后，带本帧入参与命中槽调用。
    /// 自定义委托而非 Action/Func：<see cref="Frame_Span"/> 是 readonly ref struct，不能作泛型实参。
    /// </summary>
    /// <param name="span">本帧入参。</param>
    /// <param name="slot">命中的指令槽。</param>
    public delegate void Unit_Command_Delegate(Frame_Span span, Frame_Slot slot);
}
