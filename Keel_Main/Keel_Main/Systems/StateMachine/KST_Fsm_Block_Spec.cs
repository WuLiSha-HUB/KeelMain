namespace Keel_Main
{
    /// <summary>
    /// 状态机区块规格——装配层照它建块。内核不认识成员概念，块由装配侧经 <c>I_Core.Data</c> 开辟。
    /// </summary>
    public readonly struct KST_Fsm_Block_Spec
    {
        /// <summary>
        /// 块 ID。
        /// </summary>
        public int Block_Id
        {
            get;
        }

        /// <summary>
        /// 是否 long 型块——true 走 <c>Add_Block_Long</c>，false 走 <c>Add_Block_Int</c>。
        /// </summary>
        public bool Is_Long
        {
            get;
        }

        /// <summary>
        /// 块长度（元素个数）。
        /// </summary>
        public int Length
        {
            get;
        }

        /// <summary>
        /// 块说明——登记表与本结构共用同一句。
        /// </summary>
        public string Note
        {
            get;
        }

        /// <summary>
        /// 构造块规格。
        /// </summary>
        /// <param name="block_id">块 ID。</param>
        /// <param name="is_long">是否 long 型块。</param>
        /// <param name="length">块长度（元素个数）。</param>
        /// <param name="note">块说明。</param>
        public KST_Fsm_Block_Spec(int block_id, bool is_long, int length, string note)
        {
            Block_Id = block_id;
            Is_Long = is_long;
            Length = length;
            Note = note;
        }
    }
}
