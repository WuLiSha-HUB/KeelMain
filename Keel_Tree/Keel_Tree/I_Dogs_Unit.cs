namespace Keel_Tree
{
    /// <summary>
    /// dogs 单元——并行执行、受暂停影响、不可堆叠（可被暂停的游戏内系统：战斗）。
    /// 实现自身无内部演进状态，所有有价值数据住在数据区，按 Key + 下标直取。
    /// </summary>
    public interface I_Dogs_Unit : I_Tick_Unit
    {
        /// <summary>
        /// 每帧调用一次——在帧内 Dogs 阶段、由内核线程执行；modal 栈非空时整类跳过。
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
