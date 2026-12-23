using System;

namespace Keel_Main
{
    /// <summary>
    /// 3D 判定区块规格——装配层照它建块。内核不认识成员概念，块由装配侧经 <c>I_Core.Data</c> 开辟。
    /// 块类型三态：int（Is_Long 与 Is_String 均 false）· long（Is_Long）· string（Is_String）。
    /// </summary>
    public readonly struct K3D_Block_Spec
    {
        /// <summary>
        /// 块 ID。
        /// </summary>
        public int Block_Id
        {
            get;
        }

        /// <summary>
        /// 是否 long 型块——true 走 <c>Add_Block_Long</c>。
        /// </summary>
        public bool Is_Long
        {
            get;
        }

        /// <summary>
        /// 是否 string 型块——true 走 <c>Add_Block_Str</c>。
        /// </summary>
        public bool Is_String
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
        /// <param name="is_string">是否 string 型块；与 is_long 不可同时为 true。</param>
        /// <param name="length">块长度（元素个数，须 ≥ 1）。</param>
        /// <param name="note">块说明（必填）。</param>
        public K3D_Block_Spec(int block_id, bool is_long, bool is_string, int length, string note)
        {
            if (block_id < 0)
            {
                throw new ArgumentOutOfRangeException("block_id", "块 ID 不可为负");
            }
            if (is_long == true && is_string == true)
            {
                throw new ArgumentException("块类型同形只允许一种 ｜ block_id=" + block_id.ToString(), "is_string");
            }
            if (length < 1)
            {
                throw new ArgumentOutOfRangeException("length", "块长度须 ≥ 1");
            }
            if (string.IsNullOrEmpty(note) == true)
            {
                throw new ArgumentNullException("note", "块说明不可为空");
            }
            Block_Id = block_id;
            Is_Long = is_long;
            Is_String = is_string;
            Length = length;
            Note = note;
        }
    }
}
