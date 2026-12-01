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

        /// <summary>
        /// 指令：生成测试实体。
        /// </summary>
        public const int Cmd_Spawn = 5;

        /// <summary>
        /// 指令：进入 3D 测试场景。
        /// </summary>
        public const int Cmd_Enter_World = 6;

        /// <summary>
        /// 指令：销毁全部测试实体（逐个优雅销毁，先清槽再撤单元）。
        /// </summary>
        public const int Cmd_Delete_All = 7;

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

        /// <summary>
        /// 块：待生成实体数量（int，1）——命令装置写、生成装置读并清零。
        /// </summary>
        public const int Block_Spawn_Count = 1007;

        /// <summary>
        /// 块：3D 场景指令请求（int × 2）——槽 0 进入场景、槽 1 销毁全部；命令装置写、态读并清零。
        /// </summary>
        public const int Block_World_Cmd = 1008;

        /// <summary>
        /// 场景指令槽：进入 3D 测试场景。
        /// </summary>
        public const int World_Cmd_Enter = 0;

        /// <summary>
        /// 场景指令槽：销毁全部实体。
        /// </summary>
        public const int World_Cmd_Delete_All = 1;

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
        /// 意图槽：生成测试实体（槽内值即本次生成数量）。
        /// </summary>
        public const int Intent_Spawn = 4;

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
