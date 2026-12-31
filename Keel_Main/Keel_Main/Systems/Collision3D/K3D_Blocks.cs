namespace Keel_Main
{
    /// <summary>
    /// 3D 判定模块使用的数据区块 ID 单点——与 <c>docs/data-blocks.md</c> 的登记条目一一对应。
    /// 块 ID 一旦登记永不重用；类型与长度一经登记不可改，要改就开新 ID（段 4000–4099）。
    /// </summary>
    public static class K3D_Blocks
    {
        /// <summary>
        /// 组槽位标志块——int 4096，bit0 = 活跃。
        /// </summary>
        public const int Slot_Flags = 4000;

        /// <summary>
        /// 组槽位包序号块——int 4096，包表下标 + 1，0 表示无。
        /// </summary>
        public const int Slot_Pack = 4001;

        /// <summary>
        /// 组槽位组类型序号块——int 4096，包内组类型下标 + 1，0 表示无。
        /// </summary>
        public const int Slot_Type = 4002;

        /// <summary>
        /// 组槽位当前帧游标块——int 4096，0 起，每帧 Tick 末推进。
        /// </summary>
        public const int Slot_Frame = 4003;

        /// <summary>
        /// 组槽位阵营块——int 4096，运行时隶属。
        /// </summary>
        public const int Slot_Camp = 4004;

        /// <summary>
        /// 组槽位归属实体块——int 4096，Entity_ID，0 表示无。
        /// </summary>
        public const int Slot_Owner = 4005;

        /// <summary>
        /// 组槽位世界原点块——long 12288（4096×3），每槽 X / Y / Z 三个千分位定点。
        /// </summary>
        public const int Slot_Origin = 4006;

        /// <summary>
        /// 组槽位生成时槽位 Key 块——string 4096，创建组实体时注入（空 = 不响应）。
        /// </summary>
        public const int Slot_Key_Born = 4007;

        /// <summary>
        /// 组槽位销毁时槽位 Key 块——string 4096，创建组实体时注入（空 = 不响应）。
        /// </summary>
        public const int Slot_Key_Dead = 4008;

        /// <summary>
        /// 组槽位碰撞时槽位 Key 块——string 4096，创建组实体时注入（空 = 不响应）。
        /// </summary>
        public const int Slot_Key_Hit = 4009;

        /// <summary>
        /// 活跃组槽计数块——int 1，免全表扫。
        /// </summary>
        public const int Used_Count = 4010;

        /// <summary>
        /// 已结算组对台账甲槽号块——int 64，与 Pair_B / Pair_Count 配套。
        /// </summary>
        public const int Pair_A = 4011;

        /// <summary>
        /// 已结算组对台账乙槽号块——int 64。
        /// </summary>
        public const int Pair_B = 4012;

        /// <summary>
        /// 已结算组对台账计数块——int 1，0..Pair_Capacity。
        /// </summary>
        public const int Pair_Count = 4013;
        /// <summary>
        /// 组槽位速度 X 块——long 4096，千分位定点，每帧解算写回。
        /// </summary>
        public const int Velocity_X = 4014;
        /// <summary>
        /// 组槽位速度 Y 块——long 4096，千分位定点。
        /// </summary>
        public const int Velocity_Y = 4015;
        /// <summary>
        /// 组槽位速度 Z 块——long 4096，千分位定点。
        /// </summary>
        public const int Velocity_Z = 4016;

        // 块 4017–4019 已退役（原 Slot_Path_Points / Slot_Path_Count / Slot_Path_End_Flag · 路径输入改方向矢量 4020 / 4021）——ID 不重用，墓碑见 docs/data-blocks.md。

        /// <summary>
        /// 组槽位移动方向 X 块——int 4096，单位方向矢量 X（模 1000 · 千分位定点）；(0, 0) = 无输入。
        /// </summary>
        public const int Slot_Move_Dir_X = 4020;

        /// <summary>
        /// 组槽位移动方向 Y 块——int 4096，单位方向矢量 Y（模 1000 · 千分位定点）。
        /// </summary>
        public const int Slot_Move_Dir_Y = 4021;

        /// <summary>
        /// 注入缓冲目标槽号块——int 256（K174 · 与 Inject_J_* / Inject_Count 配套）。
        /// </summary>
        public const int Inject_Slot = 4022;

        /// <summary>
        /// 注入缓冲动量矢量 X 块——long 256（千分位定点）。
        /// </summary>
        public const int Inject_J_X = 4023;

        /// <summary>
        /// 注入缓冲动量矢量 Y 块——long 256。
        /// </summary>
        public const int Inject_J_Y = 4024;

        /// <summary>
        /// 注入缓冲动量矢量 Z 块——long 256。
        /// </summary>
        public const int Inject_J_Z = 4025;

        /// <summary>
        /// 注入缓冲计数块——int 1（0..Inject_Capacity · 落盘后清零）。
        /// </summary>
        public const int Inject_Count = 4026;

        /// <summary>
        /// 组槽上限——本成员定长池的容量，满则拒绝分配（扩容须开新块 ID）。
        /// </summary>
        public const int Slot_Capacity = 4096;

        /// <summary>
        /// 注入缓冲容量——每帧注入上限（满则拒并出声）。
        /// </summary>
        public const int Inject_Capacity = 256;

        /// <summary>
        /// 已结算组对台账上限——满后新对出声并拒结算。
        /// </summary>
        public const int Pair_Capacity = 64;

        /// <summary>
        /// 费米接触预算容量——每帧瞬态缓冲上限（不入块 · 满则出声拒结算）。
        /// </summary>
        public const int Fermi_Pair_Capacity = 64;
    }
}
