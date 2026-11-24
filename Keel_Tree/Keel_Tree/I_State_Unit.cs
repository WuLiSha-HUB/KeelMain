namespace Keel_Tree
{
    /// <summary>
    /// state 单元——独占执行、受暂停影响、单层不可堆叠（主菜单 / 主循环）。
    /// 与 modal 互斥：modal 栈非空时 state 不 Tick。实现自身无内部演进状态。
    /// </summary>
    public interface I_State_Unit : I_Tick_Unit
    {
        /// <summary>
        /// 每帧调用一次——在帧内 Exclusive 阶段、由内核线程执行（modal 栈为空时）。
        /// </summary>
        /// <param name="span">本帧入参：帧号 / 指令集 / 数据区入口。</param>
        void Tick(Frame_Span span);

        /// <summary>
        /// 一句话 + 最重要参数。
        /// </summary>
        /// <returns>规范化串（段落头 + 全角冒号条目）。</returns>
        string Get_Unit_Info();

        /// <summary>
        /// 外观层状态快照。
        /// </summary>
        /// <returns>规范化串（段落头 + 全角冒号条目）。</returns>
        string Get_View();
    }
}
