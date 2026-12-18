using System;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 静态网格查询与移动解析——纯算法层的判据。
    /// 地图一律用小尺度（格距 100、边长 10）便于心算：格 (gx, gy) 覆盖 [gx*100, gx*100+100)。
    /// </summary>
    public class Grid_Query_Tests
    {
        /// <summary>
        /// 空地中心可站。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Pass_On_Open_Ground()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            bool pass = KSM_Grid_Query.Can_Stand(map, new KSM_Point(500, 500, 0), 50);
            Assert.True(pass);
        }

        /// <summary>
        /// 圆心落在实心格内不可站。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Fail_Inside_Solid_Cell()
        {
            KSM_Map_Data map = Test_Maps.With_Solid(10, 5, 5);
            bool pass = KSM_Grid_Query.Can_Stand(map, new KSM_Point(550, 550, 0), 50);
            Assert.False(pass);
        }

        /// <summary>
        /// 圆与实心格相切即判相交——贴边不允许。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Fail_On_Tangent()
        {
            KSM_Map_Data map = Test_Maps.With_Solid(10, 5, 5);
            bool pass = KSM_Grid_Query.Can_Stand(map, new KSM_Point(450, 550, 0), 50);
            Assert.False(pass);
        }

        /// <summary>
        /// 距实心格差一个单位即可站——相切判据的另一侧。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Pass_Just_Outside_Solid()
        {
            KSM_Map_Data map = Test_Maps.With_Solid(10, 5, 5);
            bool pass = KSM_Grid_Query.Can_Stand(map, new KSM_Point(449, 550, 0), 50);
            Assert.True(pass);
        }

        /// <summary>
        /// 圆越出地图左边界不可站——界外按实心处理。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Fail_Out_Of_Bounds()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            bool pass = KSM_Grid_Query.Can_Stand(map, new KSM_Point(10, 500, 0), 50);
            Assert.False(pass);
        }

        /// <summary>
        /// 半径为零时按点判定——空点可站、实心点不可站。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Handle_Zero_Radius()
        {
            KSM_Map_Data open = Test_Maps.Open(10);
            KSM_Map_Data solid = Test_Maps.With_Solid(10, 5, 5);
            Assert.True(KSM_Grid_Query.Can_Stand(open, new KSM_Point(500, 500, 0), 0));
            Assert.False(KSM_Grid_Query.Can_Stand(solid, new KSM_Point(550, 550, 0), 0));
        }

        /// <summary>
        /// 空地全量位移——输出等于输入。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Pass_Fully_On_Open_Ground()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(300, 300, 0),
                200,
                100,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_OK, result);
            Assert.Equal(200, out_dx);
            Assert.Equal(100, out_dy);
        }

        /// <summary>
        /// 撞实心列——X 方向被截断，截断后圆不再压到实心格。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Clip_On_Solid_Column()
        {
            KSM_Map_Data map = Test_Maps.Solid_Column(10, 5);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(450, 500, 0),
                200,
                0,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_Blocked, result);
            Assert.True(out_dx < 200);
            Assert.True(450 + out_dx + 20 <= 500);
            Assert.Equal(0, out_dy);
        }

        /// <summary>
        /// 穿墙位移必须截断——终点可站，但中途穿过了实心列；只判终点的实现会放行。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Not_Tunnel_Through_Solid()
        {
            KSM_Map_Data map = Test_Maps.Solid_Column(10, 5);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(450, 500, 0),
                300,
                0,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_Blocked, result);
            Assert.True(450 + out_dx + 20 <= 500);
        }

        /// <summary>
        /// 轴向分离——X 被挡不影响 Y 走满。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Separate_Axis()
        {
            KSM_Map_Data map = Test_Maps.Solid_Column(10, 5);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(450, 300, 0),
                200,
                300,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_Blocked, result);
            Assert.True(out_dx < 200);
            Assert.Equal(300, out_dy);
        }

        /// <summary>
        /// 零位移——结果为可走，输出零。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Handle_Zero_Delta()
        {
            KSM_Map_Data map = Test_Maps.Open(10);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(300, 300, 0),
                0,
                0,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_OK, result);
            Assert.Equal(0, out_dx);
            Assert.Equal(0, out_dy);
        }

        /// <summary>
        /// 负方向位移被挡时同样截断到可行边界。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Clip_Negative_Direction()
        {
            KSM_Map_Data map = Test_Maps.Solid_Column(10, 5);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = KSM_Grid_Query.Resolve_Move(
                map,
                new KSM_Point(630, 500, 0),
                -200,
                0,
                20,
                out out_dx,
                out out_dy);
            Assert.Equal(KSM_Move_Result.Move_Blocked, result);
            Assert.True(out_dx > -200);
            Assert.True(630 + out_dx - 20 >= 600);
        }
    }

    /// <summary>
    /// 测试地图工厂——小尺度地图，格距固定 100。
    /// </summary>
    internal static class Test_Maps
    {
        /// <summary>
        /// 格距（千分位定点）——一格 100。
        /// </summary>
        public const int Cell = 100;

        /// <summary>
        /// 全可通行地图。
        /// </summary>
        /// <param name="size">边长（格数）。</param>
        /// <returns>地图数据集。</returns>
        public static KSM_Map_Data Open(int size)
        {
            KSM_Map_Local local = new KSM_Map_Local(size, size, Cell);
            return new KSM_Map_Data(local);
        }

        /// <summary>
        /// 单个实心格的地图。
        /// </summary>
        /// <param name="size">边长（格数）。</param>
        /// <param name="gx">实心格 X 下标。</param>
        /// <param name="gy">实心格 Y 下标。</param>
        /// <returns>地图数据集。</returns>
        public static KSM_Map_Data With_Solid(int size, int gx, int gy)
        {
            KSM_Map_Local local = new KSM_Map_Local(size, size, Cell);
            Set_Cell(local, gx, gy, Pass_Level.Block_Walk);
            return new KSM_Map_Data(local);
        }

        /// <summary>
        /// 整列实心的地图——X 下标固定，Y 全实心。
        /// </summary>
        /// <param name="size">边长（格数）。</param>
        /// <param name="gx">实心列 X 下标。</param>
        /// <returns>地图数据集。</returns>
        public static KSM_Map_Data Solid_Column(int size, int gx)
        {
            KSM_Map_Local local = new KSM_Map_Local(size, size, Cell);
            for (int gy = 0; gy < size; gy = gy + 1)
            {
                Set_Cell(local, gx, gy, Pass_Level.Block_Walk);
            }
            return new KSM_Map_Data(local);
        }

        /// <summary>
        /// 全实心地图。
        /// </summary>
        /// <param name="size">边长（格数）。</param>
        /// <returns>地图数据集。</returns>
        public static KSM_Map_Data All_Solid(int size)
        {
            KSM_Map_Local local = new KSM_Map_Local(size, size, Cell);
            for (int gy = 0; gy < size; gy = gy + 1)
            {
                for (int gx = 0; gx < size; gx = gx + 1)
                {
                    Set_Cell(local, gx, gy, Pass_Level.Block_Walk);
                }
            }
            return new KSM_Map_Data(local);
        }

        /// <summary>
        /// 把整格 4×4 子格统一设为某通行等级——测试造图用。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="level">通行等级。</param>
        private static void Set_Cell(KSM_Map_Local map, int gx, int gy, Pass_Level level)
        {
            for (int sy = 0; sy < I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                for (int sx = 0; sx < I_Map.Sub_Per_Cell; sx = sx + 1)
                {
                    map.Set_Pass_Level(gx * I_Map.Sub_Per_Cell + sx, gy * I_Map.Sub_Per_Cell + sy, level);
                }
            }
        }
    }
}
