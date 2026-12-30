using System;
using System.Collections.Generic;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 角色本体——3D ACT 测试态的玩家角色（Dogs 单元 · 键 tg.dogs.hero）。
    /// 认领 3D ACT 五条指令（8–12）：攻击开始 → 状态机 attack 事件；其余四条本轮无对应状态 → 出声。
    /// Tick 读轴数据与驻留帧 → 发 move / stop / idle_play_N 事件。
    /// </summary>
    public sealed class TG_Dogs_Hero : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.hero";

        /// <summary>
        /// 内核入口——只为出声（日志出口在 I_Core.Log）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 响应的指令码——3D ACT 五条（8–12）。
        /// </summary>
        private readonly int[] _codes;

        /// <summary>
        /// 与指令码一一对应的处理委托。
        /// </summary>
        private readonly Unit_Command_Delegate[] _handlers;

        /// <summary>
        /// 状态机服务——装配层注入（跨模块连接走装配层）。
        /// </summary>
        private KST_Fsm_Service? _fsm;

        /// <summary>
        /// 角色状态机槽号——装配层注入。
        /// </summary>
        private int _slot;

        /// <summary>
        /// 构造角色本体并登记五条指令码。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public TG_Dogs_Hero(I_Core core)
        {
            _core = core;
            _codes = new int[5];
            _codes[0] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Attack_Start;
            _codes[1] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Attack_End;
            _codes[2] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Guard_Start;
            _codes[3] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Guard_End;
            _codes[4] = (TG_Data_Ids.System_TG_Demo << 16) | TG_Data_Ids.Cmd_Lock_Target;
            _handlers = new Unit_Command_Delegate[5];
            _handlers[0] = Handle_Attack_Start;
            _handlers[1] = Handle_Attack_End;
            _handlers[2] = Handle_Guard_Start;
            _handlers[3] = Handle_Guard_End;
            _handlers[4] = Handle_Lock_Target;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public override string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "dogs.hero";
            }
        }

        /// <summary>
        /// 绑定状态机服务与角色槽号——装配层在建好状态机后调用。
        /// </summary>
        /// <param name="fsm">状态机服务。</param>
        /// <param name="slot">角色状态机槽号（须 ≥ 1）。</param>
        public void Bind_Fsm(KST_Fsm_Service fsm, int slot)
        {
            if (fsm == null)
            {
                throw new ArgumentNullException("fsm", "状态机服务不可为 null");
            }
            if (slot < 1)
            {
                throw new ArgumentOutOfRangeException("slot", "角色状态机槽号须 ≥ 1");
            }
            _fsm = fsm;
            _slot = slot;
        }

        /// <summary>
        /// 声明的指令码清单。
        /// </summary>
        /// <returns>五条指令码。</returns>
        public override IReadOnlyList<int> Get_Command_Codes()
        {
            return _codes;
        }

        /// <summary>
        /// 取指定指令码的处理委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        public override Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            for (int i = 0; i < _codes.Length; i = i + 1)
            {
                if (_codes[i] == op)
                {
                    return _handlers[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 每帧动作——读状态机状态与轴数据：idle 族遇移动 → move 事件；move 遇停 → stop 事件；
        /// idle 驻留超过 5 秒 → 随机一个 idle_play_N 事件。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_fsm == null)
            {
                return;
            }
            Span<int> hit_stop = span.Data.Get_Int(TG_Data_Ids.Block_Act_Hit_Stop);
            if (hit_stop[0] > 0)
            {
                hit_stop[0] = hit_stop[0] - 1;
                return;
            }
            Frame_Row row = span.Row;
            int axis_x = row.Axis[0];
            int axis_y = row.Axis[1];
            bool moving = axis_x != 0 || axis_y != 0;
            if (moving == true)
            {
                Move_Hero(axis_x, axis_y);
            }
            else
            {
                Stop_Hero();
            }
            Follow_Attack_Capsule(span);
            int state = _fsm.Get_State(_slot);
            if (state == TG_Act_Hero_Machine.State_Attack)
            {
                Ensure_Attack_Capsule(span);
            }
            else
            {
                Span<int> attack_slot = span.Data.Get_Int(TG_Data_Ids.Block_Act_Attack_Slot);
                attack_slot[0] = 0;
            }
            if (TG_Act_Hero_Machine.Is_Idle_Family(state) == true)
            {
                if (moving == true)
                {
                    _fsm.Send_Event(_slot, TG_Act_Hero_Machine.Event_Move);
                    return;
                }
                if (state == TG_Act_Hero_Machine.State_Idle && _fsm.Get_State_Frame(_slot) >= TG_Act_Hero_Machine.Idle_Wait_Frames)
                {
                    int index = span.Random.Next_Int(1, 4);
                    _fsm.Send_Event(_slot, TG_Act_Hero_Machine.Event_Idle_Play_Prefix + index.ToString());
                }
                return;
            }
            if (state == TG_Act_Hero_Machine.State_Move && moving == false)
            {
                _fsm.Send_Event(_slot, TG_Act_Hero_Machine.Event_Stop);
            }
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#dogs.hero\nRole:3D ACT 角色\n";
        }

        /// <summary>
        /// 画面片段——报当前状态名、驻留帧数（由状态机读得）与世界位置（位置X / 位置Y / 位置Z）。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            if (_fsm == null)
            {
                return "#dogs.hero\n状态:未绑定\n驻留帧数:0\n";
            }
            int state = _fsm.Get_State(_slot);
            long px = 0;
            long py = 0;
            long pz = 0;
            if (_collision != null)
            {
                K3D_Point origin = _collision.Get_Group_Origin(_hero_group);
                px = origin.X;
                py = origin.Y;
                pz = origin.Z;
            }
            return "#dogs.hero\n状态:" + TG_Act_Hero_Machine.Get_State_Name(state)
                + "\n驻留帧数:" + _fsm.Get_State_Frame(_slot).ToString()
                + "\n位置X:" + px.ToString()
                + "\n位置Y:" + py.ToString()
                + "\n位置Z:" + pz.ToString() + "\n";
        }

        /// <summary>
        /// 攻击开始——发状态机 attack 事件。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Attack_Start(Frame_Span span, Frame_Slot slot)
        {
            if (_fsm == null)
            {
                Write_Log("攻击开始被拒 ｜ 原因=状态机未绑定");
                return;
            }
            _fsm.Send_Event(_slot, TG_Act_Hero_Machine.Event_Attack);
        }

        /// <summary>
        /// 攻击结束——本轮状态机无对应转移：默认不变化，不出声。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Attack_End(Frame_Span span, Frame_Slot slot)
        {
        }

        /// <summary>
        /// 防御开始——本轮状态机无对应转移：默认不变化，不出声。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Guard_Start(Frame_Span span, Frame_Slot slot)
        {
        }

        /// <summary>
        /// 防御结束——本轮状态机无对应转移：默认不变化，不出声。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Guard_End(Frame_Span span, Frame_Slot slot)
        {
        }

        /// <summary>
        /// 锁定目标——本轮状态机无对应转移：默认不变化，不出声。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中槽。</param>
        private void Handle_Lock_Target(Frame_Span span, Frame_Slot slot)
        {
        }

        /// <summary>
        /// 写一条日志——出声经 I_Core.Log。
        /// </summary>
        /// <param name="context">日志内容。</param>
        private void Write_Log(string context)
        {
            _core.Log.Log_Write(Log_Levels.Log_Level_Warn, "dogs.hero", context);
        }
        /// <summary>
        /// 3D 判定组服务——装配层注入（攻击胶囊创建用；跨模块连接走装配层）。
        /// </summary>
        private K3D_Group_Unit? _collision;

        /// <summary>
        /// 角色胶囊的组槽号——装配层注入（位移时更新世界原点用）。
        /// </summary>
        private int _hero_group;

        /// <summary>
        /// 绑定 3D 判定组服务与角色胶囊组槽号——装配层在建好 3D 判定后调用。
        /// </summary>
        /// <param name="collision">3D 判定组服务；null 即抛异常。</param>
        /// <param name="hero_group">角色胶囊组槽号（须 ≥ 1）。</param>
        public void Bind_Collision(K3D_Group_Unit collision, int hero_group)
        {
            if (collision == null)
            {
                throw new ArgumentNullException("collision", "3D 判定组服务不可为 null");
            }
            if (hero_group < 1)
            {
                throw new ArgumentOutOfRangeException("hero_group", "角色胶囊组槽号须 ≥ 1");
            }
            _collision = collision;
            _hero_group = hero_group;
        }

        /// <summary>角色位移——轴输入归一成方向，写一个前瞻路径点（当前原点 + 方向 × Path_Lookahead）；
        /// 推进由 3D 判定组的位移贴地 / 能量池完成（角色本体不直接改位置）。</summary>
        /// <param name="axis_x">X 轴输入（千分位定点）。</param>
        /// <param name="axis_y">Y 轴输入（千分位定点）。</param>
        private void Move_Hero(int axis_x, int axis_y)
        {
            if (_collision == null)
            {
                return;
            }
            long length = K3D_Math.Isqrt((long)((Int128)axis_x * axis_x + (Int128)axis_y * axis_y));
            if (length <= 0)
            {
                return;
            }
            K3D_Point origin = _collision.Get_Group_Origin(_hero_group);
            K3D_Point[] points = new K3D_Point[1];
            points[0] = new K3D_Point(
                origin.X + (long)axis_x * TG_Act_Scene.Path_Lookahead / length,
                origin.Y + (long)axis_y * TG_Act_Scene.Path_Lookahead / length,
                origin.Z);
            _collision.Set_Group_Path(_hero_group, points, 1, false);
        }

        /// <summary>松轴——把路径点收回到当前原点：下一帧到达判据即消费（剩余点数归零 → 无输入 → 摩擦减速）。</summary>
        private void Stop_Hero()
        {
            if (_collision == null)
            {
                return;
            }
            if (_collision.Get_Group_Path_Count(_hero_group) <= 0)
            {
                return;
            }
            K3D_Point[] points = new K3D_Point[1];
            points[0] = _collision.Get_Group_Origin(_hero_group);
            _collision.Set_Group_Path(_hero_group, points, 1, false);
        }

        /// <summary>攻击胶囊跟随——攻击胶囊槽位有效且未销毁时，其世界原点跟到角色胶囊的世界原点。</summary>
        /// <param name="span">本帧入参（读攻击胶囊槽号块）。</param>
        private void Follow_Attack_Capsule(Frame_Span span)
        {
            if (_collision == null)
            {
                return;
            }
            Span<int> attack_slot = span.Data.Get_Int(TG_Data_Ids.Block_Act_Attack_Slot);
            if (attack_slot[0] == 0 || _collision.Has_Group(attack_slot[0]) == false)
            {
                return;
            }
            K3D_Point origin = _collision.Get_Group_Origin(_hero_group);
            _collision.Set_Group_Origin(attack_slot[0], origin.X, origin.Y, origin.Z);
        }
        /// <summary>确保本次攻击有攻击胶囊——攻击态首帧建一次（块内槽号记位）；已有槽号即不重入（胶囊碰撞自毁后槽号保留到离开攻击态——同一次攻击只出一次胶囊）。
        /// 建组失败出声并保持槽号 0（下一帧重试）。</summary>
        /// <param name="span">本帧入参（写数据区用）。</param>
        private void Ensure_Attack_Capsule(Frame_Span span)
        {
            Span<int> attack_slot = span.Data.Get_Int(TG_Data_Ids.Block_Act_Attack_Slot);
            if (attack_slot[0] != 0)
            {
                return;
            }
            if (_collision == null)
            {
                Write_Log("攻击胶囊未建 ｜ 原因=3D 判定服务未绑定");
                return;
            }
            int slot = 0;
            K3D_Create_Result result = _collision.Create_Group(TG_Act_Scene.Pack_Key, TG_Act_Scene.Group_Attack, 0, Unit_ID, "", "", "", out slot);
            if (result != K3D_Create_Result.Create_OK)
            {
                Write_Log("攻击胶囊创建被拒 ｜ 结果=" + result.ToString());
                return;
            }
            attack_slot[0] = slot;
            K3D_Point origin = _collision.Get_Group_Origin(_hero_group);
            _collision.Set_Group_Origin(slot, origin.X, origin.Y, origin.Z);
        }
    }
}
