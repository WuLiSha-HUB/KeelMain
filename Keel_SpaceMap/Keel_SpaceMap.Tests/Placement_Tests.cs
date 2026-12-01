using System.Collections.Generic;
using Keel_SpaceMap;
using Xunit;

namespace Keel_SpaceMap.Tests
{
    /// <summary>
    /// 落位解析——必须有解：三级退让与确定性。
    /// </summary>
    public class Placement_Tests
    {
        /// <summary>
        /// 想放的位置直接可用——原样落位。
        /// </summary>
        [Fact]
        public void Resolve_Should_Keep_Wanted_When_Open()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            KSM_Point wanted = new KSM_Point(500, 500, 0);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Spawn_Result result = KSM_Placement.Resolve(map, wanted, 50, null, out placed);
            Assert.Equal(KSM_Spawn_Result.Spawn_OK, result);
            Assert.Equal(wanted.X, placed.X);
            Assert.Equal(wanted.Y, placed.Y);
        }

        /// <summary>
        /// 想放的位置在实心格上——移到最近的可站位置。
        /// </summary>
        [Fact]
        public void Resolve_Should_Adjust_When_Solid()
        {
            KSM_Map_Data map = Test_Maps.With_Solid(10, 5, 5);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Spawn_Result result = KSM_Placement.Resolve(map, new KSM_Point(550, 550, 0), 50, null, out placed);
            Assert.Equal(KSM_Spawn_Result.Spawn_Adjusted, result);
            Assert.True(KSM_Grid_Query.Can_Stand(map, placed, 50));
        }

        /// <summary>
        /// 想放的位置在地图外——先夹取再判定。
        /// </summary>
        [Fact]
        public void Resolve_Should_Clamp_Out_Of_Bounds()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Spawn_Result result = KSM_Placement.Resolve(map, new KSM_Point(-500, 500, 0), 50, null, out placed);
            Assert.Equal(KSM_Spawn_Result.Spawn_Adjusted, result);
            Assert.True(placed.X >= 50);
            Assert.True(KSM_Grid_Query.Can_Stand(map, placed, 50));
        }

        /// <summary>
        /// 与已放置实体重叠——让到不重叠的位置。
        /// </summary>
        [Fact]
        public void Resolve_Should_Avoid_Occupied_Spot()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            Fake_Occupancy occupancy = new Fake_Occupancy();
            occupancy.Add(new KSM_Point(500, 500, 0), 50);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Spawn_Result result = KSM_Placement.Resolve(map, new KSM_Point(510, 500, 0), 50, occupancy, out placed);
            Assert.Equal(KSM_Spawn_Result.Spawn_Adjusted, result);
            Assert.False(occupancy.Overlaps(placed, 50, 0));
            Assert.True(KSM_Grid_Query.Can_Stand(map, placed, 50));
        }

        /// <summary>
        /// 全实心地图——兜底落原点，不拒绝。
        /// </summary>
        [Fact]
        public void Resolve_Should_Fallback_When_All_Solid()
        {
            KSM_Map_Data map = Test_Maps.All_Solid(10);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Spawn_Result result = KSM_Placement.Resolve(map, new KSM_Point(500, 500, 0), 50, null, out placed);
            Assert.Equal(KSM_Spawn_Result.Spawn_Fallback, result);
            Assert.Equal(0, placed.X);
            Assert.Equal(0, placed.Y);
        }

        /// <summary>
        /// 确定性——同一输入两次必得同一落位。
        /// </summary>
        [Fact]
        public void Resolve_Should_Be_Deterministic()
        {
            KSM_Map_Data map = Test_Maps.With_Solid(10, 5, 5);
            KSM_Point first = KSM_Point.Zero;
            KSM_Point second = KSM_Point.Zero;
            KSM_Placement.Resolve(map, new KSM_Point(550, 550, 0), 50, null, out first);
            KSM_Placement.Resolve(map, new KSM_Point(550, 550, 0), 50, null, out second);
            Assert.Equal(first.X, second.X);
            Assert.Equal(first.Y, second.Y);
        }
    }

    /// <summary>
    /// 动态占位替身——记录已放置的圆，按圆-圆距离平方判定重叠。
    /// </summary>
    internal sealed class Fake_Occupancy : KSM_Occupancy
    {
        /// <summary>
        /// 已放置圆心的 X 坐标。
        /// </summary>
        private readonly List<long> _xs = new List<long>();

        /// <summary>
        /// 已放置圆心的 Y 坐标。
        /// </summary>
        private readonly List<long> _ys = new List<long>();

        /// <summary>
        /// 已放置圆的半径。
        /// </summary>
        private readonly List<long> _radii = new List<long>();

        /// <summary>
        /// 登记一个已放置的圆。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        public void Add(KSM_Point center, long radius)
        {
            _xs.Add(center.X);
            _ys.Add(center.Y);
            _radii.Add(radius);
        }

        /// <summary>
        /// 给定圆是否与任何一个已放置圆重叠。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        /// <param name="exclude_unit_id">排除项——替身不分实例号，忽略。</param>
        /// <returns>重叠返回 true。</returns>
        public bool Overlaps(KSM_Point center, long radius, int exclude_unit_id)
        {
            for (int i = 0; i < _xs.Count; i = i + 1)
            {
                long dx = center.X - _xs[i];
                long dy = center.Y - _ys[i];
                long sum = radius + _radii[i];
                if (dx * dx + dy * dy <= sum * sum)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
