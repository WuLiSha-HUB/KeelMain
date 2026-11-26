using System.Runtime.CompilerServices;

namespace Keel_Tree
{
    /// <summary>
    /// 事件槽区——定长内联数组，编译期展开、无引用字段，可索引访问。
    /// 长度取 Frame_Row.Slot_Max，改槽数只改常量、结构不换。
    /// </summary>
    [InlineArray(Frame_Row.Slot_Max)]
    public struct Slot_Array
    {
        /// <summary>
        /// 内联元素首址——InlineArray 要求结构体恰有一个实例字段，实际承载全部槽位。
        /// </summary>
        private Frame_Slot _element_0;
    }
}
