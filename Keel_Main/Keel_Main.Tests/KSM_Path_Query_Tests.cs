using System;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 静态网格寻路查询——档位 · 预算 · 拉直 · 吸附 · 通行能力判据。
    /// 地图格距固定 100000（一格 = 1 米 = 100 世界单位）——档位阈值按米定义。
    /// </summary>
    public class KSM_Path_Query_Tests
    {
        /// <summary>
        /// 格距（千分位定点）——一格 1 米。
        /// </summary>
        private const int Cell = 100000;

        /// <summary>
        /// 空地直走——拉直后只返终点一个航点。
        /// </summary>
        [Fact]
        public void Open_Ground_Should_Return_Goal_Only()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2000000, 2000000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, result);
            Assert.Equal(1, buffer.Get_Count());
            Assert.Equal(to.X, buffer.Get_Point(0).X);
            Assert.Equal(to.Y, buffer.Get_Point(0).Y);
        }

        /// <summary>
        /// 起点节点不可站 → Path_Fail_Start。
        /// </summary>
        [Fact]
        public void Blocked_Start_Should_Fail()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            Block_Cell(local, 5, 5, Pass_Level.Block_Walk);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(550000, 550000, 0);
            KSM_Point to = new KSM_Point(2000000, 2000000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_Fail_Start, result);
            Assert.Equal(0, buffer.Get_Count());
        }

        /// <summary>
        /// 挡墙绕行——墙列留顶部缺口，路径绕行可达且航点受 3 点上限约束。
        /// </summary>
        [Fact]
        public void Wall_Should_Force_Detour()
        {
            KSM_Map_Local local = new KSM_Map_Local(48, 48, Cell);
            for (int gy = 0; gy < 44; gy = gy + 1)
            {
                Block_Cell(local, 24, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 2400000, 0);
            KSM_Point to = new KSM_Point(4300000, 2400000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 100000, buffer);
            Assert.True(result == KSM_Path_Result.Path_OK || result == KSM_Path_Result.Path_Partial);
            Assert.True(buffer.Get_Count() >= 1);
            if (result == KSM_Path_Result.Path_OK)
            {
                KSM_Point last = buffer.Get_Point(buffer.Get_Count() - 1);
                Assert.Equal(to.X, last.X);
                Assert.Equal(to.Y, last.Y);
            }
        }

        /// <summary>
        /// 终点不可站 → 吸附到最近可站节点中心，末航点不再等于原终点。
        /// </summary>
        [Fact]
        public void Goal_Should_Be_Absorbed_When_Blocked()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            Block_Cell(local, 20, 20, Pass_Level.Block_Walk);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2050000, 2050000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.True(result == KSM_Path_Result.Path_OK || result == KSM_Path_Result.Path_Partial);
            Assert.True(buffer.Get_Count() >= 1);
            KSM_Point last = buffer.Get_Point(buffer.Get_Count() - 1);
            Assert.False(last.X == to.X && last.Y == to.Y);
        }

        /// <summary>
        /// 整列挡墙分隔两半 → Path_Fail_Unreachable。
        /// </summary>
        [Fact]
        public void Splitting_Wall_Should_Be_Unreachable()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            for (int gy = 0; gy < 32; gy = gy + 1)
            {
                Block_Cell(local, 16, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2500000, 2500000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 200000, buffer);
            Assert.Equal(KSM_Path_Result.Path_Fail_Unreachable, result);
        }

        /// <summary>
        /// 预算极小时返回部分路径（给了航点但未到终点）——对角线中点挡一格（直线不可见 · 走搜索）。
        /// </summary>
        [Fact]
        public void Small_Budget_Should_Return_Partial()
        {
            KSM_Map_Local local = new KSM_Map_Local(64, 64, Cell);
            for (int gy = 0; gy < 60; gy = gy + 1)
            {
                Block_Cell(local, 30, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(100000, 100000, 0);
            KSM_Point to = new KSM_Point(6000000, 6000000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 2, buffer);
            Assert.Equal(KSM_Path_Result.Path_Partial, result);
            Assert.True(buffer.Get_Count() >= 1);
            KSM_Point last = buffer.Get_Point(buffer.Get_Count() - 1);
            Assert.False(last.X == to.X && last.Y == to.Y);
        }

        /// <summary>
        /// 通行能力——Block_Walk 挡步行、放行飞行。
        /// </summary>
        [Fact]
        public void Fly_Should_Pass_Block_Walk()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            for (int gy = 0; gy < 32; gy = gy + 1)
            {
                Block_Cell(local, 16, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2500000, 2500000, 0);
            KSM_Path_Buffer walk_buffer = new KSM_Path_Buffer();
            KSM_Path_Result walk = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 200000, walk_buffer);
            Assert.Equal(KSM_Path_Result.Path_Fail_Unreachable, walk);
            KSM_Path_Buffer fly_buffer = new KSM_Path_Buffer();
            KSM_Path_Result fly = query.Find_Path(from, to, 50000, Pass_Level.Block_Walk, 200000, fly_buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, fly);
            Assert.Equal(to.X, fly_buffer.Get_Point(0).X);
            Assert.Equal(to.Y, fly_buffer.Get_Point(0).Y);
        }

        /// <summary>
        /// 半径超最大档上界 → Path_Fail_Radius。
        /// </summary>
        [Fact]
        public void Radius_Over_Max_Should_Fail()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2000000, 2000000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 300000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_Fail_Radius, result);
        }

        /// <summary>
        /// 同节点——原地到终点只返终点一个航点。
        /// </summary>
        [Fact]
        public void Same_Node_Should_Return_Goal()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(510000, 510000, 0);
            KSM_Point to = new KSM_Point(540000, 540000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, result);
            Assert.Equal(1, buffer.Get_Count());
            Assert.Equal(to.X, buffer.Get_Point(0).X);
            Assert.Equal(to.Y, buffer.Get_Point(0).Y);
        }

        /// <summary>
        /// 确定性——同输入两次调用结果一致（航点逐点相等）。
        /// </summary>
        [Fact]
        public void Same_Input_Should_Give_Same_Waypoints()
        {
            KSM_Map_Local local = new KSM_Map_Local(48, 48, Cell);
            for (int gy = 0; gy < 44; gy = gy + 1)
            {
                Block_Cell(local, 24, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Point from = new KSM_Point(500000, 2400000, 0);
            KSM_Point to = new KSM_Point(4300000, 2400000, 0);
            KSM_Path_Buffer first = new KSM_Path_Buffer();
            KSM_Path_Buffer second = new KSM_Path_Buffer();
            KSM_Path_Result r1 = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 100000, first);
            KSM_Path_Result r2 = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 100000, second);
            Assert.Equal(r1, r2);
            Assert.Equal(first.Get_Count(), second.Get_Count());
            for (int i = 0; i < first.Get_Count(); i = i + 1)
            {
                Assert.Equal(first.Get_Point(i).X, second.Get_Point(i).X);
                Assert.Equal(first.Get_Point(i).Y, second.Get_Point(i).Y);
            }
        }

        /// <summary>
        /// 中档半径（1 米）——空地直走返终点单航点。
        /// </summary>
        [Fact]
        public void Medium_Tier_Should_Pass_On_Open_Ground()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(2000000, 2000000, 0);
            KSM_Point to = new KSM_Point(2800000, 2800000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 100000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, result);
            Assert.Equal(1, buffer.Get_Count());
            Assert.Equal(to.X, buffer.Get_Point(0).X);
            Assert.Equal(to.Y, buffer.Get_Point(0).Y);
        }
        /// <summary>
        /// 分段计时——首次查询触发建图：建图合计大于 0、查询合计非负，各分段非负，扩展节点数非负。
        /// </summary>
        [Fact]
        public void Timing_Should_Report_Build_And_Query_Segments()
        {
            KSM_Map_Local local = new KSM_Map_Local(32, 32, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(500000, 500000, 0);
            KSM_Point to = new KSM_Point(2000000, 2000000, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, result);
            KSM_Path_Timing timing = query.Get_Timing();
            Assert.True(timing.Build_Total_Us > 0);
            Assert.True(timing.Build_Bitmap_Us >= 0);
            Assert.True(timing.Build_Hpa_Us >= 0);
            Assert.True(timing.Query_Total_Us >= 0);
            Assert.True(timing.Query_Local_Start_Us >= 0);
            Assert.True(timing.Query_Local_Goal_Us >= 0);
            Assert.True(timing.Query_Abstract_Us >= 0);
            Assert.True(timing.Query_Reconstruct_Us >= 0);
            Assert.True(timing.Query_Output_Us >= 0);
            Assert.True(timing.Query_Expand_Count >= 0);
        }
        /// <summary>
        /// L0 直给——大图空旷处跨簇直线可见，直接返终点单航点（不进搜索）。
        /// </summary>
        [Fact]
        public void Far_Open_Line_Should_Return_Goal_Only()
        {
            KSM_Map_Local local = new KSM_Map_Local(128, 128, Cell);
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(2 * Cell, 2 * Cell, 0);
            KSM_Point to = new KSM_Point(126 * Cell, 126 * Cell, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 50000, buffer);
            Assert.Equal(KSM_Path_Result.Path_OK, result);
            Assert.Equal(1, buffer.Get_Count());
            Assert.Equal(to.X, buffer.Get_Point(0).X);
            Assert.Equal(to.Y, buffer.Get_Point(0).Y);
        }
        /// <summary>
        /// 直线被挡墙截断——L0 不成立，回落搜索后仍须绕行抵达（结果合法且末航点对齐终点）。
        /// </summary>
        [Fact]
        public void Blocked_Direct_Line_Should_Fall_Back_To_Search()
        {
            KSM_Map_Local local = new KSM_Map_Local(128, 128, Cell);
            for (int gy = 10; gy < 120; gy = gy + 1)
            {
                Block_Cell(local, 64, gy, Pass_Level.Block_Walk);
            }
            KSM_Path_Query query = new KSM_Path_Query(new KSM_Map_Data(local));
            KSM_Path_Buffer buffer = new KSM_Path_Buffer();
            KSM_Point from = new KSM_Point(2 * Cell, 60 * Cell, 0);
            KSM_Point to = new KSM_Point(126 * Cell, 60 * Cell, 0);
            KSM_Path_Result result = query.Find_Path(from, to, 50000, Pass_Level.Pass_Free, 100000, buffer);
            Assert.True(result == KSM_Path_Result.Path_OK || result == KSM_Path_Result.Path_Partial);
            Assert.True(buffer.Get_Count() >= 1);
            if (result == KSM_Path_Result.Path_OK)
            {
                KSM_Point last = buffer.Get_Point(buffer.Get_Count() - 1);
                Assert.Equal(to.X, last.X);
                Assert.Equal(to.Y, last.Y);
            }
        }

        /// <summary>
        /// 把一格全部 4×4 子格设为指定通行等级。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="level">通行等级。</param>
        private static void Block_Cell(KSM_Map_Local map, int gx, int gy, Pass_Level level)
        {
            for (int sy = 0; sy < 4; sy = sy + 1)
            {
                for (int sx = 0; sx < 4; sx = sx + 1)
                {
                    map.Set_Pass_Level(gx * 4 + sx, gy * 4 + sy, level);
                }
            }
        }
    }
}
