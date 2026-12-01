namespace Keel_Tree
{
    /// <summary>
    /// 单元构造配方——会话注册表里登记的类型 → 实例工厂。
    /// 只收内核入口：结构依赖（`I_Core` / `I_Data_Space`）与编译期常量由实现自取。
    /// 用自定义委托而非 `Func&lt;&gt;`——与 Unit_Command_Delegate 同法，保持树面自洽。
    /// </summary>
    /// <param name="core">内核入口。</param>
    /// <returns>新实例。</returns>
    public delegate I_Tick_Unit Unit_Factory(I_Core core);
}
