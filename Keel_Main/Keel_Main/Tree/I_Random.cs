namespace Keel_Main
{
    /// <summary>
    /// 确定性随机源契约——种子驱动的伪随机序列，状态住在数据区，随整区打包搬移。
    /// 同一种子 + 同一取数序列 = 同一结果（硬确定性的随机源射程）。
    /// 内核不自造随机、不读时钟：种子由游戏层生成、记录、注入。
    /// </summary>
    public interface I_Random
    {
        /// <summary>
        /// 取一个 64 位随机值。
        /// </summary>
        /// <returns>随机值。</returns>
        long Next_Long();

        /// <summary>
        /// 取区间 [min, max) 内的随机整数。
        /// </summary>
        /// <param name="min">下界（含）。</param>
        /// <param name="max">上界（不含）；不大于 min 即抛异常。</param>
        /// <returns>随机整数。</returns>
        int Next_Int(int min, int max);
    }
}
