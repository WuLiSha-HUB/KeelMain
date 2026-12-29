using System;

namespace Keel_Main
{
    /// <summary>
    /// 航点缓冲区——调用方持有、寻路结果写入其中（不每次分配）；容量固定 3 点（对上 3 点路径块）。
    /// 航点不含起点，末点 = 终点（或吸附终点）。
    /// </summary>
    public sealed class KSM_Path_Buffer
    {
        /// <summary>
        /// 容量——最多容纳的航点数（对上 3 点路径块）。
        /// </summary>
        public const int Capacity = 3;

        /// <summary>
        /// 航点数组——下标 0 起，仅前 Count 个有效。
        /// </summary>
        private readonly KSM_Point[] _points;

        /// <summary>
        /// 当前航点数。
        /// </summary>
        private int _count;

        /// <summary>
        /// 建一个空缓冲区（容量 3 点）。
        /// </summary>
        public KSM_Path_Buffer()
        {
            _points = new KSM_Point[Capacity];
        }

        /// <summary>
        /// 当前航点数（0..Capacity）。
        /// </summary>
        /// <returns>航点数。</returns>
        public int Get_Count()
        {
            return _count;
        }

        /// <summary>
        /// 取第 index 个航点（0 起）。
        /// </summary>
        /// <param name="index">航点下标。</param>
        /// <returns>航点。</returns>
        public KSM_Point Get_Point(int index)
        {
            if (index < 0 || index >= _count)
            {
                throw new ArgumentOutOfRangeException("index", "航点下标越界 ｜ index=" + index.ToString());
            }
            return _points[index];
        }

        /// <summary>
        /// 清空航点——寻路入口先调。
        /// </summary>
        internal void Clear()
        {
            _count = 0;
        }

        /// <summary>
        /// 追加一个航点——满则拒绝（调用方负责先判容量）。
        /// </summary>
        /// <param name="point">航点。</param>
        /// <returns>追加成功返回 true。</returns>
        internal bool Add(KSM_Point point)
        {
            if (_count >= Capacity)
            {
                return false;
            }
            _points[_count] = point;
            _count = _count + 1;
            return true;
        }
    }
}
