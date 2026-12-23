using System;

namespace Keel_Main
{
    /// <summary>
    /// 胶囊关系定义——组类型形状集内的一行：把哪两号球连成胶囊（几何由两端点派生，不存方位角）。
    /// </summary>
    public readonly struct K3D_Capsule_Def
    {
        /// <summary>
        /// 端点球号 A（组类型球集内局部索引，0 起）。
        /// </summary>
        public int Ball_A
        {
            get;
        }

        /// <summary>
        /// 端点球号 B（组类型球集内局部索引，0 起）。
        /// </summary>
        public int Ball_B
        {
            get;
        }

        /// <summary>
        /// 构造胶囊关系定义。
        /// </summary>
        /// <param name="ball_a">端点球号 A（须 ≥ 0，范围由组类型构造校验）。</param>
        /// <param name="ball_b">端点球号 B（须 ≥ 0，范围由组类型构造校验）。</param>
        public K3D_Capsule_Def(int ball_a, int ball_b)
        {
            if (ball_a < 0)
            {
                throw new ArgumentOutOfRangeException("ball_a", "端点球号不可为负");
            }
            if (ball_b < 0)
            {
                throw new ArgumentOutOfRangeException("ball_b", "端点球号不可为负");
            }
            Ball_A = ball_a;
            Ball_B = ball_b;
        }
    }
}
