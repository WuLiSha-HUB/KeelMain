namespace Keel_Tree
{
    /// <summary>
    /// 内核自有块的 ID 单点——负数段（内核预留）内的内核自身数据块。
    /// 与探针指令号同构：负数即内核的东西，肉眼可辨。
    /// 登记表 → git:Keel/docs/data-blocks.md（块 ID 永不重用、类型与长度一经登记不可改）。
    /// </summary>
    public static class Kernel_Block_Ids
    {
        /// <summary>
        /// 随机源状态块——1 个 long（算法状态）；随整区打包搬移，复原后随机序列自该状态接续。
        /// </summary>
        public const int Random_State = -1;

        /// <summary>
        /// 单元实例号水位块——1 个 int（下一个可用的 Unit_ID）；随整区打包搬移，复原后自该水位续发。
        /// </summary>
        public const int Unit_Id_Watermark = -2;
    }
}
