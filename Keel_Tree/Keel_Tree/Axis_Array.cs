using System.Runtime.CompilerServices;

namespace Keel_Tree
{
    /// <summary>
    /// 轴槽区——定长内联数组，编译期展开、无引用字段，可索引访问。
    /// 长度取 Frame_Row.Axis_Slot_Count（玩家数 × 2），扩玩家按同规范顺延。
    /// </summary>
    [InlineArray(Frame_Row.Axis_Slot_Count)]
    public struct Axis_Array
    {
        /// <summary>
        /// 内联元素首址——InlineArray 要求结构体恰有一个实例字段，实际承载全部轴槽。
        /// </summary>
        private int _element_0;
    }
}
