using System;

namespace Keel_Main
{
    /// <summary>
    /// 转移定义——静态表的一行：来源状态、事件键与去向状态。
    /// 装配期注入、只读、不进快照（静态层）。
    /// </summary>
    public readonly struct KST_Fsm_Edge_Def
    {
        /// <summary>
        /// 来源状态号——0 表示任意态（通配）。
        /// </summary>
        public int From_State
        {
            get;
        }

        /// <summary>
        /// 事件键——按 <c>StringComparison.Ordinal</c> 比较。
        /// </summary>
        public string Event_Key
        {
            get;
        }

        /// <summary>
        /// 去向状态号——1 起。
        /// </summary>
        public int To_State
        {
            get;
        }

        /// <summary>
        /// 构造转移定义。
        /// </summary>
        /// <param name="from_state">来源状态号（0 = 任意态）；负值即抛异常。</param>
        /// <param name="event_key">事件键；空即抛异常。</param>
        /// <param name="to_state">去向状态号；小于 1 即抛异常。</param>
        public KST_Fsm_Edge_Def(int from_state, string event_key, int to_state)
        {
            if (from_state < 0)
            {
                throw new ArgumentOutOfRangeException("from_state", "来源状态号不可为负");
            }
            if (string.IsNullOrEmpty(event_key) == true)
            {
                throw new ArgumentNullException("event_key", "事件键不可为空");
            }
            if (to_state < 1)
            {
                throw new ArgumentOutOfRangeException("to_state", "去向状态号须 ≥ 1");
            }
            From_State = from_state;
            Event_Key = event_key;
            To_State = to_state;
        }
    }
}
