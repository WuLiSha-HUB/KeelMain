namespace Keel_Tree
{
    /// <summary>
    /// 启动起点种类——内核的启动方式只有这一处差异：新局由种子派生初始状态，复原由快照覆盖状态。
    /// 启动之后的推进路径完全相同。
    /// </summary>
    public enum Core_Start_Kind
    {
        /// <summary>
        /// 新局——由种子派生随机源初值，自帧 -1 起推进。
        /// </summary>
        New_Game = 0,

        /// <summary>
        /// 复原——由快照覆盖数据区，自快照帧号之后继续推进。
        /// </summary>
        From_Snapshot = 1
    }
}
