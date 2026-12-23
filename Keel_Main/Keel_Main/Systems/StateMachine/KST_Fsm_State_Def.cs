using System;

namespace Keel_Main
{
    /// <summary>
    /// 状态定义——静态表的一行：状态号、诊断名、驻留超时帧数与超时去向。
    /// 装配期注入、只读、不进快照（静态层）。
    /// </summary>
    public readonly struct KST_Fsm_State_Def
    {
        /// <summary>
        /// 状态号——1 起；0 保留为无状态哨兵。
        /// </summary>
        public int State_Id
        {
            get;
        }

        /// <summary>
        /// 状态名——诊断用。
        /// </summary>
        public string Name
        {
            get;
        }

        /// <summary>
        /// 驻留超时帧数——0 表示不限。
        /// </summary>
        public int Duration_Frames
        {
            get;
        }

        /// <summary>
        /// 超时去向状态号——0 表示无超时去向。
        /// </summary>
        public int Timeout_State
        {
            get;
        }

        /// <summary>
        /// 构造状态定义。
        /// </summary>
        /// <param name="state_id">状态号；小于 1 即抛异常。</param>
        /// <param name="name">状态名；空即抛异常。</param>
        /// <param name="duration_frames">驻留超时帧数（0 = 不限）；负值即抛异常。</param>
        /// <param name="timeout_state">超时去向状态号（0 = 无）；负值即抛异常。</param>
        public KST_Fsm_State_Def(int state_id, string name, int duration_frames, int timeout_state)
        {
            if (state_id < 1)
            {
                throw new ArgumentOutOfRangeException("state_id", "状态号须 ≥ 1");
            }
            if (string.IsNullOrEmpty(name) == true)
            {
                throw new ArgumentNullException("name", "状态名不可为空");
            }
            if (duration_frames < 0)
            {
                throw new ArgumentOutOfRangeException("duration_frames", "驻留帧数不可为负");
            }
            if (timeout_state < 0)
            {
                throw new ArgumentOutOfRangeException("timeout_state", "超时去向不可为负");
            }
            State_Id = state_id;
            Name = name;
            Duration_Frames = duration_frames;
            Timeout_State = timeout_state;
        }
    }
}
