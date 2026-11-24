namespace Keel_Tree
{
    /// <summary>
    /// modal 单元——独占执行（只跑栈顶）、受暂停影响、可堆叠（暂停界面 / 复选框 / 读档）。
    /// 被压住的 modal 停止 Tick 但仍在栈中；栈兼有保护下层的语义。
    /// </summary>
    public interface I_Modal_Unit : I_Tick_Unit
    {
        /// <summary>
        /// 每帧调用一次——在帧内 Exclusive 阶段、由内核线程执行（仅栈顶）。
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
