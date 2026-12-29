using System;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 空间地图 Unit 壳——退化后（2026-12-25 全局判定面转 3D）只答「静态网格 · 通行等级 · 可站 · 移动解析」。
    /// 实体占位已移交 3D 胶囊体：本系统不再有数据块，也不再有建槽 / 落位 / 范围检索。
    /// </summary>
    public class Space_Map_Tests
    {
        /// <summary>
        /// 退化后无数据块——块规格为空数组。
        /// </summary>
        [Fact]
        public void Get_Block_Spec_Should_Be_Empty()
        {
            Assert.Empty(KSM_SpaceMap.Get_Block_Spec());
        }

        /// <summary>
        /// 地图数据集为 null——构造即拒。
        /// </summary>
        [Fact]
        public void Ctor_Should_Reject_Null_Map()
        {
            Assert.Throws<ArgumentNullException>(() => new KSM_SpaceMap(null!));
        }

        /// <summary>
        /// 身份面——类型键、空指令清单、空 View / Info。
        /// </summary>
        [Fact]
        public void System_Should_Report_Identity()
        {
            KSM_SpaceMap system = new KSM_SpaceMap(Test_Maps.Open(20));
            Assert.Equal("space.map", system.Unit_Key);
            Assert.Equal("KSM_SpaceMap", system.Unit_Name);
            Assert.Equal(string.Empty, system.Get_Unit_Info());
            Assert.Equal(string.Empty, system.Get_View());
            Assert.Empty(system.Get_Command_Codes());
            Assert.Null(system.Get_Command_Delegate(1));
        }

        /// <summary>
        /// 世界范围与越界通行等级——越界返回 Block_Exist。
        /// </summary>
        [Fact]
        public void Get_Pass_Level_Should_Return_Block_Exist_Out_Of_Range()
        {
            KSM_SpaceMap system = new KSM_SpaceMap(Test_Maps.Open(20));
            Assert.Equal(2000, system.Get_World_Extent_X());
            Assert.Equal(2000, system.Get_World_Extent_Y());
            Assert.Equal(Pass_Level.Pass_Free, system.Get_Pass_Level(0, 0));
            Assert.Equal(Pass_Level.Block_Exist, system.Get_Pass_Level(-1, 0));
        }

        /// <summary>
        /// 可站判定按通行能力分流——Block_Walk 格：步行挡、飞行过。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Follow_Pass_Level_Walk()
        {
            KSM_Map_Data map = Map_With(20, 5, 5, Pass_Level.Block_Walk);
            KSM_SpaceMap system = new KSM_SpaceMap(map);
            KSM_Point center = new KSM_Point(550, 550, 0);
            Assert.False(system.Can_Stand(center, 20, "walk"));
            Assert.True(system.Can_Stand(center, 20, "fly"));
        }

        /// <summary>
        /// Block_Fly 格——步行与飞行皆挡。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Follow_Pass_Level_Fly()
        {
            KSM_Map_Data map = Map_With(20, 5, 5, Pass_Level.Block_Fly);
            KSM_SpaceMap system = new KSM_SpaceMap(map);
            KSM_Point center = new KSM_Point(550, 550, 0);
            Assert.False(system.Can_Stand(center, 20, "walk"));
            Assert.False(system.Can_Stand(center, 20, "fly"));
        }

        /// <summary>
        /// 未知通行能力按 walk 处理（出声，不出错）。
        /// </summary>
        [Fact]
        public void Can_Stand_Should_Treat_Unknown_Pass_Level_As_Walk()
        {
            KSM_Map_Data map = Map_With(20, 5, 5, Pass_Level.Block_Walk);
            KSM_SpaceMap system = new KSM_SpaceMap(map);
            KSM_Point center = new KSM_Point(550, 550, 0);
            Assert.False(system.Can_Stand(center, 20, "swim"));
        }

        /// <summary>
        /// 移动解析按通行能力分流——一列 Block_Walk：步行被挡、飞行穿过。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Pass_Block_Walk_For_Fly()
        {
            KSM_Map_Local local = new KSM_Map_Local(20, 20, Test_Maps.Cell);
            for (int gy = 0; gy < 20; gy = gy + 1)
            {
                Set_Cell(local, 5, gy, Pass_Level.Block_Walk);
            }
            KSM_SpaceMap system = new KSM_SpaceMap(new KSM_Map_Data(local));
            KSM_Point from = new KSM_Point(400, 550, 0);
            long walk_dx;
            long walk_dy;
            KSM_Move_Result walk_result = system.Resolve_Move(from, 300, 0, 20, "walk", out walk_dx, out walk_dy);
            Assert.Equal(KSM_Move_Result.Move_Blocked, walk_result);
            Assert.True(walk_dx < 300);
            long fly_dx;
            long fly_dy;
            KSM_Move_Result fly_result = system.Resolve_Move(from, 300, 0, 20, "fly", out fly_dx, out fly_dy);
            Assert.Equal(KSM_Move_Result.Move_OK, fly_result);
            Assert.Equal(300, fly_dx);
        }

        /// <summary>
        /// 地面高度——四顶点双线性插值；越界返回 0 并出声。
        /// </summary>
        [Fact]
        public void Get_Ground_Z_Should_Interpolate_Bilinear()
        {
            KSM_Map_Local local = new KSM_Map_Local(2, 2, Test_Maps.Cell);
            KSM_SpaceMap system = new KSM_SpaceMap(new KSM_Map_Data(local));
            local.Set_Vertex_Height(0, 0, 0);
            local.Set_Vertex_Height(1, 0, 1000);
            local.Set_Vertex_Height(0, 1, 2000);
            local.Set_Vertex_Height(1, 1, 3000);
            Assert.Equal(1500, system.Get_Ground_Z(50, 50));
            Assert.Equal(0, system.Get_Ground_Z(-1, 0));
            Assert.Equal(0, system.Get_Ground_Z(200, 0));
        }

        /// <summary>
        /// 地面坡度——中心差分 + 双线性插值；越界写出 0。
        /// </summary>
        [Fact]
        public void Get_Ground_Slope_Should_Return_Slope()
        {
            KSM_Map_Local local = new KSM_Map_Local(2, 2, Test_Maps.Cell);
            KSM_SpaceMap system = new KSM_SpaceMap(new KSM_Map_Data(local));
            for (int vy = 0; vy <= 2; vy = vy + 1)
            {
                for (int vx = 0; vx <= 2; vx = vx + 1)
                {
                    local.Set_Vertex_Height(vx, vy, vx * 100);
                }
            }
            long sx;
            long sy;
            system.Get_Ground_Slope(150, 100, out sx, out sy);
            Assert.Equal(1000, sx);
            Assert.Equal(0, sy);
            system.Get_Ground_Slope(-1, 0, out sx, out sy);
            Assert.Equal(0, sx);
            Assert.Equal(0, sy);
        }

        /// <summary>
        /// 格点坡度——内部中心差分、边界单侧差分（含最右一列与最上一行）；越界写出 0。
        /// </summary>
        [Fact]
        public void Get_Vertex_Slope_Should_Return_Slope()
        {
            KSM_Map_Local local = new KSM_Map_Local(2, 2, Test_Maps.Cell);
            for (int vy = 0; vy <= 2; vy = vy + 1)
            {
                for (int vx = 0; vx <= 2; vx = vx + 1)
                {
                    local.Set_Vertex_Height(vx, vy, vx * 100);
                }
            }
            I_Map map = local;
            long sx;
            long sy;
            map.Get_Vertex_Slope(0, 0, out sx, out sy);
            Assert.Equal(1000, sx);
            Assert.Equal(0, sy);
            map.Get_Vertex_Slope(1, 1, out sx, out sy);
            Assert.Equal(1000, sx);
            Assert.Equal(0, sy);
            map.Get_Vertex_Slope(2, 1, out sx, out sy);
            Assert.Equal(1000, sx);
            Assert.Equal(0, sy);
            map.Get_Vertex_Slope(-1, 0, out sx, out sy);
            Assert.Equal(0, sx);
            Assert.Equal(0, sy);
            map.Get_Vertex_Slope(0, 3, out sx, out sy);
            Assert.Equal(0, sx);
            Assert.Equal(0, sy);
        }

        /// <summary>
        /// 造一张单格带等级的测试地图——整格 4×4 子格统一设等级。
        /// </summary>
        /// <param name="size">边长（格数）。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="level">通行等级。</param>
        /// <returns>地图数据集。</returns>
        private static KSM_Map_Data Map_With(int size, int gx, int gy, Pass_Level level)
        {
            KSM_Map_Local local = new KSM_Map_Local(size, size, Test_Maps.Cell);
            Set_Cell(local, gx, gy, level);
            return new KSM_Map_Data(local);
        }

        /// <summary>
        /// 把整格 4×4 子格统一设为某通行等级。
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
