namespace TG_Game
{
    /// <summary>
    /// TG 演示的号段与块 ID 单点登记——属装配配置，与 docs/command-codes.md、docs/data-blocks.md 对应。
    /// 号段一旦分配永不重排；块 ID 创建后永不重用。
    /// </summary>
    public static class TG_Data_Ids
    {
        /// <summary>
        /// TG 演示的系统段（指令号段登记表：系统 ID = 2）。
        /// </summary>
        public const int System_TG_Demo = 2;

        /// <summary>
        /// 指令：退出。
        /// </summary>
        public const int Cmd_Quit = 1;

        /// <summary>
        /// 指令：打开测试项目列表。
        /// </summary>
        public const int Cmd_Open_List = 2;

        /// <summary>
        /// 指令：返回主菜单。
        /// </summary>
        public const int Cmd_Back_Main = 3;

        /// <summary>
        /// 指令：打开开发人员信息窗口。
        /// </summary>
        public const int Cmd_Open_Info = 4;

        // 指令号 5..7 已退役（原 Cmd_Spawn / Cmd_Enter_World / Cmd_Delete_All）——号不重用，墓碑见 docs/command-codes.md。

        /// <summary>
        /// 指令：攻击开始（3D ACT · 角色本体认领）。
        /// </summary>
        public const int Cmd_Attack_Start = 8;

        /// <summary>
        /// 指令：攻击结束（3D ACT · 角色本体认领）。
        /// </summary>
        public const int Cmd_Attack_End = 9;

        /// <summary>
        /// 指令：防御开始（3D ACT · 角色本体认领）。
        /// </summary>
        public const int Cmd_Guard_Start = 10;

        /// <summary>
        /// 指令：防御结束（3D ACT · 角色本体认领）。
        /// </summary>
        public const int Cmd_Guard_End = 11;

        /// <summary>
        /// 指令：锁定目标（3D ACT · 角色本体认领 · Arg_1 = 目标 Entity_ID；0 = 取消锁定）。
        /// </summary>
        public const int Cmd_Lock_Target = 12;

        /// <summary>
        /// 指令：进入 3D ACT 测试态（测试列表态认领）。
        /// </summary>
        public const int Cmd_Enter_Act = 13;

        /// <summary>
        /// 块：人员信息滚动位置（int，行序号）。
        /// </summary>
        public const int Block_Scroll_Pos = 1000;

        /// <summary>
        /// 块：人员信息窗口可见标志（bool）。
        /// </summary>
        public const int Block_Window_Visible = 1001;

        /// <summary>
        /// 块：测试项目条目（string，预置 8 格空位）。
        /// </summary>
        public const int Block_Test_Items = 1002;

        /// <summary>
        /// 块：命令意图标志（int × 4）——命令装置写、世界读；槽位见 Intent_* 常量。
        /// </summary>
        public const int Block_Intent_Flags = 1003;

        /// <summary>
        /// 块：主菜单驻留帧数（int，1）——状态演进量，随快照复原（无状态三约束）。
        /// </summary>
        public const int Block_Main_Menu_Ticks = 1004;

        /// <summary>
        /// 块：测试列表驻留帧数（int，1）——状态演进量，随快照复原（无状态三约束）。
        /// </summary>
        public const int Block_Test_List_Ticks = 1005;

        /// <summary>
        /// 块：信息模态滚动帧计数（int，1）——装置演进量，随快照复原（无状态三约束）。
        /// </summary>
        public const int Block_Modal_Frames = 1006;

        // 块 1007 / 1008 / 1010 已退役（原 Block_Spawn_Count / Block_World_Cmd / Block_Act_Intent_Flags）——ID 不重用，墓碑见 docs/data-blocks.md。

        /// <summary>
        /// 块：3D ACT 态驻留帧数（int，1）——状态演进量，随快照复原（无状态三约束）。
        /// </summary>
        public const int Block_Act_Ticks = 1009;

        /// <summary>
        /// 块：3D ACT 靶子命中计数（int，1）——命中事件效果写，随快照复原。
        /// </summary>
        public const int Block_Act_Hit_Count = 1011;

        /// <summary>
        /// 块：3D ACT 当前攻击胶囊槽号（int，1）——0 = 无；同次攻击只建一次。
        /// </summary>
        public const int Block_Act_Attack_Slot = 1012;

        /// <summary>
        /// 块：3D ACT 角色位置（long × 3）——X / Y / Z 千分位定点；状态演进量，随快照复原。
        /// </summary>
        public const int Block_Act_Hero_Pos = 1013;

        /// <summary>
        /// 块：3D ACT 靶子生命（int，1）——命中效果扣减，随快照复原。
        /// </summary>
        public const int Block_Act_Target_Hp = 1014;

        /// <summary>
        /// 块：3D ACT 顿帧剩余帧数（int，1）——命中置数，逐帧递减；大于 0 即冻结。
        /// </summary>
        public const int Block_Act_Hit_Stop = 1015;

        /// <summary>
        /// 意图槽：退出。
        /// </summary>
        public const int Intent_Quit = 0;

        /// <summary>
        /// 意图槽：打开测试项目列表。
        /// </summary>
        public const int Intent_Open_List = 1;

        /// <summary>
        /// 意图槽：返回主菜单。
        /// </summary>
        public const int Intent_Back_Main = 2;

        /// <summary>
        /// 意图槽：打开人员信息。
        /// </summary>
        public const int Intent_Open_Info = 3;

        /// <summary>
        /// 人员信息名单总行数——与 TG_Modal_Info 的名单长度一致（装配配置）。
        /// </summary>
        public const int Info_Total_Lines = 12;

        /// <summary>
        /// 人员信息窗口可见行数。
        /// </summary>
        public const int Info_Visible_Lines = 4;

        /// <summary>
        /// 测试项目条目槽位数——与场景内 Item_0..7 固定槽位一致。
        /// </summary>
        public const int Item_Slot_Count = 8;
    }
}
