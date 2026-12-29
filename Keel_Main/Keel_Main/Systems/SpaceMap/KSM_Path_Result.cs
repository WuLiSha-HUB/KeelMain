namespace Keel_Main
{
    /// <summary>
    /// 寻路结果——完整抵达 / 部分路径 / 各类具名失败。
    /// </summary>
    public enum KSM_Path_Result
    {
        /// <summary>
        /// 完整路径——末航点即终点（含吸附终点）。
        /// </summary>
        Path_OK,

        /// <summary>
        /// 部分路径——预算用尽或航点上限截断；调用方应自末航点再请求。
        /// </summary>
        Path_Partial,

        /// <summary>
        /// 起点不可站。
        /// </summary>
        Path_Fail_Start,

        /// <summary>
        /// 终点不可站且吸附不到可站节点。
        /// </summary>
        Path_Fail_Goal,

        /// <summary>
        /// 无可达路径。
        /// </summary>
        Path_Fail_Unreachable,

        /// <summary>
        /// 预算用尽且未得到任何航点。
        /// </summary>
        Path_Fail_Budget,

        /// <summary>
        /// 半径超出最大档上界（2 米）。
        /// </summary>
        Path_Fail_Radius
    }
}
