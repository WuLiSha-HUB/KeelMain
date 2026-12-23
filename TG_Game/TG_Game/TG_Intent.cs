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
        /// 进入 3D ACT 测试态。
        /// </summary>
        Enter_Act,

        /// <summary>
        /// 攻击开始。
        /// </summary>
        Attack_Start,

        /// <summary>
        /// 攻击结束。
        /// </summary>
        Attack_End,

        /// <summary>
        /// 防御开始。
        /// </summary>
        Guard_Start,

        /// <summary>
        /// 防御结束。
        /// </summary>
        Guard_End,

        /// <summary>
        /// 锁定目标（Arg_1 = 目标 Entity_ID；0 = 取消锁定）。
        /// </summary>
        Lock_Target,
    }
}
