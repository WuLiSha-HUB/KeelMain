using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 角色状态机模板——3D ACT 测试态的角色最小状态机（机器键 tg.act.hero）。
    /// 六个状态：idle（静止等待）· idle_1 / idle_2 / idle_3（静止随机动作）· move · attack。
    /// 转移判据 = 事件 + 超时；播放态与攻击态靠 Duration 超时回 idle，其余由角色本体发事件。
    /// </summary>
    public static class TG_Act_Hero_Machine
    {
        /// <summary>
        /// 机器键——KST 机器模板注册名。
        /// </summary>
        public const string Machine_Key = "tg.act.hero";

        /// <summary>
        /// 状态号：静止等待。
        /// </summary>
        public const int State_Idle = 1;

        /// <summary>
        /// 状态号：静止随机动作 1。
        /// </summary>
        public const int State_Idle_1 = 2;

        /// <summary>
        /// 状态号：静止随机动作 2。
        /// </summary>
        public const int State_Idle_2 = 3;

        /// <summary>
        /// 状态号：静止随机动作 3。
        /// </summary>
        public const int State_Idle_3 = 4;

        /// <summary>
        /// 状态号：移动。
        /// </summary>
        public const int State_Move = 5;

        /// <summary>
        /// 状态号：攻击。
        /// </summary>
        public const int State_Attack = 6;

        /// <summary>
        /// 事件键：移动。
        /// </summary>
        public const string Event_Move = "move";

        /// <summary>
        /// 事件键：停止移动。
        /// </summary>
        public const string Event_Stop = "stop";

        /// <summary>
        /// 事件键：攻击。
        /// </summary>
        public const string Event_Attack = "attack";

        /// <summary>
        /// 事件键前缀：静止随机动作（后接 1 / 2 / 3）。
        /// </summary>
        public const string Event_Idle_Play_Prefix = "idle_play_";

        /// <summary>
        /// 静止等待帧数——超过 5 秒（5000 ms ÷ 16 ms = 312.5 → 313 帧）触发静止随机动作。
        /// </summary>
        public const int Idle_Wait_Frames = 313;

        /// <summary>
        /// 静止随机动作帧数（占位值）。
        /// </summary>
        public const int Idle_Play_Frames = 30;

        /// <summary>
        /// 攻击帧数——攻击胶囊摆动总帧数（与 TG_Act_Scene.Attack_Swing_Positions 同长：30 帧）。
        /// </summary>
        public const int Attack_Frames = 30;

        /// <summary>
        /// 状态号 → 状态名——模板与观测面共用的单点。
        /// </summary>
        /// <param name="state_id">状态号。</param>
        /// <returns>状态名；未知返回空串。</returns>
        public static string Get_State_Name(int state_id)
        {
            switch (state_id)
            {
                case State_Idle:
                    return "idle";
                case State_Idle_1:
                    return "idle_1";
                case State_Idle_2:
                    return "idle_2";
                case State_Idle_3:
                    return "idle_3";
                case State_Move:
                    return "move";
                case State_Attack:
                    return "attack";
            }
            return string.Empty;
        }

        /// <summary>
        /// 是否属于 idle 族（idle 与三个静止随机动作）。
        /// </summary>
        /// <param name="state_id">状态号。</param>
        /// <returns>属于 idle 族返回 true。</returns>
        public static bool Is_Idle_Family(int state_id)
        {
            return state_id >= State_Idle && state_id <= State_Idle_3;
        }

        /// <summary>
        /// 构造角色状态机模板——一台机器 · 六状态 · 十三条转移边。
        /// </summary>
        /// <returns>机器模板数组。</returns>
        public static KST_Fsm_Machine[] Build_Machines()
        {
            KST_Fsm_State_Def[] states = new KST_Fsm_State_Def[6];
            states[0] = new KST_Fsm_State_Def(State_Idle, Get_State_Name(State_Idle), 0, 0);
            states[1] = new KST_Fsm_State_Def(State_Idle_1, Get_State_Name(State_Idle_1), Idle_Play_Frames, State_Idle);
            states[2] = new KST_Fsm_State_Def(State_Idle_2, Get_State_Name(State_Idle_2), Idle_Play_Frames, State_Idle);
            states[3] = new KST_Fsm_State_Def(State_Idle_3, Get_State_Name(State_Idle_3), Idle_Play_Frames, State_Idle);
            states[4] = new KST_Fsm_State_Def(State_Move, Get_State_Name(State_Move), 0, 0);
            states[5] = new KST_Fsm_State_Def(State_Attack, Get_State_Name(State_Attack), Attack_Frames, State_Idle);
            KST_Fsm_Edge_Def[] edges = new KST_Fsm_Edge_Def[13];
            edges[0] = new KST_Fsm_Edge_Def(State_Idle, Event_Move, State_Move);
            edges[1] = new KST_Fsm_Edge_Def(State_Idle_1, Event_Move, State_Move);
            edges[2] = new KST_Fsm_Edge_Def(State_Idle_2, Event_Move, State_Move);
            edges[3] = new KST_Fsm_Edge_Def(State_Idle_3, Event_Move, State_Move);
            edges[4] = new KST_Fsm_Edge_Def(State_Move, Event_Stop, State_Idle);
            edges[5] = new KST_Fsm_Edge_Def(State_Idle, Event_Attack, State_Attack);
            edges[6] = new KST_Fsm_Edge_Def(State_Idle_1, Event_Attack, State_Attack);
            edges[7] = new KST_Fsm_Edge_Def(State_Idle_2, Event_Attack, State_Attack);
            edges[8] = new KST_Fsm_Edge_Def(State_Idle_3, Event_Attack, State_Attack);
            edges[9] = new KST_Fsm_Edge_Def(State_Move, Event_Attack, State_Attack);
            edges[10] = new KST_Fsm_Edge_Def(State_Idle, Event_Idle_Play_Prefix + "1", State_Idle_1);
            edges[11] = new KST_Fsm_Edge_Def(State_Idle, Event_Idle_Play_Prefix + "2", State_Idle_2);
            edges[12] = new KST_Fsm_Edge_Def(State_Idle, Event_Idle_Play_Prefix + "3", State_Idle_3);
            KST_Fsm_Machine[] machines = new KST_Fsm_Machine[1];
            machines[0] = new KST_Fsm_Machine(Machine_Key, State_Idle, states, edges);
            return machines;
        }
    }
}
