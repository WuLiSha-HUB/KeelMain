namespace Keel_Main
{
    /// <summary>
    /// 寻路半径档——选节点粒度与可通行判据（档半径取上界：0.5 / 1.0 / 2.0 米）。
    /// </summary>
    public enum KSM_Path_Size
    {
        /// <summary>
        /// 小档——半径 ≤ 0.5 米；节点 = 子格 2×2（0.5 米边）。
        /// </summary>
        Size_S,

        /// <summary>
        /// 中档——半径 ≤ 1.0 米；节点 = 大格（1 米边）。
        /// </summary>
        Size_M,

        /// <summary>
        /// 大档——半径 ≤ 2.0 米；节点 = 大格 2×2（2 米边）。
        /// </summary>
        Size_L
    }
}
