using System;
using System.Collections.Generic;
using System.Text;

namespace Keel_Main
{
    /// <summary>
    /// 3D 判定组服务——组类型（静态形状集 + 逐帧轨迹）的槽位池与组 × 组 窄相位碰撞结算。
    /// 运行态全住数据区块（4000–4013）；类字段只放静态包表与注入依赖。
    /// 每帧 Tick：用当前帧游标做窄相位判定（槽号升序双循环）→ 结算一次记入组对台账 →
    /// 触发双方碰撞槽位 → 碰撞即毁的组销毁 → 推进帧游标 / 一次性播完销毁；槽位请求经注入接收方同步回调。
    /// </summary>
    public sealed class K3D_Group_Unit : I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "collision.group";

        /// <summary>
        /// 包表——装配期注入、只读；静态配置不是演进状态，不进块。
        /// </summary>
        private readonly K3D_Pack[] _packs;

        /// <summary>
        /// 数据区入口——注入依赖（结构引用，非演进状态），首帧 Tick 或装配期显式绑定。
        /// </summary>
        private I_Data_Space? _data;

        /// <summary>
        /// 内核入口——只为出声（日志出口在 <c>I_Core.Log</c>）。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 槽位接收方——装配层注入；未绑定时带 Key 的槽位触发一律出声，不静默丢弃。
        /// </summary>
        private K3D_Slot_Sink? _sink;

        /// <summary>
        /// 地图只读面——地面高度 / 坡度来源（贴地判定 · 坡面重力 · 行走阻力）；null = 无地图（不做地面判定）。
        /// </summary>
        private I_Map? _map;

        /// <summary>
        /// 地图数据包装——墙截断用（Resolve_Move 的入参形态）；Bind_Map 时与 _map 同建。
        /// </summary>
        private KSM_Map_Data? _map_data;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造 3D 判定组服务——装配期校验包表（包键唯一、元素非空），非法即抛异常拒装。
        /// </summary>
        /// <param name="packs">包表；null 或含 null 元素即抛异常。</param>
        public K3D_Group_Unit(K3D_Pack[] packs)
        {
            if (packs == null)
            {
                throw new ArgumentNullException("packs", "包表不可为 null");
            }
            for (int i = 0; i < packs.Length; i = i + 1)
            {
                if (packs[i] == null)
                {
                    throw new ArgumentException("包不可为 null ｜ index=" + i.ToString(), "packs");
                }
                for (int j = 0; j < i; j = j + 1)
                {
                    if (string.Equals(packs[j].Pack_Key, packs[i].Pack_Key, StringComparison.Ordinal) == true)
                    {
                        throw new ArgumentException("包键重复 ｜ key=" + packs[i].Pack_Key, "packs");
                    }
                }
            }
            _packs = packs;
        }

        /// <summary>
        /// 本成员的块规格——装配层照此建块（内核不认识成员，块由装配侧开辟）。
        /// </summary>
        /// <returns>块规格数组。</returns>
        public static K3D_Block_Spec[] Get_Block_Spec()
        {
            K3D_Block_Spec[] specs = new K3D_Block_Spec[24];
            specs[0] = new K3D_Block_Spec(K3D_Blocks.Slot_Flags, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位标志（bit0 = 活跃）");
            specs[1] = new K3D_Block_Spec(K3D_Blocks.Slot_Pack, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位包序号（下标 + 1）");
            specs[2] = new K3D_Block_Spec(K3D_Blocks.Slot_Type, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位组类型序号（包内下标 + 1）");
            specs[3] = new K3D_Block_Spec(K3D_Blocks.Slot_Frame, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位当前帧游标");
            specs[4] = new K3D_Block_Spec(K3D_Blocks.Slot_Camp, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位阵营");
            specs[5] = new K3D_Block_Spec(K3D_Blocks.Slot_Owner, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位归属实体（Entity_ID，0 = 无）");
            specs[6] = new K3D_Block_Spec(K3D_Blocks.Slot_Origin, true, false, K3D_Blocks.Slot_Capacity * 3, "3D 判定组槽位世界原点（千分位定点 X / Y / Z）");
            specs[7] = new K3D_Block_Spec(K3D_Blocks.Slot_Key_Born, false, true, K3D_Blocks.Slot_Capacity, "3D 判定组槽位生成时槽位 Key");
            specs[8] = new K3D_Block_Spec(K3D_Blocks.Slot_Key_Dead, false, true, K3D_Blocks.Slot_Capacity, "3D 判定组槽位销毁时槽位 Key");
            specs[9] = new K3D_Block_Spec(K3D_Blocks.Slot_Key_Hit, false, true, K3D_Blocks.Slot_Capacity, "3D 判定组槽位碰撞时槽位 Key");
            specs[10] = new K3D_Block_Spec(K3D_Blocks.Used_Count, false, false, 1, "3D 判定组活跃槽计数");
            specs[11] = new K3D_Block_Spec(K3D_Blocks.Pair_A, false, false, K3D_Blocks.Pair_Capacity, "3D 判定已结算组对甲槽号");
            specs[12] = new K3D_Block_Spec(K3D_Blocks.Pair_B, false, false, K3D_Blocks.Pair_Capacity, "3D 判定已结算组对乙槽号");
            specs[13] = new K3D_Block_Spec(K3D_Blocks.Pair_Count, false, false, 1, "3D 判定已结算组对计数");
            specs[14] = new K3D_Block_Spec(K3D_Blocks.Velocity_X, true, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位速度 X（千分位定点）");
            specs[15] = new K3D_Block_Spec(K3D_Blocks.Velocity_Y, true, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位速度 Y（千分位定点）");
            specs[16] = new K3D_Block_Spec(K3D_Blocks.Velocity_Z, true, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位速度 Z（千分位定点）");
            specs[17] = new K3D_Block_Spec(K3D_Blocks.Slot_Move_Dir_X, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位移动方向 X（千分位定点 · 模 1000）");
            specs[18] = new K3D_Block_Spec(K3D_Blocks.Slot_Move_Dir_Y, false, false, K3D_Blocks.Slot_Capacity, "3D 判定组槽位移动方向 Y（千分位定点 · 模 1000）");
            specs[19] = new K3D_Block_Spec(K3D_Blocks.Inject_Slot, false, false, K3D_Blocks.Inject_Capacity, "3D 判定注入缓冲目标槽号");
            specs[20] = new K3D_Block_Spec(K3D_Blocks.Inject_J_X, true, false, K3D_Blocks.Inject_Capacity, "3D 判定注入缓冲动量矢量 X（千分位定点）");
            specs[21] = new K3D_Block_Spec(K3D_Blocks.Inject_J_Y, true, false, K3D_Blocks.Inject_Capacity, "3D 判定注入缓冲动量矢量 Y（千分位定点）");
            specs[22] = new K3D_Block_Spec(K3D_Blocks.Inject_J_Z, true, false, K3D_Blocks.Inject_Capacity, "3D 判定注入缓冲动量矢量 Z（千分位定点）");
            specs[23] = new K3D_Block_Spec(K3D_Blocks.Inject_Count, false, false, 1, "3D 判定注入缓冲计数");
            return specs;
        }

        /// <summary>
        /// 绑定数据区入口——装配层在块开辟后调用；Tick 首帧也会兜底绑定。
        /// </summary>
        /// <param name="data">数据区入口；null 即抛异常。</param>
        public void Bind_Data(I_Data_Space data)
        {
            if (data == null)
            {
                throw new ArgumentNullException("data", "数据区入口不可为 null");
            }
            _data = data;
        }

        /// <summary>
        /// 绑定内核入口——装配层在双方创建后调用；日志出声经 <c>I_Core.Log</c>。
        /// </summary>
        /// <param name="core">内核入口；null 即抛异常。</param>
        public void Bind_Core(I_Core core)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            _core = core;
        }

        /// <summary>
        /// 绑定槽位接收方——装配层在事件派发模块就位后调用；未绑定则带 Key 的触发一律出声。
        /// </summary>
        /// <param name="sink">槽位接收方；null 即抛异常。</param>
        public void Bind_Sink(K3D_Slot_Sink sink)
        {
            if (sink == null)
            {
                throw new ArgumentNullException("sink", "槽位接收方不可为 null");
            }
            _sink = sink;
        }

        /// <summary>
        /// 绑定地图只读面——装配层装配期注入；进程级共享只读，不是演进状态（不进块）。
        /// 同时建墙截断用的地图数据包装（KSM_Map_Data）。
        /// </summary>
        /// <param name="map">地图只读面；null 即抛异常。</param>
        public void Bind_Map(I_Map map)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图只读面不可为 null");
            }
            _map = map;
            _map_data = new KSM_Map_Data(map);
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "K3D_Group_Unit";
            }
        }

        /// <summary>
        /// 实例号——创建后不变。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——创建后不变。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径调用；重复写入即拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0 || _type_id != 0)
            {
                return;
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本单元响应的指令码清单——3D 判定组服务不接受指令，全部动作走公开方法。
        /// </summary>
        /// <returns>空清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——3D 判定组服务无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>每帧 Tick——位移贴地与速度变化（Advance_Motion · 含墙截断）→ 费米 × 费米接触收集与解算（每帧 · 不入台账 · 不发事件）→ 玻色事件对收集（事件台账 gate · 64 预算）→ 统一发碰撞时槽位（槽号升序 + 槽内 Key Ordinal 升序）→ 碰撞即毁处置 → 帧游标推进 / 到期销毁。事件对一次存在期只结算一次（记入事件台账 · 可由 Clear_Pair_Records 清除）；槽位请求在统一发事件点同步回调接收方。</summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            if (_data == null)
            {
                _data = span.Data;
            }
            I_Data_Space data = _data;
            Slot_Spans spans = Read_Spans(data);
            Span<int> active = stackalloc int[K3D_Blocks.Slot_Capacity];
            int active_count = Build_Active_List(spans, active);
            Advance_Motion(spans, active, active_count);

            // [1] 费米 × 费米——每帧不可重叠解算（不入台账 · 不发事件）
            Span<K3D_Contact> fermi_contacts = stackalloc K3D_Contact[K3D_Blocks.Fermi_Pair_Capacity];
            int fermi_count = 0;
            Collect_Fermi_Contacts(spans, active, active_count, fermi_contacts, ref fermi_count);
            Fix_Position(spans, fermi_contacts, fermi_count);
            Exchange_Momentum(spans, fermi_contacts, fermi_count);

            // [2] 玻色 × 费米 / 玻色 × 玻色——事件对（事件台账 gate · 64 预算）
            Span<K3D_Contact> contacts = stackalloc K3D_Contact[K3D_Blocks.Pair_Capacity];
            int contact_count = 0;
            Collect_Event_Contacts(spans, active, active_count, contacts, ref contact_count);

            // [3] 统一发碰撞时槽位
            Raise_Hit_Events(spans, contacts, contact_count);

            // [4] 注入动量落盘——缓冲块逐条写速度修正（K174）
            Flush_Inject(spans);

            // [5] 碰撞即毁处置——事件后按接触对序销毁（已销毁者跳过）
            for (int k = 0; k < contact_count; k = k + 1)
            {
                K3D_Contact contact = contacts[k];
                int ia = contact.Slot_A - 1;
                if ((spans.Flags[ia] & 1) != 0)
                {
                    K3D_Group_Type? type_a = Find_Slot_Type(ia, spans);
                    if (type_a != null && type_a.Collide_Destroy == true)
                    {
                        Clear_Slot(ia, spans);
                    }
                }
                int ib = contact.Slot_B - 1;
                if ((spans.Flags[ib] & 1) != 0)
                {
                    K3D_Group_Type? type_b = Find_Slot_Type(ib, spans);
                    if (type_b != null && type_b.Collide_Destroy == true)
                    {
                        Clear_Slot(ib, spans);
                    }
                }
            }

            // [6] 帧推进——到期销毁（按活跃表 · 已销毁者跳过）
            for (int k = 0; k < active_count; k = k + 1)
            {
                int i = active[k];
                if ((spans.Flags[i] & 1) == 0)
                {
                    continue;
                }
                K3D_Group_Type? type = Find_Slot_Type(i, spans);
                if (type == null)
                {
                    continue;
                }
                int next = spans.Slot_Frames[i] + 1;
                if (next < type.Frame_Count)
                {
                    spans.Slot_Frames[i] = next;
                    continue;
                }
                if (type.Loop == true)
                {
                    spans.Slot_Frames[i] = 0;
                    continue;
                }
                Clear_Slot(i, spans);
            }
        }

        /// <summary>
        /// 注入动量落盘（帧内 [4] · K174）——缓冲块逐条：空槽 / Mass ≤ 0 跳过 → Δv = J × 1000 / Mass → 写速度块 → 夹 Max_Move_Speed；
        /// 同槽多条按追加序逐条累加；处理完计数清零。直接速度修正：不走静止门槛 / 摩擦 / 方向试探。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        private void Flush_Inject(Slot_Spans spans)
        {
            int count = spans.Inject_Count[0];
            if (count <= 0)
            {
                return;
            }
            for (int k = 0; k < count; k = k + 1)
            {
                int slot = spans.Inject_Slot[k];
                if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
                {
                    continue;
                }
                int i = slot - 1;
                if ((spans.Flags[i] & 1) == 0)
                {
                    continue;
                }
                K3D_Group_Type? type = Find_Slot_Type(i, spans);
                if (type == null || type.Mass <= 0)
                {
                    continue;
                }
                Int128 vx = (Int128)spans.Velocity_X[i] + (Int128)spans.Inject_J_X[k] * 1000 / type.Mass;
                Int128 vy = (Int128)spans.Velocity_Y[i] + (Int128)spans.Inject_J_Y[k] * 1000 / type.Mass;
                Int128 vz = (Int128)spans.Velocity_Z[i] + (Int128)spans.Inject_J_Z[k] * 1000 / type.Mass;
                long speed = K3D_Math.Isqrt((long)(vx * vx + vy * vy + vz * vz));
                if (speed > K3D_Move_Constants.Max_Move_Speed)
                {
                    vx = vx * K3D_Move_Constants.Max_Move_Speed / speed;
                    vy = vy * K3D_Move_Constants.Max_Move_Speed / speed;
                    vz = vz * K3D_Move_Constants.Max_Move_Speed / speed;
                }
                spans.Velocity_X[i] = (long)vx;
                spans.Velocity_Y[i] = (long)vy;
                spans.Velocity_Z[i] = (long)vz;
            }
            spans.Inject_Count[0] = 0;
        }

        /// <summary>
        /// 动量推进（帧内 0：位移 + 贴地 → 帧内 1：速度变化）——只对质量 &gt; 0 的活跃槽生效。
        /// 贴地：速度 0 走静止分支（力域门槛：最大出力 + 坡面重力切向 vs 最大静摩擦 → 瞬时初速）；
        /// 速度 &gt; 0 走矢量步（v' = v + (a_in + a_t + a_f) × 16 / 1000——模与方向同源）。
        /// 位移用本帧开始的速度；速度改动下一帧生效（一帧延迟）。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="active">活跃槽下标表（升序 · 每帧建一次）。</param>
        /// <param name="active_count">活跃槽数。</param>
        private void Advance_Motion(Slot_Spans spans, ReadOnlySpan<int> active, int active_count)
        {
            if (_map == null)
            {
                return;
            }
            // [0] 位移 + 贴地（先位移后算力 · 落点取样）
            for (int k = 0; k < active_count; k = k + 1)
            {
                int i = active[k];
                K3D_Group_Type? type = Find_Slot_Type(i, spans);
                if (type == null || type.Mass <= 0)
                {
                    continue;
                }
                long vx = spans.Velocity_X[i];
                long vy = spans.Velocity_Y[i];
                long vz = spans.Velocity_Z[i];
                long px = spans.Origins[i * 3];
                long py = spans.Origins[i * 3 + 1];
                long pz = spans.Origins[i * 3 + 2];
                long dx = (long)((Int128)vx * 16 / 1000);
                long dy = (long)((Int128)vy * 16 / 1000);
                long dz = (long)((Int128)vz * 16 / 1000);
                long ox = px + dx;
                long oy = py + dy;
                long oz = pz + dz;
                if (_map_data != null)
                {
                    long adx = 0;
                    long ady = 0;
                    KSM_Grid_Query.Resolve_Move(_map_data, new KSM_Point(px, py, pz), dx, dy, type.Ball_Radii[0], Resolve_Allowed(spans, i), out adx, out ady);
                    ox = px + adx;
                    oy = py + ady;
                    if (adx != dx)
                    {
                        spans.Velocity_X[i] = 0;
                    }
                    if (ady != dy)
                    {
                        spans.Velocity_Y[i] = 0;
                    }
                }
                if (_map != null)
                {
                    long gz = _map.Get_Ground_Z(ox, oy);
                    long bottom_offset = Get_Bottom_Offset(type, spans.Slot_Frames[i]);
                    if (oz + bottom_offset <= gz + K3D_Move_Constants.Ground_Touch_Tolerance)
                    {
                        oz = gz - bottom_offset;
                    }
                }
                spans.Origins[i * 3] = ox;
                spans.Origins[i * 3 + 1] = oy;
                spans.Origins[i * 3 + 2] = oz;
            }

            // [1] 速度变化（静止门槛 / 矢量步）
            for (int k = 0; k < active_count; k = k + 1)
            {
                int i = active[k];
                K3D_Group_Type? type = Find_Slot_Type(i, spans);
                if (type == null || type.Mass <= 0)
                {
                    continue;
                }
                long ox = spans.Origins[i * 3];
                long oy = spans.Origins[i * 3 + 1];
                long oz = spans.Origins[i * 3 + 2];
                long vx = spans.Velocity_X[i];
                long vy = spans.Velocity_Y[i];
                long vz = spans.Velocity_Z[i];
                bool grounded = false;
                if (_map != null)
                {
                    long gz = _map.Get_Ground_Z(ox, oy);
                    long bottom_offset = Get_Bottom_Offset(type, spans.Slot_Frames[i]);
                    grounded = oz + bottom_offset <= gz + K3D_Move_Constants.Ground_Touch_Tolerance;
                }
                if (grounded == false)
                {
                    vz = vz + (long)((Int128)(-K3D_Move_Constants.Gravity) * 16 / 1000);
                }
                else
                {
                    I_Map map = _map!;
                    long gx = 0;
                    long gy = 0;
                    map.Get_Ground_Slope(ox, oy, out gx, out gy);
                    Int128 n2 = (Int128)gx * gx + (Int128)gy * gy + (Int128)1000 * 1000;
                    Int128 ndot = (Int128)(-K3D_Move_Constants.Gravity) * 1000;
                    Int128 at_x = 0 - ndot * (-gx) / n2;
                    Int128 at_y = 0 - ndot * (-gy) / n2;
                    Int128 at_z = -K3D_Move_Constants.Gravity - ndot * 1000 / n2;
                    long nmag = K3D_Math.Isqrt((long)n2);
                    long a_normal_mag = (long)(ndot < 0 ? -ndot : ndot) / nmag;
                    Int128 speed_sq = (Int128)vx * vx + (Int128)vy * vy + (Int128)vz * vz;
                    long speed = K3D_Math.Isqrt((long)speed_sq);
                    long a_in_x = 0;
                    long a_in_y = 0;
                    Apply_Move_Input(spans, i, type, out a_in_x, out a_in_y);
                    if (speed == 0)
                    {
                        // 静止分支：力域门槛——最大出力 + 坡面重力切向 vs 最大静摩擦
                        Int128 mu_s_num = (Int128)type.Friction_Mu * K3D_Move_Constants.Static_Mu_Ratio;
                        Int128 f_static = mu_s_num * type.Mass * a_normal_mag / 1000000000;
                        Int128 ft_x = (Int128)type.Mass * at_x / 1000;
                        Int128 ft_y = (Int128)type.Mass * at_y / 1000;
                        Int128 ft_z = (Int128)type.Mass * at_z / 1000;
                        if (a_in_x != 0 || a_in_y != 0)
                        {
                            Int128 dot = (Int128)a_in_x * (-gx) + (Int128)a_in_y * (-gy);
                            Int128 u_x = (Int128)a_in_x - dot * (-gx) / n2;
                            Int128 u_y = (Int128)a_in_y - dot * (-gy) / n2;
                            Int128 u_z = 0 - dot * 1000 / n2;
                            long u_mag = K3D_Math.Isqrt((long)(u_x * u_x + u_y * u_y + u_z * u_z));
                            if (u_mag > 0)
                            {
                                ft_x = ft_x + (Int128)type.Max_Force * u_x / u_mag;
                                ft_y = ft_y + (Int128)type.Max_Force * u_y / u_mag;
                                ft_z = ft_z + (Int128)type.Max_Force * u_z / u_mag;
                            }
                        }
                        long ft_sq = (long)(ft_x * ft_x + ft_y * ft_y + ft_z * ft_z);
                        long ft_mag = K3D_Math.Isqrt(ft_sq);
                        if (ft_mag > 0 && (Int128)ft_mag > f_static)
                        {
                            Int128 f_net = (Int128)ft_mag - f_static;
                            long dv = (long)(f_net * 16 / type.Mass);
                            if (dv > K3D_Move_Constants.Max_Move_Speed)
                            {
                                dv = K3D_Move_Constants.Max_Move_Speed;
                            }
                            if (dv < K3D_Move_Constants.Min_Move_Speed)
                            {
                                vx = 0;
                                vy = 0;
                                vz = 0;
                            }
                            else
                            {
                                vx = (long)(ft_x * dv / ft_mag);
                                vy = (long)(ft_y * dv / ft_mag);
                                vz = (long)(ft_z * dv / ft_mag);
                            }
                        }
                        else
                        {
                            vx = 0;
                            vy = 0;
                            vz = 0;
                        }
                    }
                    else
                    {
                        // 运动分支：矢量步——v' = v + (a_in + a_t + a_f) × 16 / 1000（模与方向同源）
                        long f_mag = (long)((Int128)type.Friction_Mu * a_normal_mag / 1000);
                        Int128 ax = at_x;
                        Int128 ay = at_y;
                        Int128 az = at_z;
                        if (a_in_x != 0 || a_in_y != 0)
                        {
                            Int128 a_max = (Int128)type.Max_Force * 1000 / type.Mass;
                            if (a_max > 0)
                            {
                                Int128 a_power = (Int128)type.Power * 1000 / ((Int128)type.Mass * speed);
                                Int128 a_in_mag = a_max;
                                if (a_power < a_in_mag)
                                {
                                    a_in_mag = a_power;
                                }
                                if (a_in_mag > 0)
                                {
                                    ax = ax + (Int128)a_in_x * a_in_mag / a_max;
                                    ay = ay + (Int128)a_in_y * a_in_mag / a_max;
                                }
                            }
                        }
                        if (f_mag > 0)
                        {
                            ax = ax - (Int128)f_mag * vx / speed;
                            ay = ay - (Int128)f_mag * vy / speed;
                            az = az - (Int128)f_mag * vz / speed;
                        }
                        if (ax != 0 || ay != 0 || az != 0)
                        {
                            Int128 nx = (Int128)vx + ax * 16 / 1000;
                            Int128 ny = (Int128)vy + ay * 16 / 1000;
                            Int128 nz = (Int128)vz + az * 16 / 1000;
                            long n_speed = K3D_Math.Isqrt((long)(nx * nx + ny * ny + nz * nz));
                            if (n_speed < K3D_Move_Constants.Min_Move_Speed)
                            {
                                vx = 0;
                                vy = 0;
                                vz = 0;
                            }
                            else if (n_speed > K3D_Move_Constants.Max_Move_Speed)
                            {
                                vx = (long)(nx * K3D_Move_Constants.Max_Move_Speed / n_speed);
                                vy = (long)(ny * K3D_Move_Constants.Max_Move_Speed / n_speed);
                                vz = (long)(nz * K3D_Move_Constants.Max_Move_Speed / n_speed);
                            }
                            else
                            {
                                vx = (long)nx;
                                vy = (long)ny;
                                vz = (long)nz;
                            }
                        }
                    }
                }
                spans.Velocity_X[i] = vx;
                spans.Velocity_Y[i] = vy;
                spans.Velocity_Z[i] = vz;
            }
        }
        /// <summary>
        /// 移动输入 a_in——读方向块（外部给定的单位方向矢量 · 模 1000）：a_in = 方向 × a_max（Max_Force × 1000 / Mass）；
        /// 方向块 (0, 0) = 无输入；无驱动类型（Power / Max_Force ≤ 0）不给输入。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="index">槽下标（0 起）。</param>
        /// <param name="type">组类型。</param>
        /// <param name="a_x">加速度增量 X（出参 · 千分位定点/秒²）。</param>
        /// <param name="a_y">加速度增量 Y（出参）。</param>
        private void Apply_Move_Input(
            Slot_Spans spans,
            int index,
            K3D_Group_Type type,
            out long a_x,
            out long a_y)
        {
            a_x = 0;
            a_y = 0;
            long dir_x = spans.Move_Dir_X[index];
            long dir_y = spans.Move_Dir_Y[index];
            if (dir_x == 0 && dir_y == 0)
            {
                return;
            }
            if (type.Power <= 0 || type.Max_Force <= 0)
            {
                return;
            }
            long a_max = (long)((Int128)type.Max_Force * 1000 / type.Mass);
            if (a_max <= 0)
            {
                return;
            }
            a_x = (long)((Int128)a_max * dir_x / 1000);
            a_y = (long)((Int128)a_max * dir_y / 1000);
        }

        /// <summary>
        /// 取组在指定帧的底部偏移——各球「局部 Z − 球半径」的最小值。
        /// </summary>
        /// <param name="type">组类型。</param>
        /// <param name="frame">帧游标。</param>
        /// <returns>底部相对组原点的高度偏移（千分位定点）。</returns>
        private static long Get_Bottom_Offset(K3D_Group_Type type, int frame)
        {
            long min = long.MaxValue;
            for (int b = 0; b < type.Ball_Count; b = b + 1)
            {
                int pos = (frame * type.Ball_Count + b) * 3;
                long z = type.Ball_Local_Positions[pos + 2] - type.Ball_Radii[b];
                if (z < min)
                {
                    min = z;
                }
            }
            return min == long.MaxValue ? 0 : min;
        }

        /// <summary>
        /// 单元信息串——3D 判定组服务不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——每帧输出全部活跃组的世界几何（组 / 球 / 胶囊），供外观层只做重绘。
        /// 组号升序；球坐标为世界坐标（局部 + 组世界原点）。
        /// </summary>
        /// <returns>View 串（#collision.group + 组数 + 组 / 球 / 胶囊 重复键行）。</returns>
        public string Get_View()
        {
            if (_data == null)
            {
                return "#collision.group\n组数:0\n";
            }
            Slot_Spans spans = Read_Spans(_data);
            StringBuilder builder = new StringBuilder();
            builder.Append("#collision.group\n");
            builder.Append("组数:").Append(spans.Used[0].ToString()).Append('\n');
            for (int i = 0; i < K3D_Blocks.Slot_Capacity; i = i + 1)
            {
                if ((spans.Flags[i] & 1) == 0)
                {
                    continue;
                }
                K3D_Group_Type? type = Find_Slot_Type(i, spans);
                if (type == null)
                {
                    continue;
                }
                int slot = i + 1;
                int frame = spans.Slot_Frames[i];
                long ox = spans.Origins[i * 3];
                long oy = spans.Origins[i * 3 + 1];
                long oz = spans.Origins[i * 3 + 2];
                builder.Append("组:").Append(slot.ToString())
                    .Append('|').Append(type.Group_Key)
                    .Append('|').Append(type.Kind)
                    .Append('|').Append(frame.ToString())
                    .Append('|').Append(type.Ball_Count.ToString())
                    .Append('|').Append(type.Capsules.Length.ToString())
                    .Append('\n');
                for (int b = 0; b < type.Ball_Count; b = b + 1)
                {
                    K3D_Ball ball = Get_World_Ball(type, frame, b, ox, oy, oz);
                    builder.Append("球:").Append(slot.ToString())
                        .Append('|').Append(b.ToString())
                        .Append('|').Append(ball.Center.X.ToString())
                        .Append('|').Append(ball.Center.Y.ToString())
                        .Append('|').Append(ball.Center.Z.ToString())
                        .Append('|').Append(ball.Radius.ToString())
                        .Append('\n');
                }
                for (int c = 0; c < type.Capsules.Length; c = c + 1)
                {
                    builder.Append("胶囊:").Append(slot.ToString())
                        .Append('|').Append(type.Capsules[c].Ball_A.ToString())
                        .Append('|').Append(type.Capsules[c].Ball_B.ToString())
                        .Append('\n');
                }
            }
            return builder.ToString();
        }

        /// <summary>
        /// 创建组实体——查包键 / 组键 → 取最小空闲槽 → 写槽（含三槽位 Key 与阵营 / 归属实体）→ 同步触发生成时槽位。
        /// </summary>
        /// <param name="pack_key">包键。</param>
        /// <param name="group_key">组键（包内唯一）。</param>
        /// <param name="camp">阵营（运行时隶属，不参与过滤）。</param>
        /// <param name="owner">归属实体 Entity_ID（0 = 无）。</param>
        /// <param name="key_born">生成时槽位 Key（空 = 不响应）。</param>
        /// <param name="key_dead">销毁时槽位 Key（空 = 不响应）。</param>
        /// <param name="key_hit">碰撞时槽位 Key（空 = 不响应）。</param>
        /// <param name="slot">新槽号；失败为 0。</param>
        /// <returns>创建结果。</returns>
        public K3D_Create_Result Create_Group(
            string pack_key,
            string group_key,
            int camp,
            int owner,
            string key_born,
            string key_dead,
            string key_hit,
            out int slot)
        {
            slot = 0;
            if (string.IsNullOrEmpty(pack_key) == true)
            {
                throw new ArgumentNullException("pack_key", "包键不可为空");
            }
            if (string.IsNullOrEmpty(group_key) == true)
            {
                throw new ArgumentNullException("group_key", "组键不可为空");
            }
            if (key_born == null)
            {
                key_born = string.Empty;
            }
            if (key_dead == null)
            {
                key_dead = string.Empty;
            }
            if (key_hit == null)
            {
                key_hit = string.Empty;
            }
            I_Data_Space data = Require_Data();
            int pack_index = Find_Pack(pack_key);
            if (pack_index < 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "创建被拒 ｜ 原因=包键未登记 ｜ pack=" + pack_key + " ｜ group=" + group_key);
                return K3D_Create_Result.Create_Pack_Not_Found;
            }
            int type_index = Find_Group_Type_Index(_packs[pack_index], group_key);
            if (type_index < 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "创建被拒 ｜ 原因=组键未登记 ｜ pack=" + pack_key + " ｜ group=" + group_key);
                return K3D_Create_Result.Create_Group_Not_Found;
            }
            K3D_Group_Type create_type = _packs[pack_index].Group_Types[type_index];
            if (create_type.Volume_Collide == true && key_hit.Length > 0)
            {
                Write_Log(
                    Log_Levels.Log_Level_Warn,
                    "碰撞时槽位被忽略 ｜ 原因=费米胶囊不发事件 ｜ pack=" + pack_key + " ｜ group=" + group_key + " ｜ key=" + key_hit);
                key_hit = string.Empty;
            }
            Slot_Spans spans = Read_Spans(data);
            int index = Find_Free_Slot(spans.Flags);
            if (index < 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "创建被拒 ｜ 原因=槽池已满 ｜ pack=" + pack_key + " ｜ group=" + group_key);
                return K3D_Create_Result.Create_Slot_Full;
            }
            spans.Flags[index] = 1;
            spans.Slot_Packs[index] = pack_index + 1;
            spans.Slot_Types[index] = type_index + 1;
            spans.Slot_Frames[index] = 0;
            spans.Slot_Camps[index] = camp;
            spans.Slot_Owners[index] = owner;
            spans.Origins[index * 3] = 0;
            spans.Origins[index * 3 + 1] = 0;
            spans.Origins[index * 3 + 2] = 0;
            spans.Velocity_X[index] = 0;
            spans.Velocity_Y[index] = 0;
            spans.Velocity_Z[index] = 0;
            spans.Move_Dir_X[index] = 0;
            spans.Move_Dir_Y[index] = 0;
            spans.Keys_Born[index] = key_born;
            spans.Keys_Dead[index] = key_dead;
            spans.Keys_Hit[index] = key_hit;
            spans.Used[0] = spans.Used[0] + 1;
            slot = index + 1;
            Trigger_Slot(spans, slot, K3D_Slot_Kind.Born, 0, key_born, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            return K3D_Create_Result.Create_OK;
        }

        /// <summary>
        /// 销毁组实体——空槽 / 越界报未找到；命中即同步触发销毁时槽位、清槽并压缩组对台账。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <returns>销毁结果。</returns>
        public K3D_Destroy_Result Destroy_Group(int slot)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return K3D_Destroy_Result.Destroy_Not_Found;
            }
            I_Data_Space data = Require_Data();
            Slot_Spans spans = Read_Spans(data);
            int index = slot - 1;
            if ((spans.Flags[index] & 1) == 0)
            {
                return K3D_Destroy_Result.Destroy_Not_Found;
            }
            Clear_Slot(index, spans);
            return K3D_Destroy_Result.Destroy_OK;
        }

        /// <summary>
        /// 写组世界原点——局部 → 世界的平移量（千分位定点）；空槽即出声并返回 false。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <param name="x">世界原点 X（千分位定点）。</param>
        /// <param name="y">世界原点 Y（千分位定点）。</param>
        /// <param name="z">世界原点 Z（千分位定点）。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Group_Origin(int slot, long x, long y, long z)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            int index = slot - 1;
            if ((flags[index] & 1) == 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "写世界原点被拒 ｜ 原因=槽位为空 ｜ slot=" + slot.ToString());
                return false;
            }
            Span<long> origins = data.Get_Long(K3D_Blocks.Slot_Origin);
            origins[index * 3] = x;
            origins[index * 3 + 1] = y;
            origins[index * 3 + 2] = z;
            return true;
        }
        /// <summary>
        /// 写组移动方向——写方向块（单位方向矢量 · 模 1000 · 千分位定点）；(0, 0) = 无输入；不动速度块。
        /// 方向由外部搬运（轴输入 / 路径点折算等），本模块只消费方向；空槽即出声并返回 false。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <param name="dir_x">方向 X（千分位定点 · 模 1000）。</param>
        /// <param name="dir_y">方向 Y（千分位定点 · 模 1000）。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Group_Move_Dir(int slot, int dir_x, int dir_y)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            int index = slot - 1;
            if ((flags[index] & 1) == 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "写移动方向被拒 ｜ 原因=槽位为空 ｜ slot=" + slot.ToString());
                return false;
            }
            data.Get_Int(K3D_Blocks.Slot_Move_Dir_X)[index] = dir_x;
            data.Get_Int(K3D_Blocks.Slot_Move_Dir_Y)[index] = dir_y;
            return true;
        }

        /// <summary>
        /// 追加一条注入动量到缓冲块（K174）——槽号 + 动量矢量按追加序入块，[4] 阶段逐条落盘为速度修正。
        /// 槽号越界 / 空槽 / 缓冲满（256）→ 出声并返回 false；入口只由 KE_Entity_Service.Inject_Momentum 调。
        /// </summary>
        /// <param name="slot">目标组槽号（1 起）。</param>
        /// <param name="jx">动量矢量 X（千分位定点）。</param>
        /// <param name="jy">动量矢量 Y（千分位定点）。</param>
        /// <param name="jz">动量矢量 Z（千分位定点）。</param>
        /// <returns>入块成功返回 true。</returns>
        public bool Append_Inject(int slot, long jx, long jy, long jz)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "注入动量被拒 ｜ 原因=槽号越界 ｜ slot=" + slot.ToString());
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            int index = slot - 1;
            if ((flags[index] & 1) == 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "注入动量被拒 ｜ 原因=槽位为空 ｜ slot=" + slot.ToString());
                return false;
            }
            Span<int> count = data.Get_Int(K3D_Blocks.Inject_Count);
            if (count[0] >= K3D_Blocks.Inject_Capacity)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "注入动量被拒 ｜ 原因=缓冲已满 ｜ 容量=" + K3D_Blocks.Inject_Capacity.ToString());
                return false;
            }
            int k = count[0];
            data.Get_Int(K3D_Blocks.Inject_Slot)[k] = slot;
            data.Get_Long(K3D_Blocks.Inject_J_X)[k] = jx;
            data.Get_Long(K3D_Blocks.Inject_J_Y)[k] = jy;
            data.Get_Long(K3D_Blocks.Inject_J_Z)[k] = jz;
            count[0] = k + 1;
            return true;
        }

        /// <summary>
        /// 该槽号当前是否有活跃组实体。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <returns>活跃返回 true。</returns>
        public bool Has_Group(int slot)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            return (flags[slot - 1] & 1) != 0;
        }

        /// <summary>
        /// 当前活跃组实体数。
        /// </summary>
        /// <returns>活跃数。</returns>
        public int Get_Group_Count()
        {
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> used = data.Get_Int_Read(K3D_Blocks.Used_Count);
            return used[0];
        }

        /// <summary>
        /// 读组实体的当前帧游标——越界或空槽返回 0。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <returns>当前帧游标；空槽返回 0。</returns>
        public int Get_Group_Frame(int slot)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            int index = slot - 1;
            if ((flags[index] & 1) == 0)
            {
                return 0;
            }
            ReadOnlySpan<int> frames = data.Get_Int_Read(K3D_Blocks.Slot_Frame);
            return frames[index];
        }

        /// <summary>
        /// 读组实体世界原点——越界或空槽返回零坐标。
        /// </summary>
        /// <param name="slot">组槽号。</param>
        /// <returns>世界原点；空槽返回零坐标。</returns>
        public K3D_Point Get_Group_Origin(int slot)
        {
            if (slot < 1 || slot > K3D_Blocks.Slot_Capacity)
            {
                return new K3D_Point(0, 0, 0);
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(K3D_Blocks.Slot_Flags);
            int index = slot - 1;
            if ((flags[index] & 1) == 0)
            {
                return new K3D_Point(0, 0, 0);
            }
            ReadOnlySpan<long> origins = data.Get_Long_Read(K3D_Blocks.Slot_Origin);
            return new K3D_Point(origins[index * 3], origins[index * 3 + 1], origins[index * 3 + 2]);
        }
        /// <summary>
        /// 清除某组槽涉及的已结算组对台账条目（对称：对方槽一并清）——清除后该槽对可再次结算。
        /// </summary>
        /// <param name="slot">组槽号（1 起）。</param>
        /// <returns>清除的条目数；槽号越界为 0（出声）。</returns>
        public int Clear_Pair_Records(int slot)
        {
            int index = slot - 1;
            if (index < 0 || index >= K3D_Blocks.Slot_Capacity)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "组对台账清除被拒 ｜ 原因=槽号越界 ｜ slot=" + slot.ToString());
                return 0;
            }
            Slot_Spans spans = Read_Spans(Require_Data());
            int before = spans.Pair_Count[0];
            Remove_Pairs_With(spans.Pair_A, spans.Pair_B, spans.Pair_Count, slot);
            return before - spans.Pair_Count[0];
        }

        /// <summary>
        /// 写一条日志——内核入口未绑定时无处可写，静默丢弃（功能不受影响，装配期已强制绑定）。
        /// </summary>
        /// <param name="level">日志等级。</param>
        /// <param name="context">日志内容。</param>
        private void Write_Log(int level, string context)
        {
            if (_core == null)
            {
                return;
            }
            _core.Log.Log_Write(level, "collision.group", context);
        }

        /// <summary>
        /// 取数据区入口——未绑定时视为编码错误，直接抛异常。
        /// </summary>
        /// <returns>数据区入口。</returns>
        private I_Data_Space Require_Data()
        {
            if (_data == null)
            {
                throw new InvalidOperationException("3D 判定组服务尚未绑定数据区 ｜ 装配层须在建块后调用 Bind_Data，或等首帧 Tick");
            }
            return _data;
        }

        /// <summary>
        /// 一次取齐全部块视图——每帧每块只取一次（Tick 与公开写面共用）。
        /// </summary>
        /// <param name="data">数据区入口。</param>
        /// <returns>块视图集。</returns>
        private static Slot_Spans Read_Spans(I_Data_Space data)
        {
            Slot_Spans spans = new Slot_Spans();
            spans.Flags = data.Get_Int(K3D_Blocks.Slot_Flags);
            spans.Slot_Packs = data.Get_Int(K3D_Blocks.Slot_Pack);
            spans.Slot_Types = data.Get_Int(K3D_Blocks.Slot_Type);
            spans.Slot_Frames = data.Get_Int(K3D_Blocks.Slot_Frame);
            spans.Slot_Camps = data.Get_Int(K3D_Blocks.Slot_Camp);
            spans.Slot_Owners = data.Get_Int(K3D_Blocks.Slot_Owner);
            spans.Origins = data.Get_Long(K3D_Blocks.Slot_Origin);
            spans.Keys_Born = data.Get_Str(K3D_Blocks.Slot_Key_Born);
            spans.Keys_Dead = data.Get_Str(K3D_Blocks.Slot_Key_Dead);
            spans.Keys_Hit = data.Get_Str(K3D_Blocks.Slot_Key_Hit);
            spans.Used = data.Get_Int(K3D_Blocks.Used_Count);
            spans.Pair_A = data.Get_Int(K3D_Blocks.Pair_A);
            spans.Pair_B = data.Get_Int(K3D_Blocks.Pair_B);
            spans.Pair_Count = data.Get_Int(K3D_Blocks.Pair_Count);
            spans.Velocity_X = data.Get_Long(K3D_Blocks.Velocity_X);
            spans.Velocity_Y = data.Get_Long(K3D_Blocks.Velocity_Y);
            spans.Velocity_Z = data.Get_Long(K3D_Blocks.Velocity_Z);
            spans.Move_Dir_X = data.Get_Int(K3D_Blocks.Slot_Move_Dir_X);
            spans.Move_Dir_Y = data.Get_Int(K3D_Blocks.Slot_Move_Dir_Y);
            spans.Inject_Slot = data.Get_Int(K3D_Blocks.Inject_Slot);
            spans.Inject_J_X = data.Get_Long(K3D_Blocks.Inject_J_X);
            spans.Inject_J_Y = data.Get_Long(K3D_Blocks.Inject_J_Y);
            spans.Inject_J_Z = data.Get_Long(K3D_Blocks.Inject_J_Z);
            spans.Inject_Count = data.Get_Int(K3D_Blocks.Inject_Count);
            return spans;
        }

        /// <summary>
        /// 建活跃槽下标表——按槽号升序扫描标志块（bit0 = 活跃），写下标（0 起）；每帧建一次，位移段与双循环只扫表。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="active">活跃槽下标表（容量 = 槽上限）。</param>
        /// <returns>活跃槽数。</returns>
        private static int Build_Active_List(Slot_Spans spans, Span<int> active)
        {
            int count = 0;
            for (int i = 0; i < K3D_Blocks.Slot_Capacity; i = i + 1)
            {
                if ((spans.Flags[i] & 1) == 0)
                {
                    continue;
                }
                active[count] = i;
                count = count + 1;
            }
            return count;
        }

        /// <summary>
        /// 查包序号——按包键线性比对，未命中返回 -1。
        /// </summary>
        /// <param name="pack_key">包键。</param>
        /// <returns>包表下标；未命中 -1。</returns>
        private int Find_Pack(string pack_key)
        {
            for (int i = 0; i < _packs.Length; i = i + 1)
            {
                if (string.Equals(_packs[i].Pack_Key, pack_key, StringComparison.Ordinal) == true)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 查组类型序号——按组键在包内线性比对，未命中返回 -1。
        /// </summary>
        /// <param name="pack">包。</param>
        /// <param name="group_key">组键。</param>
        /// <returns>组类型下标；未命中 -1。</returns>
        private static int Find_Group_Type_Index(K3D_Pack pack, string group_key)
        {
            for (int i = 0; i < pack.Group_Types.Length; i = i + 1)
            {
                if (string.Equals(pack.Group_Types[i].Group_Key, group_key, StringComparison.Ordinal) == true)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 取最小空闲槽下标——按标志块扫描（bit0 = 活跃），确定性取最小号。
        /// </summary>
        /// <param name="flags">槽位标志块。</param>
        /// <returns>槽下标（0 起）；无空闲返回 -1。</returns>
        private static int Find_Free_Slot(ReadOnlySpan<int> flags)
        {
            for (int i = 0; i < flags.Length; i = i + 1)
            {
                if ((flags[i] & 1) == 0)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 按槽下标取组类型——由槽内的包序号与组类型序号反查；表外返回 null。
        /// </summary>
        /// <param name="index">槽下标（0 起）。</param>
        /// <param name="spans">块视图集。</param>
        /// <returns>组类型；查空返回 null。</returns>
        private K3D_Group_Type? Find_Slot_Type(int index, Slot_Spans spans)
        {
            int pack_index = spans.Slot_Packs[index] - 1;
            if (pack_index < 0 || pack_index >= _packs.Length)
            {
                return null;
            }
            K3D_Pack pack = _packs[pack_index];
            int type_index = spans.Slot_Types[index] - 1;
            if (type_index < 0 || type_index >= pack.Group_Types.Length)
            {
                return null;
            }
            return pack.Group_Types[type_index];
        }

        /// <summary>
        /// 帧游标是否落在活跃帧区间内（含两端）。
        /// </summary>
        /// <param name="type">组类型。</param>
        /// <param name="frame">当前帧游标。</param>
        /// <returns>活跃返回 true。</returns>
        private static bool Is_Active_Frame(K3D_Group_Type type, int frame)
        {
            return frame >= type.Active_Start_Frame && frame <= type.Active_End_Frame;
        }

        /// <summary>
        /// 组对是否已在已结算台账内（槽号无序比对）。
        /// </summary>
        /// <param name="pair_a">台账甲槽块。</param>
        /// <param name="pair_b">台账乙槽块。</param>
        /// <param name="count">台账条数。</param>
        /// <param name="slot_a">组槽号 A。</param>
        /// <param name="slot_b">组槽号 B。</param>
        /// <returns>已结算返回 true。</returns>
        private static bool Is_Pair_Settled(ReadOnlySpan<int> pair_a, ReadOnlySpan<int> pair_b, int count, int slot_a, int slot_b)
        {
            for (int k = 0; k < count; k = k + 1)
            {
                if (pair_a[k] == slot_a && pair_b[k] == slot_b)
                {
                    return true;
                }
                if (pair_a[k] == slot_b && pair_b[k] == slot_a)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 台账追加一条已结算组对。
        /// </summary>
        /// <param name="pair_a">台账甲槽块。</param>
        /// <param name="pair_b">台账乙槽块。</param>
        /// <param name="count">台账计数块。</param>
        /// <param name="slot_a">组槽号 A。</param>
        /// <param name="slot_b">组槽号 B。</param>
        private static void Add_Pair(Span<int> pair_a, Span<int> pair_b, Span<int> count, int slot_a, int slot_b)
        {
            int index = count[0];
            pair_a[index] = slot_a;
            pair_b[index] = slot_b;
            count[0] = index + 1;
        }

        /// <summary>
        /// 台账压缩——剔除涉及指定槽号的全部条目（保序）。
        /// </summary>
        /// <param name="pair_a">台账甲槽块。</param>
        /// <param name="pair_b">台账乙槽块。</param>
        /// <param name="count">台账计数块。</param>
        /// <param name="slot">被销毁的组槽号。</param>
        private static void Remove_Pairs_With(Span<int> pair_a, Span<int> pair_b, Span<int> count, int slot)
        {
            int total = count[0];
            int write = 0;
            for (int k = 0; k < total; k = k + 1)
            {
                if (pair_a[k] == slot || pair_b[k] == slot)
                {
                    continue;
                }
                pair_a[write] = pair_a[k];
                pair_b[write] = pair_b[k];
                write = write + 1;
            }
            for (int k = write; k < total; k = k + 1)
            {
                pair_a[k] = 0;
                pair_b[k] = 0;
            }
            count[0] = write;
        }

        /// <summary>
        /// 触发一个槽位——Key 空即不响应；接收方未绑定时出声（不静默），否则转成通用事件载荷同步回调。
        /// 归属实体自槽位归属块现取（0 = 无归属）——胶囊槽号 / 几何不外传。
        /// </summary>
        /// <param name="spans">块视图集（取归属实体用）。</param>
        /// <param name="slot">触发方组槽号。</param>
        /// <param name="kind">槽位类别。</param>
        /// <param name="other_slot">碰撞方组槽号（生成时 / 销毁时槽位为 0）。</param>
        /// <param name="key">槽位 Key。</param>
        /// <param name="contact_x">接触点 X（生成时 / 销毁时槽位为 0）。</param>
        /// <param name="contact_y">接触点 Y。</param>
        /// <param name="contact_z">接触点 Z。</param>
        /// <param name="dir_x">方向 X（带事件方指向被命中方 · 未归一化）。</param>
        /// <param name="dir_y">方向 Y。</param>
        /// <param name="dir_z">方向 Z。</param>
        /// <param name="normal_x">单位法线 X（带事件方指向被命中方 · 生成时 / 销毁时槽位为 0）。</param>
        /// <param name="normal_y">单位法线 Y。</param>
        /// <param name="normal_z">单位法线 Z。</param>
        private void Trigger_Slot(
            Slot_Spans spans,
            int slot,
            K3D_Slot_Kind kind,
            int other_slot,
            string key,
            long contact_x,
            long contact_y,
            long contact_z,
            long dir_x,
            long dir_y,
            long dir_z,
            long normal_x,
            long normal_y,
            long normal_z)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return;
            }
            if (_sink == null)
            {
                Write_Log(
                    Log_Levels.Log_Level_Warn,
                    "槽位触发无接收方 ｜ slot=" + slot.ToString() + " ｜ kind=" + kind.ToString() + " ｜ key=" + key);
                return;
            }
            K3D_Slot_Request request = new K3D_Slot_Request(
                kind,
                slot,
                other_slot,
                key,
                contact_x,
                contact_y,
                contact_z,
                dir_x,
                dir_y,
                dir_z,
                normal_x,
                normal_y,
                normal_z);
            int source_entity = spans.Slot_Owners[slot - 1];
            int target_entity = 0;
            if (other_slot > 0)
            {
                target_entity = spans.Slot_Owners[other_slot - 1];
            }
            KEV_Event e = new KEV_Event(
                request.Key,
                source_entity,
                target_entity,
                request.Contact_X,
                request.Contact_Y,
                request.Contact_Z,
                request.Dir_X,
                request.Dir_Y,
                request.Dir_Z,
                request.Normal_X,
                request.Normal_Y,
                request.Normal_Z);
            _sink.On_Slot(e);
        }

        /// <summary>
        /// 清槽——先触发销毁时槽位，再清空槽内全部字段、活跃数减一、压缩组对台账。
        /// </summary>
        /// <param name="index">槽下标（0 起）。</param>
        /// <param name="spans">块视图集。</param>
        private void Clear_Slot(int index, Slot_Spans spans)
        {
            Trigger_Slot(spans, index + 1, K3D_Slot_Kind.Dead, 0, spans.Keys_Dead[index], 0, 0, 0, 0, 0, 0, 0, 0, 0);
            spans.Flags[index] = 0;
            spans.Slot_Packs[index] = 0;
            spans.Slot_Types[index] = 0;
            spans.Slot_Frames[index] = 0;
            spans.Slot_Camps[index] = 0;
            spans.Slot_Owners[index] = 0;
            spans.Origins[index * 3] = 0;
            spans.Origins[index * 3 + 1] = 0;
            spans.Origins[index * 3 + 2] = 0;
            spans.Velocity_X[index] = 0;
            spans.Velocity_Y[index] = 0;
            spans.Velocity_Z[index] = 0;
            spans.Move_Dir_X[index] = 0;
            spans.Move_Dir_Y[index] = 0;
            spans.Keys_Born[index] = string.Empty;
            spans.Keys_Dead[index] = string.Empty;
            spans.Keys_Hit[index] = string.Empty;
            if (spans.Used[0] > 0)
            {
                spans.Used[0] = spans.Used[0] - 1;
            }
            Remove_Pairs_With(spans.Pair_A, spans.Pair_B, spans.Pair_Count, index + 1);
        }

        /// <summary>
        /// 组 × 组 窄相位判定——球 × 球、胶囊 × 球、球 × 胶囊、胶囊 × 胶囊四类两两比对，任一命中即相交。
        /// 球世界坐标 = 该帧局部坐标 + 组世界原点。
        /// </summary>
        /// <param name="type_a">组类型 A。</param>
        /// <param name="frame_a">组 A 当前帧游标。</param>
        /// <param name="ax">组 A 世界原点 X。</param>
        /// <param name="ay">组 A 世界原点 Y。</param>
        /// <param name="az">组 A 世界原点 Z。</param>
        /// <param name="type_b">组类型 B。</param>
        /// <param name="frame_b">组 B 当前帧游标。</param>
        /// <param name="bx">组 B 世界原点 X。</param>
        /// <param name="by">组 B 世界原点 Y。</param>
        /// <param name="bz">组 B 世界原点 Z。</param>
        /// <param name="contact">接触点——首个命中形状对的最近点对中点（未命中为原点）。</param>
        /// <param name="direction">方向——从 A 到 B 的最近点对差向量（未归一化）。</param>
        /// <returns>相交返回 true。</returns>
        /// <param name="penetration">穿透深度——首个命中形状对的半径和减最近点距（未命中为 0）。</param>
        /// <param name="normal">单位法线——A 指向 B（千分位定点；退化取 (0, 0, 1000)）。</param>
        private bool Overlaps_Group_Pair(
            K3D_Group_Type type_a,
            int frame_a,
            long ax,
            long ay,
            long az,
            K3D_Group_Type type_b,
            int frame_b,
            long bx,
            long by,
            long bz,
            out K3D_Point contact,
            out K3D_Point direction,
            out long penetration,
            out K3D_Point normal)
        {
            contact = new K3D_Point(0, 0, 0);
            direction = new K3D_Point(0, 0, 0);
            penetration = 0;
            normal = new K3D_Point(0, 0, 1000);
            for (int a = 0; a < type_a.Ball_Count; a = a + 1)
            {
                K3D_Ball ball_a = Get_World_Ball(type_a, frame_a, a, ax, ay, az);
                for (int b = 0; b < type_b.Ball_Count; b = b + 1)
                {
                    K3D_Ball ball_b = Get_World_Ball(type_b, frame_b, b, bx, by, bz);
                    K3D_Point point_a;
                    K3D_Point point_b;
                    if (K3D_Query.Overlaps_Ball_Ball(ball_a, ball_b, out point_a, out point_b) == true)
                    {
                        Make_Contact(point_a, point_b, ball_a.Radius + ball_b.Radius, out contact, out direction, out penetration, out normal);
                        return true;
                    }
                }
            }
            for (int c = 0; c < type_a.Capsules.Length; c = c + 1)
            {
                K3D_Capsule capsule_a = Get_World_Capsule(type_a, frame_a, c, ax, ay, az);
                for (int b = 0; b < type_b.Ball_Count; b = b + 1)
                {
                    K3D_Ball ball_b = Get_World_Ball(type_b, frame_b, b, bx, by, bz);
                    K3D_Point point_ball;
                    K3D_Point point_capsule;
                    if (K3D_Query.Overlaps_Ball_Capsule(ball_b, capsule_a, out point_ball, out point_capsule) == true)
                    {
                        Make_Contact(point_capsule, point_ball, capsule_a.Radius + ball_b.Radius, out contact, out direction, out penetration, out normal);
                        return true;
                    }
                }
                for (int c2 = 0; c2 < type_b.Capsules.Length; c2 = c2 + 1)
                {
                    K3D_Capsule capsule_b = Get_World_Capsule(type_b, frame_b, c2, bx, by, bz);
                    K3D_Point point_a;
                    K3D_Point point_b;
                    if (K3D_Query.Overlaps_Capsule_Capsule(capsule_a, capsule_b, out point_a, out point_b) == true)
                    {
                        Make_Contact(point_a, point_b, capsule_a.Radius + capsule_b.Radius, out contact, out direction, out penetration, out normal);
                        return true;
                    }
                }
            }
            for (int a = 0; a < type_a.Ball_Count; a = a + 1)
            {
                K3D_Ball ball_a = Get_World_Ball(type_a, frame_a, a, ax, ay, az);
                for (int c = 0; c < type_b.Capsules.Length; c = c + 1)
                {
                    K3D_Capsule capsule_b = Get_World_Capsule(type_b, frame_b, c, bx, by, bz);
                    K3D_Point point_ball;
                    K3D_Point point_capsule;
                    if (K3D_Query.Overlaps_Ball_Capsule(ball_a, capsule_b, out point_ball, out point_capsule) == true)
                    {
                        Make_Contact(point_ball, point_capsule, ball_a.Radius + capsule_b.Radius, out contact, out direction, out penetration, out normal);
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 取某球在某帧的世界坐标——局部坐标加组世界原点。
        /// </summary>
        /// <param name="type">组类型。</param>
        /// <param name="frame">帧游标。</param>
        /// <param name="ball_index">球号（0 起）。</param>
        /// <param name="ox">组世界原点 X。</param>
        /// <param name="oy">组世界原点 Y。</param>
        /// <param name="oz">组世界原点 Z。</param>
        /// <returns>世界球。</returns>
        private K3D_Ball Get_World_Ball(K3D_Group_Type type, int frame, int ball_index, long ox, long oy, long oz)
        {
            if (_map != null && type.Mass > 0 && type.Tilt_Ratio > 0 && type.Ball_Count == 2)
            {
                long gz = _map.Get_Ground_Z(ox, oy);
                long bottom_offset = Get_Bottom_Offset(type, frame);
                if (oz + bottom_offset <= gz + K3D_Move_Constants.Ground_Touch_Tolerance)
                {
                    return Get_Tilted_Ball(type, frame, ball_index, ox, oy, oz, bottom_offset);
                }
            }
            int offset = (frame * type.Ball_Count + ball_index) * 3;
            long x = type.Ball_Local_Positions[offset] + ox;
            long y = type.Ball_Local_Positions[offset + 1] + oy;
            long z = type.Ball_Local_Positions[offset + 2] + oz;
            return new K3D_Ball(new K3D_Point(x, y, z), type.Ball_Radii[ball_index]);
        }

        /// <summary>
        /// 取某胶囊在某帧的世界几何——两端球世界坐标 + 端点球半径。
        /// </summary>
        /// <param name="type">组类型。</param>
        /// <param name="frame">帧游标。</param>
        /// <param name="capsule_index">胶囊关系序号（0 起）。</param>
        /// <param name="ox">组世界原点 X。</param>
        /// <param name="oy">组世界原点 Y。</param>
        /// <param name="oz">组世界原点 Z。</param>
        /// <returns>世界胶囊。</returns>
        private K3D_Capsule Get_World_Capsule(K3D_Group_Type type, int frame, int capsule_index, long ox, long oy, long oz)
        {
            K3D_Capsule_Def def = type.Capsules[capsule_index];
            K3D_Ball a = Get_World_Ball(type, frame, def.Ball_A, ox, oy, oz);
            K3D_Ball b = Get_World_Ball(type, frame, def.Ball_B, ox, oy, oz);
            return new K3D_Capsule(a.Center, b.Center, a.Radius);
        }

        /// <summary>
        /// 块视图集——一次取齐各块 Span，避免 Tick 内重复取块。
        /// </summary>
        private ref struct Slot_Spans
        {
            /// <summary>槽位标志块（bit0 = 活跃）。</summary>
            public Span<int> Flags;

            /// <summary>槽位包序号块。</summary>
            public Span<int> Slot_Packs;

            /// <summary>槽位组类型序号块。</summary>
            public Span<int> Slot_Types;

            /// <summary>槽位当前帧游标块。</summary>
            public Span<int> Slot_Frames;

            /// <summary>槽位阵营块。</summary>
            public Span<int> Slot_Camps;

            /// <summary>槽位归属实体块。</summary>
            public Span<int> Slot_Owners;

            /// <summary>槽位世界原点块（每槽三个 long）。</summary>
            public Span<long> Origins;

            /// <summary>槽位生成时槽位 Key 块。</summary>
            public Span<string> Keys_Born;

            /// <summary>槽位销毁时槽位 Key 块。</summary>
            public Span<string> Keys_Dead;

            /// <summary>槽位碰撞时槽位 Key 块。</summary>
            public Span<string> Keys_Hit;

            /// <summary>活跃槽计数块。</summary>
            public Span<int> Used;

            /// <summary>已结算组对台账甲槽块。</summary>
            public Span<int> Pair_A;

            /// <summary>已结算组对台账乙槽块。</summary>
            public Span<int> Pair_B;

            /// <summary>已结算组对台账计数块。</summary>
            public Span<int> Pair_Count;

            /// <summary>槽位速度 X 块（每槽一个 long）。</summary>
            public Span<long> Velocity_X;

            /// <summary>槽位速度 Y 块（每槽一个 long）。</summary>
            public Span<long> Velocity_Y;

            /// <summary>槽位速度 Z 块（每槽一个 long）。</summary>
            public Span<long> Velocity_Z;

            /// <summary>槽位移动方向 X 块（单位方向矢量 · 模 1000）。</summary>
            public Span<int> Move_Dir_X;

            /// <summary>槽位移动方向 Y 块（单位方向矢量 · 模 1000）。</summary>
            public Span<int> Move_Dir_Y;

            /// <summary>注入缓冲目标槽号块。</summary>
            public Span<int> Inject_Slot;

            /// <summary>注入缓冲动量矢量 X 块。</summary>
            public Span<long> Inject_J_X;

            /// <summary>注入缓冲动量矢量 Y 块。</summary>
            public Span<long> Inject_J_Y;

            /// <summary>注入缓冲动量矢量 Z 块。</summary>
            public Span<long> Inject_J_Z;

            /// <summary>注入缓冲计数块。</summary>
            public Span<int> Inject_Count;
        }
        /// <summary>由最近点对生成接触几何——接触点取中点，方向取 B 减 A（未归一化）；穿透深度 = 半径和 − 最近点距，单位法线 = 方向归一化（最近点重合退化取 (0, 0, 1000)）。</summary>
        /// <param name="point_a">A 侧最近点。</param>
        /// <param name="point_b">B 侧最近点。</param>
        /// <param name="contact">接触点（中点）。</param>
        /// <param name="direction">方向（B 减 A）。</param>
        /// <param name="reach">半径和——命中形状对两半径之和（千分位定点）。</param>
        /// <param name="penetration">穿透深度（半径和 − 最近点距，负值截 0）。</param>
        /// <param name="normal">单位法线（A 指向 B · 千分位定点 · 退化取 (0, 0, 1000)）。</param>
        private static void Make_Contact(K3D_Point point_a, K3D_Point point_b, long reach, out K3D_Point contact, out K3D_Point direction, out long penetration, out K3D_Point normal)
        {
            contact = new K3D_Point(
                (long)(((Int128)point_a.X + point_b.X) / 2),
                (long)(((Int128)point_a.Y + point_b.Y) / 2),
                (long)(((Int128)point_a.Z + point_b.Z) / 2));
            direction = new K3D_Point(point_b.X - point_a.X, point_b.Y - point_a.Y, point_b.Z - point_a.Z);
            long dx = direction.X;
            long dy = direction.Y;
            long dz = direction.Z;
            long dist = K3D_Math.Isqrt((long)((Int128)dx * dx + (Int128)dy * dy + (Int128)dz * dz));
            penetration = reach - dist;
            if (penetration < 0)
            {
                penetration = 0;
            }
            if (dist <= 0)
            {
                normal = new K3D_Point(0, 0, 1000);
                return;
            }
            normal = new K3D_Point(
                (long)((Int128)dx * 1000 / dist),
                (long)((Int128)dy * 1000 / dist),
                (long)((Int128)dz * 1000 / dist));
        }
        /// <summary>
        /// 贴地倾斜后某球的世界坐标——支点 = 下球底点 · 轴向 = normalize((1000−r)·ẑ + r·N̂) · 球心 = 支点 + 轴 × d。
        /// </summary>
        /// <param name="type">组类型。</param>
        /// <param name="frame">帧游标。</param>
        /// <param name="ball_index">球号。</param>
        /// <param name="ox">组世界原点 X。</param>
        /// <param name="oy">组世界原点 Y。</param>
        /// <param name="oz">组世界原点 Z。</param>
        /// <param name="bottom_offset">底部偏移（局部 Z 最低点相对原点）。</param>
        /// <returns>倾斜后的世界球。</returns>
        private K3D_Ball Get_Tilted_Ball(K3D_Group_Type type, int frame, int ball_index, long ox, long oy, long oz, long bottom_offset)
        {
            long gx = 0;
            long gy = 0;
            _map!.Get_Ground_Slope(ox, oy, out gx, out gy);
            Int128 n2 = (Int128)gx * gx + (Int128)gy * gy + (Int128)1000 * 1000;
            long nlen = K3D_Math.Isqrt((long)n2);
            if (nlen <= 0)
            {
                nlen = 1000;
            }
            long nx = (long)((Int128)(-gx) * 1000 / nlen);
            long ny = (long)((Int128)(-gy) * 1000 / nlen);
            long nz = (long)((Int128)1000 * 1000 / nlen);
            long r = type.Tilt_Ratio;
            long bx = (long)((Int128)r * nx / 1000);
            long by = (long)((Int128)r * ny / 1000);
            long bz = (1000 - r) + (long)((Int128)r * nz / 1000);
            long blen = K3D_Math.Isqrt((long)((Int128)bx * bx + (Int128)by * by + (Int128)bz * bz));
            if (blen <= 0)
            {
                blen = 1000;
            }
            long ax = (long)((Int128)bx * 1000 / blen);
            long ay = (long)((Int128)by * 1000 / blen);
            long az = (long)((Int128)bz * 1000 / blen);
            int lower = 0;
            int upper = 1;
            int base_offset = frame * 2 * 3;
            if (type.Ball_Local_Positions[base_offset + 2] > type.Ball_Local_Positions[base_offset + 5])
            {
                lower = 1;
                upper = 0;
            }
            long radius = type.Ball_Radii[lower];
            long span = type.Ball_Local_Positions[base_offset + upper * 3 + 2] - type.Ball_Local_Positions[base_offset + lower * 3 + 2];
            long d = radius;
            if (ball_index != lower)
            {
                d = radius + span;
            }
            long x = (long)((Int128)ax * d / 1000) + ox;
            long y = (long)((Int128)ay * d / 1000) + oy;
            long z = (long)((Int128)az * d / 1000) + oz + bottom_offset;
            return new K3D_Ball(new K3D_Point(x, y, z), type.Ball_Radii[ball_index]);
        }
        /// <summary>
        /// 位置修正——体积碰撞双方皆 true 的接触对，按质量反比分摊穿透深度并沿法线分离（几何取收集时定值）。
        /// 质量 0 = 不可推动：一侧为 0 则全量推另一侧；双方皆 0 不修正；法线 A 指向 B，A 沿反方向让位。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="contacts">本帧接触对（收集序）。</param>
        /// <param name="contact_count">接触对数。</param>
        private void Fix_Position(Slot_Spans spans, Span<K3D_Contact> contacts, int contact_count)
        {
            for (int k = 0; k < contact_count; k = k + 1)
            {
                K3D_Contact contact = contacts[k];
                int ia = contact.Slot_A - 1;
                int ib = contact.Slot_B - 1;
                K3D_Group_Type? type_a = Find_Slot_Type(ia, spans);
                K3D_Group_Type? type_b = Find_Slot_Type(ib, spans);
                if (type_a == null || type_b == null)
                {
                    continue;
                }
                if (type_a.Volume_Collide == false || type_b.Volume_Collide == false)
                {
                    continue;
                }
                long penetration = contact.Penetration;
                if (penetration <= 0)
                {
                    continue;
                }
                long mass_a = type_a.Mass;
                long mass_b = type_b.Mass;
                if (mass_a == 0 && mass_b == 0)
                {
                    continue;
                }
                long move_a;
                long move_b;
                if (mass_a == 0)
                {
                    move_a = 0;
                    move_b = penetration;
                }
                else if (mass_b == 0)
                {
                    move_a = penetration;
                    move_b = 0;
                }
                else
                {
                    move_b = (long)((Int128)penetration * mass_a / ((Int128)mass_a + mass_b));
                    move_a = penetration - move_b;
                }
                Apply_Wall_Truncated_Shift(
                    spans,
                    ia,
                    type_a,
                    -(long)((Int128)move_a * contact.Normal_X / 1000),
                    -(long)((Int128)move_a * contact.Normal_Y / 1000),
                    -(long)((Int128)move_a * contact.Normal_Z / 1000));
                Apply_Wall_Truncated_Shift(
                    spans,
                    ib,
                    type_b,
                    (long)((Int128)move_b * contact.Normal_X / 1000),
                    (long)((Int128)move_b * contact.Normal_Y / 1000),
                    (long)((Int128)move_b * contact.Normal_Z / 1000));
            }
        }
        /// <summary>动量交换——恢复系数 e（K3D_Move_Constants.Fermi_Restitution · 千分位）法向冲量：仅接近中（vn &lt; 0）才解；只改法向速度分量，无切向冲量、无转动。质量 0 = 不可推动（无限质量）：其速度不变，另一侧法向相对速度按 e 反弹；双方皆 0 不解。</summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="contacts">本帧接触对（收集序）。</param>
        /// <param name="contact_count">接触对数。</param>
        private void Exchange_Momentum(Slot_Spans spans, Span<K3D_Contact> contacts, int contact_count)
        {
            for (int k = 0; k < contact_count; k = k + 1)
            {
                K3D_Contact contact = contacts[k];
                int ia = contact.Slot_A - 1;
                int ib = contact.Slot_B - 1;
                K3D_Group_Type? type_a = Find_Slot_Type(ia, spans);
                K3D_Group_Type? type_b = Find_Slot_Type(ib, spans);
                if (type_a == null || type_b == null)
                {
                    continue;
                }
                if (type_a.Volume_Collide == false || type_b.Volume_Collide == false)
                {
                    continue;
                }
                long mass_a = type_a.Mass;
                long mass_b = type_b.Mass;
                if (mass_a == 0 && mass_b == 0)
                {
                    continue;
                }
                long vax = spans.Velocity_X[ia];
                long vay = spans.Velocity_Y[ia];
                long vaz = spans.Velocity_Z[ia];
                long vbx = spans.Velocity_X[ib];
                long vby = spans.Velocity_Y[ib];
                long vbz = spans.Velocity_Z[ib];
                Int128 rel_dot = (Int128)(vbx - vax) * contact.Normal_X
                    + (Int128)(vby - vay) * contact.Normal_Y
                    + (Int128)(vbz - vaz) * contact.Normal_Z;
                long vn = (long)(rel_dot / 1000);
                if (vn >= 0)
                {
                    continue;
                }
                long vn_e = (long)((Int128)vn * (1000 + K3D_Move_Constants.Fermi_Restitution) / 1000);
                if (mass_a == 0)
                {
                    spans.Velocity_X[ib] = vbx - (long)((Int128)vn_e * contact.Normal_X / 1000);
                    spans.Velocity_Y[ib] = vby - (long)((Int128)vn_e * contact.Normal_Y / 1000);
                    spans.Velocity_Z[ib] = vbz - (long)((Int128)vn_e * contact.Normal_Z / 1000);
                    continue;
                }
                if (mass_b == 0)
                {
                    spans.Velocity_X[ia] = vax + (long)((Int128)vn_e * contact.Normal_X / 1000);
                    spans.Velocity_Y[ia] = vay + (long)((Int128)vn_e * contact.Normal_Y / 1000);
                    spans.Velocity_Z[ia] = vaz + (long)((Int128)vn_e * contact.Normal_Z / 1000);
                    continue;
                }
                long coef_a = (long)((Int128)mass_b * 1000 / ((Int128)mass_a + mass_b));
                long coef_b = (long)((Int128)mass_a * 1000 / ((Int128)mass_a + mass_b));
                long dv_a = (long)((Int128)vn_e * coef_a / 1000);
                long dv_b = (long)((Int128)vn_e * coef_b / 1000);
                spans.Velocity_X[ia] = vax + (long)((Int128)dv_a * contact.Normal_X / 1000);
                spans.Velocity_Y[ia] = vay + (long)((Int128)dv_a * contact.Normal_Y / 1000);
                spans.Velocity_Z[ia] = vaz + (long)((Int128)dv_a * contact.Normal_Z / 1000);
                spans.Velocity_X[ib] = vbx - (long)((Int128)dv_b * contact.Normal_X / 1000);
                spans.Velocity_Y[ib] = vby - (long)((Int128)dv_b * contact.Normal_Y / 1000);
                spans.Velocity_Z[ib] = vbz - (long)((Int128)dv_b * contact.Normal_Z / 1000);
            }
        }
        /// <summary>
        /// 统一发碰撞时槽位——事件顺序 = 槽号升序 + 槽内 Key Ordinal 升序（每接触对两方各一条）。
        /// 方向取收集时定值：带事件方指向被命中方（对侧取反）。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="contacts">本帧接触对（收集序）。</param>
        /// <param name="contact_count">接触对数。</param>
        private void Raise_Hit_Events(Slot_Spans spans, Span<K3D_Contact> contacts, int contact_count)
        {
            int event_count = contact_count * 2;
            if (event_count == 0)
            {
                return;
            }
            Span<int> order = stackalloc int[event_count];
            for (int i = 0; i < event_count; i = i + 1)
            {
                order[i] = i;
            }
            for (int i = 1; i < event_count; i = i + 1)
            {
                int current = order[i];
                K3D_Contact current_contact = contacts[current >> 1];
                int current_slot = (current & 1) == 0 ? current_contact.Slot_A : current_contact.Slot_B;
                int j = i - 1;
                while (j >= 0)
                {
                    int prev = order[j];
                    K3D_Contact prev_contact = contacts[prev >> 1];
                    int prev_slot = (prev & 1) == 0 ? prev_contact.Slot_A : prev_contact.Slot_B;
                    bool greater = false;
                    if (prev_slot != current_slot)
                    {
                        greater = prev_slot > current_slot;
                    }
                    else
                    {
                        greater = string.CompareOrdinal(spans.Keys_Hit[prev_slot - 1], spans.Keys_Hit[current_slot - 1]) > 0;
                    }
                    if (greater == false)
                    {
                        break;
                    }
                    order[j + 1] = order[j];
                    j = j - 1;
                }
                order[j + 1] = current;
            }
            for (int i = 0; i < event_count; i = i + 1)
            {
                int index = order[i];
                K3D_Contact contact = contacts[index >> 1];
                if ((index & 1) == 0)
                {
                    Trigger_Slot(
                        spans,
                        contact.Slot_A,
                        K3D_Slot_Kind.Hit,
                        contact.Slot_B,
                        spans.Keys_Hit[contact.Slot_A - 1],
                        contact.Contact_X,
                        contact.Contact_Y,
                        contact.Contact_Z,
                        contact.Dir_X,
                        contact.Dir_Y,
                        contact.Dir_Z,
                        contact.Normal_X,
                        contact.Normal_Y,
                        contact.Normal_Z);
                }
                else
                {
                    Trigger_Slot(
                        spans,
                        contact.Slot_B,
                        K3D_Slot_Kind.Hit,
                        contact.Slot_A,
                        spans.Keys_Hit[contact.Slot_B - 1],
                        contact.Contact_X,
                        contact.Contact_Y,
                        contact.Contact_Z,
                        -contact.Dir_X,
                        -contact.Dir_Y,
                        -contact.Dir_Z,
                        -contact.Normal_X,
                        -contact.Normal_Y,
                        -contact.Normal_Z);
                }
            }
        }
        /// <summary>
        /// 本帧接触对留存——收集时定死几何（穿透深度 / 单位法线 / 接触点 / 方向），位置修正后不回算。
        /// </summary>
        private readonly struct K3D_Contact
        {
            /// <summary>组槽号 A（槽号升序较小者）。</summary>
            public int Slot_A { get; }

            /// <summary>组槽号 B（槽号升序较大者）。</summary>
            public int Slot_B { get; }

            /// <summary>接触点 X（千分位定点 · 两形状最近点对中点）。</summary>
            public long Contact_X { get; }

            /// <summary>接触点 Y（千分位定点）。</summary>
            public long Contact_Y { get; }

            /// <summary>接触点 Z（千分位定点）。</summary>
            public long Contact_Z { get; }

            /// <summary>方向 X（B 减 A · 未归一化 · 带事件方指向被命中方）。</summary>
            public long Dir_X { get; }

            /// <summary>方向 Y（未归一化）。</summary>
            public long Dir_Y { get; }

            /// <summary>方向 Z（未归一化）。</summary>
            public long Dir_Z { get; }

            /// <summary>穿透深度（千分位定点 · 半径和减最近点距 · ≥ 0）。</summary>
            public long Penetration { get; }

            /// <summary>单位法线 X（千分位定点 · A 指向 B · 退化取 (0, 0, 1000)）。</summary>
            public long Normal_X { get; }

            /// <summary>单位法线 Y（千分位定点）。</summary>
            public long Normal_Y { get; }

            /// <summary>单位法线 Z（千分位定点）。</summary>
            public long Normal_Z { get; }

            /// <summary>
            /// 构造接触对留存。
            /// </summary>
            /// <param name="slot_a">组槽号 A。</param>
            /// <param name="slot_b">组槽号 B。</param>
            /// <param name="contact_x">接触点 X。</param>
            /// <param name="contact_y">接触点 Y。</param>
            /// <param name="contact_z">接触点 Z。</param>
            /// <param name="dir_x">方向 X。</param>
            /// <param name="dir_y">方向 Y。</param>
            /// <param name="dir_z">方向 Z。</param>
            /// <param name="penetration">穿透深度。</param>
            /// <param name="normal_x">单位法线 X。</param>
            /// <param name="normal_y">单位法线 Y。</param>
            /// <param name="normal_z">单位法线 Z。</param>
            public K3D_Contact(
                int slot_a,
                int slot_b,
                long contact_x,
                long contact_y,
                long contact_z,
                long dir_x,
                long dir_y,
                long dir_z,
                long penetration,
                long normal_x,
                long normal_y,
                long normal_z)
            {
                Slot_A = slot_a;
                Slot_B = slot_b;
                Contact_X = contact_x;
                Contact_Y = contact_y;
                Contact_Z = contact_z;
                Dir_X = dir_x;
                Dir_Y = dir_y;
                Dir_Z = dir_z;
                Penetration = penetration;
                Normal_X = normal_x;
                Normal_Y = normal_y;
                Normal_Z = normal_z;
            }
        }
        /// <summary>
        /// 费米 × 费米接触对收集——槽号升序双循环：活跃 → 帧区间 → 上界筛 → 窄相位；命中进费米接触预算（不入台账 · 不发事件）。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="active">活跃槽下标表（升序）。</param>
        /// <param name="active_count">活跃槽数。</param>
        /// <param name="contacts">费米接触缓冲。</param>
        /// <param name="contact_count">已收集数（引用 · 逐条累加）。</param>
        private void Collect_Fermi_Contacts(Slot_Spans spans, ReadOnlySpan<int> active, int active_count, Span<K3D_Contact> contacts, ref int contact_count)
        {
            for (int ai = 0; ai < active_count; ai = ai + 1)
            {
                int i = active[ai];
                K3D_Group_Type? type_a = Find_Slot_Type(i, spans);
                if (type_a == null || type_a.Volume_Collide == false)
                {
                    continue;
                }
                int frame_a = spans.Slot_Frames[i];
                if (Is_Active_Frame(type_a, frame_a) == false)
                {
                    continue;
                }
                long ax = spans.Origins[i * 3];
                long ay = spans.Origins[i * 3 + 1];
                long az = spans.Origins[i * 3 + 2];
                int slot_a = i + 1;
                for (int bj = ai + 1; bj < active_count; bj = bj + 1)
                {
                    int j = active[bj];
                    K3D_Group_Type? type_b = Find_Slot_Type(j, spans);
                    if (type_b == null || type_b.Volume_Collide == false)
                    {
                        continue;
                    }
                    int frame_b = spans.Slot_Frames[j];
                    if (Is_Active_Frame(type_b, frame_b) == false)
                    {
                        continue;
                    }
                    K3D_Contact contact;
                    if (Try_Collect_Contact(type_a, frame_a, ax, ay, az, type_b, frame_b, spans.Origins[j * 3], spans.Origins[j * 3 + 1], spans.Origins[j * 3 + 2], slot_a, j + 1, out contact) == false)
                    {
                        continue;
                    }
                    if (contact_count >= K3D_Blocks.Fermi_Pair_Capacity)
                    {
                        Write_Log(
                            Log_Levels.Log_Level_Warn,
                            "费米接触结算被拒 ｜ 原因=费米接触预算已满 ｜ slot_a=" + slot_a.ToString() + " ｜ slot_b=" + (j + 1).ToString());
                        continue;
                    }
                    contacts[contact_count] = contact;
                    contact_count = contact_count + 1;
                }
            }
        }
        /// <summary>
        /// 事件对收集——槽号升序双循环：活跃 → 帧区间 → 至少一方玻色 → 事件台账 gate → 上界筛 → 窄相位；命中记事件台账并进 64 事件对预算。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="active">活跃槽下标表（升序）。</param>
        /// <param name="active_count">活跃槽数。</param>
        /// <param name="contacts">事件对缓冲。</param>
        /// <param name="contact_count">已收集数（引用 · 逐条累加）。</param>
        private void Collect_Event_Contacts(Slot_Spans spans, ReadOnlySpan<int> active, int active_count, Span<K3D_Contact> contacts, ref int contact_count)
        {
            for (int ai = 0; ai < active_count; ai = ai + 1)
            {
                int i = active[ai];
                K3D_Group_Type? type_a = Find_Slot_Type(i, spans);
                if (type_a == null)
                {
                    continue;
                }
                int frame_a = spans.Slot_Frames[i];
                if (Is_Active_Frame(type_a, frame_a) == false)
                {
                    continue;
                }
                long ax = spans.Origins[i * 3];
                long ay = spans.Origins[i * 3 + 1];
                long az = spans.Origins[i * 3 + 2];
                int slot_a = i + 1;
                for (int bj = ai + 1; bj < active_count; bj = bj + 1)
                {
                    int j = active[bj];
                    K3D_Group_Type? type_b = Find_Slot_Type(j, spans);
                    if (type_b == null)
                    {
                        continue;
                    }
                    if (type_a.Volume_Collide == true && type_b.Volume_Collide == true)
                    {
                        continue;
                    }
                    int frame_b = spans.Slot_Frames[j];
                    if (Is_Active_Frame(type_b, frame_b) == false)
                    {
                        continue;
                    }
                    if (Is_Pair_Settled(spans.Pair_A, spans.Pair_B, spans.Pair_Count[0], slot_a, j + 1) == true)
                    {
                        continue;
                    }
                    K3D_Contact contact;
                    if (Try_Collect_Contact(type_a, frame_a, ax, ay, az, type_b, frame_b, spans.Origins[j * 3], spans.Origins[j * 3 + 1], spans.Origins[j * 3 + 2], slot_a, j + 1, out contact) == false)
                    {
                        continue;
                    }
                    if (spans.Pair_Count[0] >= K3D_Blocks.Pair_Capacity)
                    {
                        Write_Log(
                            Log_Levels.Log_Level_Warn,
                            "碰撞结算被拒 ｜ 原因=组对台账已满 ｜ slot_a=" + slot_a.ToString() + " ｜ slot_b=" + (j + 1).ToString());
                        continue;
                    }
                    Add_Pair(spans.Pair_A, spans.Pair_B, spans.Pair_Count, slot_a, j + 1);
                    contacts[contact_count] = contact;
                    contact_count = contact_count + 1;
                }
            }
        }
        /// <summary>
        /// 试收一对接触——上界筛 → 窄相位；命中即构造接触对留存（穿透深度 / 单位法线 / 接触点 / 方向 · 收集时定值）。
        /// </summary>
        /// <param name="type_a">组类型 A。</param>
        /// <param name="frame_a">组 A 当前帧游标。</param>
        /// <param name="ax">组 A 世界原点 X。</param>
        /// <param name="ay">组 A 世界原点 Y。</param>
        /// <param name="az">组 A 世界原点 Z。</param>
        /// <param name="type_b">组类型 B。</param>
        /// <param name="frame_b">组 B 当前帧游标。</param>
        /// <param name="bx">组 B 世界原点 X。</param>
        /// <param name="by">组 B 世界原点 Y。</param>
        /// <param name="bz">组 B 世界原点 Z。</param>
        /// <param name="slot_a">组槽号 A。</param>
        /// <param name="slot_b">组槽号 B。</param>
        /// <param name="contact">命中时的接触对留存（出参）。</param>
        /// <returns>命中返回 true。</returns>
        private bool Try_Collect_Contact(
            K3D_Group_Type type_a,
            int frame_a,
            long ax,
            long ay,
            long az,
            K3D_Group_Type type_b,
            int frame_b,
            long bx,
            long by,
            long bz,
            int slot_a,
            int slot_b,
            out K3D_Contact contact)
        {
            contact = default;
            Int128 bound_sum = (Int128)type_a.Bound_Radius + type_b.Bound_Radius;
            Int128 bound_dx = (Int128)ax - bx;
            Int128 bound_dy = (Int128)ay - by;
            Int128 bound_dz = (Int128)az - bz;
            if (bound_dx * bound_dx + bound_dy * bound_dy + bound_dz * bound_dz > bound_sum * bound_sum)
            {
                return false;
            }
            K3D_Point hit_contact;
            K3D_Point direction;
            long penetration;
            K3D_Point normal;
            if (Overlaps_Group_Pair(type_a, frame_a, ax, ay, az, type_b, frame_b, bx, by, bz, out hit_contact, out direction, out penetration, out normal) == false)
            {
                return false;
            }
            contact = new K3D_Contact(
                slot_a,
                slot_b,
                hit_contact.X,
                hit_contact.Y,
                hit_contact.Z,
                direction.X,
                direction.Y,
                direction.Z,
                penetration,
                normal.X,
                normal.Y,
                normal.Z);
            return true;
        }
        /// <summary>
        /// 施加一段带墙截断的位移——水平分量过 Resolve_Move 截断（保证落点可存在），Z 分量照给。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="index">槽下标（0 起）。</param>
        /// <param name="type">组类型。</param>
        /// <param name="dx">期望位移 X。</param>
        /// <param name="dy">期望位移 Y。</param>
        /// <param name="dz">期望位移 Z。</param>
        private void Apply_Wall_Truncated_Shift(Slot_Spans spans, int index, K3D_Group_Type type, long dx, long dy, long dz)
        {
            long px = spans.Origins[index * 3];
            long py = spans.Origins[index * 3 + 1];
            long pz = spans.Origins[index * 3 + 2];
            long adx = dx;
            long ady = dy;
            if (_map_data != null && (dx != 0 || dy != 0))
            {
                KSM_Grid_Query.Resolve_Move(_map_data, new KSM_Point(px, py, pz), dx, dy, type.Ball_Radii[0], Resolve_Allowed(spans, index), out adx, out ady);
            }
            spans.Origins[index * 3] = px + adx;
            spans.Origins[index * 3 + 1] = py + ady;
            spans.Origins[index * 3 + 2] = pz + dz;
        }
        /// <summary>
        /// 解析某槽的通行能力（可通行的最高子格等级）——读组类型属性 K3D_Group_Type.Pass_Level（K174 起不再问 Entity）。
        /// 槽无组类型 → 按 Pass_Free。
        /// </summary>
        /// <param name="spans">块视图集。</param>
        /// <param name="index">槽下标（0 起）。</param>
        /// <returns>可通行的最高子格等级。</returns>
        private Pass_Level Resolve_Allowed(Slot_Spans spans, int index)
        {
            K3D_Group_Type? type = Find_Slot_Type(index, spans);
            if (type == null)
            {
                return Pass_Level.Pass_Free;
            }
            return type.Pass_Level;
        }
    }
}
