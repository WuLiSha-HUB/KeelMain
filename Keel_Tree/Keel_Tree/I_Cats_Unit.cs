namespace Keel_Tree
{
    /// <summary>
    /// cats 单元——并行执行、不受暂停影响、不可堆叠（全局系统：横幅 / 音效 / 网络心跳）。
    /// 实现自身无内部演进状态，所有有价值数据住在数据区，按 Key + 下标直取。
    /// </summary>
    public interface I_Cats_Unit : I_Tick_Unit
    {
        /// <summary>
        /// 每帧调用一次——在帧内 Cats 阶段、由内核线程执行。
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
