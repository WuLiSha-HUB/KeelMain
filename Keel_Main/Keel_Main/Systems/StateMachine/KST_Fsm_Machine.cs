using System;

namespace Keel_Main
{
    /// <summary>
    /// 机器模板——静态表：机器键、初始态、状态定义集与转移定义集。
    /// 装配期注入、只读、不进快照（删掉它无法靠「快照 + 重算」还原，但它本身不是演进状态）。
    /// </summary>
    public sealed class KST_Fsm_Machine
    {
        /// <summary>
        /// 机器键——模板表内的唯一名（小写点分），创建状态机实体时按它查模板。
        /// </summary>
        public string Machine_Key
        {
            get;
        }

        /// <summary>
        /// 初始态状态号——新建状态机实体的起始状态。
        /// </summary>
        public int Init_State
        {
            get;
        }

        /// <summary>
        /// 状态定义集。
        /// </summary>
        public KST_Fsm_State_Def[] State_Defs
        {
            get;
        }

        /// <summary>
        /// 转移定义集。
        /// </summary>
        public KST_Fsm_Edge_Def[] Edge_Defs
        {
            get;
        }

        /// <summary>
        /// 构造机器模板。
        /// </summary>
        /// <param name="machine_key">机器键；空即抛异常。</param>
        /// <param name="init_state">初始态状态号；小于 1 即抛异常。</param>
        /// <param name="state_defs">状态定义集；null 即抛异常。</param>
        /// <param name="edge_defs">转移定义集；null 即抛异常。</param>
        public KST_Fsm_Machine(string machine_key, int init_state, KST_Fsm_State_Def[] state_defs, KST_Fsm_Edge_Def[] edge_defs)
        {
            if (string.IsNullOrEmpty(machine_key) == true)
            {
                throw new ArgumentNullException("machine_key", "机器键不可为空");
            }
            if (init_state < 1)
            {
                throw new ArgumentOutOfRangeException("init_state", "初始态状态号须 ≥ 1");
            }
            if (state_defs == null)
            {
                throw new ArgumentNullException("state_defs", "状态定义集不可为 null");
            }
            if (edge_defs == null)
            {
                throw new ArgumentNullException("edge_defs", "转移定义集不可为 null");
            }
            Machine_Key = machine_key;
            Init_State = init_state;
            State_Defs = state_defs;
            Edge_Defs = edge_defs;
        }
    }
}
