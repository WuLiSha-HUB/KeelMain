namespace TG_Game
{
    /// <summary>
    /// 外观层 → 逻辑层的语义输入单点——外观层不接触帧槽、号段与位编码。
    /// </summary>
    public enum TG_Intent
    {
        /// <summary>
        /// 退出。
        /// </summary>
        Quit,

        /// <summary>
        /// 打开测试项目列表。
        /// </summary>
        Open_List,

        /// <summary>
        /// 返回主菜单。
        /// </summary>
        Back_Main,

        /// <summary>
        /// 打开人员信息。
        /// </summary>
        Open_Info,
    }
}
