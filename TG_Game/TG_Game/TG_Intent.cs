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

        /// <summary>
        /// 生成测试实体——一次生成一批，数量由门面固定（外观层不给数量）。
        /// </summary>
        Spawn,

        /// <summary>
        /// 进入 3D 测试场景。
        /// </summary>
        Enter_World,

        /// <summary>
        /// 销毁全部测试实体。
        /// </summary>
        Delete_All,
    }
}
