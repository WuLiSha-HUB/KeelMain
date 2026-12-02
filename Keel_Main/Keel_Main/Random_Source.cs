using System;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 确定性随机源实现——对象无状态，算法状态住在数据区块里（Kernel_Block_Ids.Random_State）。
    /// 算法 splitmix64：单 long 状态、纯整数、跨平台一致（无浮点、无平台差异）。
    /// 同种子 + 同取数序列 = 同结果；状态随整区打包搬移，复原后序列自该状态接续。
    /// </summary>
    internal sealed class Random_Source : I_Random
    {
        /// <summary>
        /// 状态推进增量（splitmix64 的黄金比例常量）。
        /// </summary>
        private const long Gamma = unchecked((long)0x9E3779B97F4A7C15UL);

        /// <summary>
        /// 混洗常量一。
        /// </summary>
        private const long Mix_A = unchecked((long)0xBF58476D1CE4E5B9UL);

        /// <summary>
        /// 混洗常量二。
        /// </summary>
        private const long Mix_B = unchecked((long)0x94D049BB133111EBUL);

        /// <summary>
        /// 种子哈希初值（FNV-1a 64）。
        /// </summary>
        private const ulong Hash_Basis = 0xCBF29CE484222325UL;

        /// <summary>
        /// 种子哈希质数（FNV-1a 64）。
        /// </summary>
        private const ulong Hash_Prime = 0x100000001B3UL;

        /// <summary>
        /// 数据区——状态块住在这里。
        /// </summary>
        private readonly I_Data_Space _data;

        /// <summary>
        /// 构造随机源。
        /// </summary>
        /// <param name="data">数据区——状态块已由内核注册。</param>
        public Random_Source(I_Data_Space data)
        {
            _data = data;
        }

        /// <summary>
        /// 把种子文本派生成状态初值——FNV-1a 64，跨平台逐位一致。
        /// </summary>
        /// <param name="seed">种子文本。</param>
        /// <returns>状态初值。</returns>
        public static long Seed_To_State(string seed)
        {
            ulong hash = Hash_Basis;
            for (int i = 0; i < seed.Length; i = i + 1)
            {
                hash = hash ^ seed[i];
                hash = hash * Hash_Prime;
            }
            return unchecked((long)hash);
        }

        /// <summary>
        /// 取一个 64 位随机值——推进状态块并混洗。
        /// </summary>
        /// <returns>随机值。</returns>
        public long Next_Long()
        {
            Span<long> state = _data.Get_Long(Kernel_Block_Ids.Random_State);
            long next = state[0] + Gamma;
            state[0] = next;
            long z = next;
            z = (z ^ (z >> 30)) * Mix_A;
            z = (z ^ (z >> 27)) * Mix_B;
            return z ^ (z >> 31);
        }

        /// <summary>
        /// 取区间 [min, max) 内的随机整数。
        /// </summary>
        /// <param name="min">下界（含）。</param>
        /// <param name="max">上界（不含）；不大于 min 即抛异常。</param>
        /// <returns>随机整数。</returns>
        public int Next_Int(int min, int max)
        {
            if (max <= min)
            {
                throw new ArgumentOutOfRangeException("max", "上界必须大于下界");
            }
            long span = (long)max - (long)min;
            long value = Next_Long() & 0x7FFFFFFFFFFFFFFFL;
            long offset = value % span;
            return (int)(min + (int)offset);
        }
    }
}
