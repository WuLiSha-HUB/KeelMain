namespace Keel_Host_Godot
{
    /// <summary>
    /// 宿主演示的号段与块 ID 单点登记——属装配配置，与 docs/command-codes.md、docs/data-blocks.md 对应。
    /// 号段一旦分配永不重排；块 ID 创建后永不重用。
    /// </summary>
    public static class Data_Ids
    {
        /// <summary>
        /// 宿主演示的系统段（指令号段登记表：系统 ID = 2）。
        /// </summary>
        public const int System_Host_Demo = 2;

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
        /// 测试项目条目槽位数——与场景内 Item_0..7 固定槽位一致。
        /// </summary>
        public const int Item_Slot_Count = 8;
    }
}
