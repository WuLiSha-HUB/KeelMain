using System;
using System.Numerics;

namespace Keel_Main
{
    /// <summary>
    /// 3D 定点数学——唯一查表件 isqrt（常量表 + 定点线性插值）。
    /// 全域规范：几何一律笛卡尔向量法，不做运行时开方与三角函数（design-3d.md §三）。
    /// </summary>
    public static class K3D_Math
    {
        /// <summary>
        /// 查表条目数——覆盖归一化尾数 [1, 4) 的均匀采样。
        /// </summary>
        public const int Table_Size = 1024;

        /// <summary>
        /// 平方根查表——表项 = floor(sqrt(1 + 3·i/(N−1)) × 1000)（千分位）。
        /// </summary>
        private static readonly long[] _sqrt_table = Build_Table();

        /// <summary>
        /// 整数平方根——查表 + 定点线性插值；value ≤ 0 返回 0。
        /// </summary>
        /// <param name="value">被开方数（非负 long）。</param>
        /// <returns>sqrt(value) 的整数近似（向下截断）。</returns>
        public static long Isqrt(long value)
        {
            if (value <= 0)
            {
                return 0;
            }
            int bit = 63 - BitOperations.LeadingZeroCount((ulong)value);
            int e = bit - (bit & 1);
            int k = e / 2;
            long q_scaled;
            if (e >= 20)
            {
                q_scaled = value >> (e - 20);
            }
            else
            {
                q_scaled = value << (20 - e);
            }
            long denom = 3L << 20;
            long pos = q_scaled - (1L << 20);
            long idx = pos * (Table_Size - 1) / denom;
            long frac = pos * (Table_Size - 1) % denom;
            long base_val = _sqrt_table[idx];
            long delta = _sqrt_table[idx + 1] - base_val;
            long interp = base_val + delta * frac / denom;
            return (long)((Int128)interp * (1L << k) / 1000);
        }

        /// <summary>
        /// 构表——表项 = floor(sqrt((1 + 3·i/(N−1)) × 1e6))。
        /// </summary>
        /// <returns>查表数组。</returns>
        private static long[] Build_Table()
        {
            long[] table = new long[Table_Size];
            long denom = Table_Size - 1;
            for (int i = 0; i < Table_Size; i = i + 1)
            {
                long scaled = 1000000 + 3000000L * i / denom;
                table[i] = Int_Sqrt(scaled);
            }
            return table;
        }

        /// <summary>
        /// 构表用整数平方根——牛顿迭代，仅构表期调用（运行期走查表）。
        /// </summary>
        /// <param name="value">非负 long。</param>
        /// <returns>floor(sqrt(value))。</returns>
        private static long Int_Sqrt(long value)
        {
            if (value <= 0)
            {
                return 0;
            }
            long x = 1;
            while (x * x < value)
            {
                x = x * 2;
            }
            long y = (x + value / x) / 2;
            while (y < x)
            {
                x = y;
                y = (x + value / x) / 2;
            }
            return x;
        }
    }
}
