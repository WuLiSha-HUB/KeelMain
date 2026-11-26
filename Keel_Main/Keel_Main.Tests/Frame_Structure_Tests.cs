using System.Runtime.InteropServices;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 帧结构哨兵——锁住 Frame_Row 的内联尺寸与常量口径，结构变更时立刻出声。
    /// 内存账（每小时占用量、水位反推）全部由这里的尺寸派生，尺寸静默漂移等于内存账失真。
    /// </summary>
    public class Frame_Structure_Tests
    {
        /// <summary>
        /// 单槽固定 4 个 int。
        /// </summary>
        [Fact]
        public void Slot_Size_Is_16()
        {
            Assert.Equal(16, Marshal.SizeOf<Frame_Slot>());
        }

        /// <summary>
        /// 帧结构 = 槽数字段 4 B + Slot_Max × 16 B + Axis_Slot_Count × 4 B。
        /// </summary>
        [Fact]
        public void Row_Size_Matches_Constants()
        {
            int expected = 4 + (Frame_Row.Slot_Max * 16) + (Frame_Row.Axis_Slot_Count * 4);
            Assert.Equal(expected, Marshal.SizeOf<Frame_Row>());
        }

        /// <summary>
        /// 轴槽数恒为玩家数 × 2——扩玩家按同规范顺延。
        /// </summary>
        [Fact]
        public void Axis_Slots_Are_Twice_Players()
        {
            Assert.Equal(Frame_Row.Player_Max * 2, Frame_Row.Axis_Slot_Count);
        }

        /// <summary>
        /// 槽区与轴区都能按索引读写——内联数组的索引器在结构上成立，容量以常量为界。
        /// </summary>
        [Fact]
        public void Inline_Arrays_Are_Indexable()
        {
            Frame_Row row = new Frame_Row();
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = 0;
            slot.Op = 65536;
            row.Slots[Frame_Row.Slot_Max - 1] = slot;
            row.Axis[Frame_Row.Axis_Slot_Count - 1] = 999;
            Assert.Equal(65536, row.Slots[Frame_Row.Slot_Max - 1].Op);
            Assert.Equal(999, row.Axis[Frame_Row.Axis_Slot_Count - 1]);
        }
    }
}
