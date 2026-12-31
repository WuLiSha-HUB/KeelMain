using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 3D 判定组服务——窄相位查询 / 建组 / 帧推进与到期销毁 / 组 × 组 结算与槽位触发 / 碰撞即毁 / 装配校验的对外判据。
    /// 内核用真装配（类型注册表 + 已装配未启动态），Tick 走真推帧。
    /// </summary>
    public class K3D_Collision_Tests
    {
        /// <summary>
        /// 窄相位球 × 球——相切算相交、分离不命中、三维对角距离比较。
        /// </summary>
        [Fact]
        public void Query_Should_Judge_Ball_Ball()
        {
            K3D_Ball a = new K3D_Ball(new K3D_Point(0, 0, 0), 1000);
            Assert.True(K3D_Query.Overlaps_Ball_Ball(a, new K3D_Ball(new K3D_Point(1500, 0, 0), 1000)));
            Assert.True(K3D_Query.Overlaps_Ball_Ball(a, new K3D_Ball(new K3D_Point(2000, 0, 0), 1000)));
            Assert.False(K3D_Query.Overlaps_Ball_Ball(a, new K3D_Ball(new K3D_Point(2001, 0, 0), 1000)));
            Assert.True(K3D_Query.Overlaps_Ball_Ball(a, new K3D_Ball(new K3D_Point(0, 1500, 1500), 2000)));
            Assert.False(K3D_Query.Overlaps_Ball_Ball(a, new K3D_Ball(new K3D_Point(0, 2000, 2000), 1000)));
        }

        /// <summary>
        /// 窄相位球 × 胶囊——段内投影、端点截断、退化胶囊（两端重合）按点处理。
        /// </summary>
        [Fact]
        public void Query_Should_Judge_Ball_Capsule()
        {
            K3D_Capsule capsule = new K3D_Capsule(new K3D_Point(0, 0, 0), new K3D_Point(2000, 0, 0), 1000);
            Assert.True(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(1000, 1999, 0), 1000), capsule));
            Assert.False(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(1000, 2001, 0), 1000), capsule));
            Assert.True(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(-1500, 0, 0), 1000), capsule));
            Assert.False(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(-2001, 0, 0), 1000), capsule));
            K3D_Capsule degenerate = new K3D_Capsule(new K3D_Point(0, 0, 0), new K3D_Point(0, 0, 0), 1000);
            Assert.True(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(2000, 0, 0), 1000), degenerate));
            Assert.False(K3D_Query.Overlaps_Ball_Capsule(new K3D_Ball(new K3D_Point(2001, 0, 0), 1000), degenerate));
        }

        /// <summary>
        /// 窄相位胶囊 × 胶囊——平行相切、平行分离、异面最近点在段内（距离恰等于半径和 / 超出一单位）。
        /// </summary>
        [Fact]
        public void Query_Should_Judge_Capsule_Capsule()
        {
            K3D_Capsule a = new K3D_Capsule(new K3D_Point(0, 0, 0), new K3D_Point(2000, 0, 0), 1000);
            K3D_Capsule parallel_touch = new K3D_Capsule(new K3D_Point(0, 2000, 0), new K3D_Point(2000, 2000, 0), 1000);
            K3D_Capsule parallel_far = new K3D_Capsule(new K3D_Point(0, 2001, 0), new K3D_Point(2000, 2001, 0), 1000);
            Assert.True(K3D_Query.Overlaps_Capsule_Capsule(a, parallel_touch));
            Assert.False(K3D_Query.Overlaps_Capsule_Capsule(a, parallel_far));
            K3D_Capsule long_x = new K3D_Capsule(new K3D_Point(0, 0, 0), new K3D_Point(4000, 0, 0), 500);
            K3D_Capsule skew_touch = new K3D_Capsule(new K3D_Point(2000, -2000, -1000), new K3D_Point(2000, 2000, -1000), 500);
            K3D_Capsule skew_far = new K3D_Capsule(new K3D_Point(2000, -2000, -1001), new K3D_Point(2000, 2000, -1001), 500);
            Assert.True(K3D_Query.Overlaps_Capsule_Capsule(long_x, skew_touch));
            Assert.False(K3D_Query.Overlaps_Capsule_Capsule(long_x, skew_far));
        }

        /// <summary>
        /// 建组——槽号取 1、三槽位 Key 与归属写入、生成时槽位同步触发一次。
        /// </summary>
        [Fact]
        public void Create_Should_Fill_Slot_And_Trigger_Born()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), sink);
            int slot = 0;
            K3D_Create_Result result = unit.Create_Group("pack.a", "test.body", 1, 7, "born.key", "dead.key", "hit.key", out slot);
            Assert.Equal(K3D_Create_Result.Create_OK, result);
            Assert.Equal(1, slot);
            Assert.True(unit.Has_Group(slot));
            Assert.Equal(1, unit.Get_Group_Count());
            Assert.Equal(0, unit.Get_Group_Frame(slot));
            Assert.Single(sink.Requests);
            Assert.Equal("born.key", sink.Get_Request(0).Key);
            Assert.Equal(7, sink.Get_Request(0).Source_Entity);
            Assert.Equal(0, sink.Get_Request(0).Target_Entity);
            Assert.Equal(0, sink.Get_Request(0).Contact_X);
            core.Dispose();
        }

        /// <summary>
        /// 建组失败面——包键未登记 / 组键未登记一律拒且出声；槽计数不动。
        /// </summary>
        [Fact]
        public void Create_Should_Report_Not_Found()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), null);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_Pack_Not_Found, unit.Create_Group("pack.missing", "test.body", 0, 0, "", "", "", out slot));
            Assert.Equal(0, slot);
            Assert.Equal(K3D_Create_Result.Create_Group_Not_Found, unit.Create_Group("pack.a", "group.missing", 0, 0, "", "", "", out slot));
            Assert.Equal(0, slot);
            Assert.Equal(0, unit.Get_Group_Count());
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("创建被拒 ｜ 原因=包键未登记", pulled);
            Assert.Contains("创建被拒 ｜ 原因=组键未登记", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 槽池上限——填满 4096 槽后第 4097 次建组报槽满且出声；销毁一槽后取最小空号复用。
        /// </summary>
        [Fact]
        public void Create_Should_Report_Slot_Full()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), null);
            for (int i = 0; i < K3D_Blocks.Slot_Capacity; i = i + 1)
            {
                int s = 0;
                Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out s));
            }
            int extra = 0;
            Assert.Equal(K3D_Create_Result.Create_Slot_Full, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out extra));
            Assert.Equal(0, extra);
            Assert.Equal(K3D_Blocks.Slot_Capacity, unit.Get_Group_Count());
            Assert.Equal(K3D_Destroy_Result.Destroy_OK, unit.Destroy_Group(1));
            int reused = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out reused));
            Assert.Equal(1, reused);
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("创建被拒 ｜ 原因=槽池已满", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 一次性组——帧游标逐帧推进，播完那帧 Tick 末销毁并触发销毁时槽位。
        /// </summary>
        [Fact]
        public void Tick_Should_Advance_And_Destroy_One_Shot()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 2, false, 0, 1, false)), sink);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "dead.key", "", out slot));
            Push_Frames(core, 1);
            Assert.Equal(1, unit.Get_Group_Frame(slot));
            Assert.True(unit.Has_Group(slot));
            Push_Frames(core, 1);
            Assert.False(unit.Has_Group(slot));
            Assert.Equal(0, unit.Get_Group_Count());
            Assert.Single(sink.Requests);
            Assert.Equal("dead.key", sink.Get_Request(0).Key);
            Assert.Equal(0, sink.Get_Request(0).Source_Entity);
            Assert.Equal(0, sink.Get_Request(0).Target_Entity);
            core.Dispose();
        }

        /// <summary>
        /// 循环组——帧游标到帧数即回卷到 0，不销毁。
        /// </summary>
        [Fact]
        public void Tick_Should_Loop_Frame_Cursor()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 2, true, 0, 1, false)), null);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out slot));
            Push_Frames(core, 1);
            Assert.Equal(1, unit.Get_Group_Frame(slot));
            Push_Frames(core, 1);
            Assert.Equal(0, unit.Get_Group_Frame(slot));
            Assert.True(unit.Has_Group(slot));
            core.Dispose();
        }

        /// <summary>
        /// 同对一次存在期只结算一次——连续多帧重叠不重复触发碰撞槽位；销毁后台账压缩，槽号复用为新存在期再结算。
        /// </summary>
        [Fact]
        public void Tick_Should_Settle_Hit_Once_Per_Pair()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 4, false, 0, 3, false)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 11, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 12, "", "", "hit.b", out slot_b));
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            Assert.Equal(1, sink.Count_By_Key("hit.a"));
            Assert.Equal(1, sink.Count_By_Key("hit.b"));
            Assert.Equal(11, sink.Get_Request(0).Source_Entity);
            Assert.Equal(12, sink.Get_Request(0).Target_Entity);
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            Assert.Equal(K3D_Destroy_Result.Destroy_OK, unit.Destroy_Group(slot_a));
            int slot_new = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 13, "", "", "hit.c", out slot_new));
            Assert.Equal(1, slot_new);
            Push_Frames(core, 1);
            Assert.Equal(4, sink.Requests.Count);
            Assert.Equal(1, sink.Count_By_Key("hit.c"));
            Assert.Equal(2, sink.Count_By_Key("hit.b"));
            core.Dispose();
        }

        /// <summary>
        /// 一对多——一个大组同时压到两个目标：每个组对各自触发一次碰撞槽位（大组两次、目标各一次）。
        /// </summary>
        [Fact]
        public void Tick_Should_Trigger_Slot_Per_Pair()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Type big = Make_Ball_Group("test.big", 2000, 3, false, 0, 2, false);
            K3D_Group_Type small = Make_Ball_Group("test.small", 1000, 3, false, 0, 2, false);
            K3D_Group_Unit unit = New_Unit(core, Packs(big, small), sink);
            Start_Core(core, unit);
            int slot_big = 0;
            int slot_1 = 0;
            int slot_2 = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.big", 0, 21, "", "", "hit.big", out slot_big));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.small", 0, 22, "", "", "hit.small", out slot_1));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.small", 0, 23, "", "", "hit.small", out slot_2));
            Assert.True(unit.Set_Group_Origin(slot_2, 2500, 0, 0));
            Push_Frames(core, 1);
            Assert.Equal(4, sink.Requests.Count);
            Assert.Equal(2, sink.Count_By_Key("hit.big"));
            Assert.Equal(2, sink.Count_By_Key("hit.small"));
            core.Dispose();
        }

        /// <summary>
        /// 碰撞即毁——true 的组在结算后当场销毁并触发销毁时槽位；false 的组继续存活。
        /// </summary>
        [Fact]
        public void Tick_Should_Destroy_On_Collide_Destroy()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Type bomb = Make_Ball_Group("test.bomb", 1000, 3, false, 0, 2, true);
            K3D_Group_Type wall = Make_Ball_Group("test.wall", 1000, 3, false, 0, 2, false);
            K3D_Group_Unit unit = New_Unit(core, Packs(bomb, wall), sink);
            Start_Core(core, unit);
            int slot_bomb = 0;
            int slot_wall = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.bomb", 0, 0, "", "dead.bomb", "", out slot_bomb));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.wall", 0, 0, "", "", "", out slot_wall));
            Push_Frames(core, 1);
            Assert.False(unit.Has_Group(slot_bomb));
            Assert.True(unit.Has_Group(slot_wall));
            Assert.Equal(1, unit.Get_Group_Count());
            Assert.Single(sink.Requests);
            Assert.Equal("dead.bomb", sink.Get_Request(0).Key);
            Assert.Equal(0, sink.Get_Request(0).Source_Entity);
            core.Dispose();
        }

        /// <summary>
        /// 活跃帧区间——双方都在各自区间内才判定碰撞；区间外帧不结算。
        /// </summary>
        [Fact]
        public void Tick_Should_Respect_Active_Frame_Window()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Type sweep = Make_Ball_Group("test.sweep", 1000, 3, false, 1, 1, false);
            K3D_Group_Type target = Make_Ball_Group("test.target", 1000, 3, false, 0, 2, false);
            K3D_Group_Unit unit = New_Unit(core, Packs(sweep, target), sink);
            Start_Core(core, unit);
            int slot_sweep = 0;
            int slot_target = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.sweep", 0, 0, "", "", "hit.sweep", out slot_sweep));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.target", 0, 0, "", "", "hit.target", out slot_target));
            Push_Frames(core, 1);
            Assert.Empty(sink.Requests);
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            core.Dispose();
        }

        /// <summary>
        /// 组对台账上限——13 组两两相叠共 78 对，只结算 64 对（128 次槽位请求），其余对出声并拒结算。
        /// </summary>
        [Fact]
        public void Tick_Should_Report_Pair_Ledger_Full()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), sink);
            Start_Core(core, unit);
            for (int i = 0; i < 13; i = i + 1)
            {
                int slot = 0;
                Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "hit.key", out slot));
            }
            Push_Frames(core, 1);
            Assert.Equal(K3D_Blocks.Pair_Capacity * 2, sink.Count);
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("碰撞结算被拒 ｜ 原因=组对台账已满", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 世界原点写面——移动组原点可拉开 / 重新重合；空槽与越界写入报 false 且出声。
        /// </summary>
        [Fact]
        public void Set_Group_Origin_Should_Move_Group()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "hit.b", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 5000, 0, 0));
            Assert.Equal(5000, unit.Get_Group_Origin(slot_b).X);
            Push_Frames(core, 1);
            Assert.Empty(sink.Requests);
            Assert.True(unit.Set_Group_Origin(slot_b, 1500, 0, 0));
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            Assert.False(unit.Set_Group_Origin(3, 0, 0, 0));
            Assert.False(unit.Set_Group_Origin(9999, 0, 0, 0));
            Assert.False(unit.Set_Group_Origin(0, 0, 0, 0));
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("写世界原点被拒 ｜ 原因=槽位为空", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 无接收方——带 Key 的槽位触发一律出声（不静默丢弃）；Key 为空的槽位不触发也不出声。
        /// </summary>
        [Fact]
        public void Slot_Without_Sink_Should_Log()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), null);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "born.key", "", "", out slot));
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("槽位触发无接收方", pulled);
            int slot_quiet = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out slot_quiet));
            string after = log.Pull_Logs(out count);
            Assert.DoesNotContain("槽位触发无接收方", after);
            core.Dispose();
        }

        /// <summary>
        /// 服务保持内敛——Info 空串、空集 View 只报组数 0、不接指令、不接事件委托。
        /// </summary>
        [Fact]
        public void Service_Should_Stay_Internal()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(), null);
            Assert.Equal("#collision.group\n组数:0\n", unit.Get_View());
            Assert.Equal(string.Empty, unit.Get_Unit_Info());
            Assert.Empty(unit.Get_Command_Codes());
            Assert.Null(unit.Get_Command_Delegate(1));
            Assert.False(unit.Has_Group(0));
            Assert.False(unit.Has_Group(K3D_Blocks.Slot_Capacity + 1));
            Assert.Equal(0, unit.Get_Group_Frame(1));
            Assert.Equal(0, unit.Get_Group_Origin(1).X);
            Assert.Equal(K3D_Destroy_Result.Destroy_Not_Found, unit.Destroy_Group(0));
            Assert.Equal(K3D_Destroy_Result.Destroy_Not_Found, unit.Destroy_Group(1));
            core.Dispose();
        }

        /// <summary>
        /// 画面帧片段——活跃组按槽号升序报出组行 / 球行（世界坐标）/ 胶囊行。
        /// </summary>
        [Fact]
        public void View_Should_Report_Group_Geometry()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 1, true, 0, 0, false)), null);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 1500, 0, 0));
            string view = unit.Get_View();
            Assert.Contains("#collision.group\n组数:1\n", view);
            Assert.Contains("组:1|test.body|body|0|1|0\n", view);
            Assert.Contains("球:1|0|1500|0|0|1000\n", view);
            Assert.DoesNotContain("胶囊:", view);
            core.Dispose();
        }

        /// <summary>
        /// 装配期校验——包表 / 包 / 组类型的非法结构一律抛异常拒装。
        /// </summary>
        [Fact]
        public void Invalid_Pack_Structure_Should_Be_Rejected()
        {
            Assert.Throws<ArgumentNullException>(() => new K3D_Group_Unit(null!));
            Assert.Throws<ArgumentException>(() => new K3D_Group_Unit(new K3D_Pack[1]));
            K3D_Pack pack_a = Make_Pack(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false));
            K3D_Pack pack_dup = Make_Pack(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false));
            Assert.Throws<ArgumentException>(() => new K3D_Group_Unit(new K3D_Pack[2] { pack_a, pack_dup }));
            Assert.Throws<ArgumentException>(() => Make_Pack(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false), Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)));
            Assert.Throws<ArgumentOutOfRangeException>(() => Make_Ball_Group("test.body", 1000, 0, false, 0, 0, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => Make_Ball_Group("test.body", 1000, 3, false, 0, 3, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => Make_Ball_Group("test.body", 1000, 3, false, 2, 1, false));
            long[] bad_radius = new long[1] { -1 };
            long[] zero_positions = new long[9];
            Assert.Throws<ArgumentOutOfRangeException>(() => new K3D_Group_Type("test.body", "body", false, false, 3, false, 0, 2, bad_radius, zero_positions, Array.Empty<K3D_Capsule_Def>(), 0));
            long[] good_radius = new long[1] { 1000 };
            long[] short_positions = new long[8];
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.body", "body", false, false, 3, false, 0, 2, good_radius, short_positions, Array.Empty<K3D_Capsule_Def>(), 0));
            long[] two_radii = new long[2] { 1000, 500 };
            long[] two_ball_positions = new long[18];
            K3D_Capsule_Def[] bad_capsule_index = new K3D_Capsule_Def[1];
            bad_capsule_index[0] = new K3D_Capsule_Def(0, 2);
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.body", "body", false, false, 3, false, 0, 2, two_radii, two_ball_positions, bad_capsule_index, 0));
            K3D_Capsule_Def[] bad_capsule_radius = new K3D_Capsule_Def[1];
            bad_capsule_radius[0] = new K3D_Capsule_Def(0, 1);
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.body", "body", false, false, 3, false, 0, 2, two_radii, two_ball_positions, bad_capsule_radius, 0));
        }
        /// <summary>
        /// 上界半径——派生值取所有帧所有球「局部位置 L1 模长 + 球半径」的最大值。
        /// </summary>
        [Fact]
        public void Bound_Radius_Should_Cover_All_Frames()
        {
            long[] radii = new long[1] { 1000 };
            long[] positions = new long[6] { 300, 400, 0, -1000, 0, 500 };
            K3D_Group_Type type = new K3D_Group_Type("test.bound", "body", false, false, 2, false, 0, 1, radii, positions, Array.Empty<K3D_Capsule_Def>(), 0);
            Assert.Equal(2500, type.Bound_Radius);
        }
        /// <summary>
        /// 上界筛不误杀——球偏离局部原点的组，只要原点距在上界和之内仍被窄相位检出。
        /// </summary>
        [Fact]
        public void Tick_Should_Still_Hit_When_Ball_Offset_From_Origin()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Type a = Make_Ball_Group("test.a", 1000, 2, false, 0, 1, false);
            long[] radii = new long[1] { 1000 };
            long[] positions = new long[6] { 5000, 0, 0, 5000, 0, 0 };
            K3D_Group_Type b = new K3D_Group_Type("test.b", "body", false, false, 2, false, 0, 1, radii, positions, Array.Empty<K3D_Capsule_Def>(), 0);
            K3D_Group_Unit unit = New_Unit(core, Packs(a, b), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "hit.b", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, -5000, 0, 0));
            Push_Frames(core, 1);
            Assert.Equal(1, sink.Count_By_Key("hit.a"));
            Assert.Equal(1, sink.Count_By_Key("hit.b"));
            core.Dispose();
        }
        /// <summary>
        /// 台账清除——清该槽涉及的条目后该槽对可再次结算；越界槽号返回 0 并出声。
        /// </summary>
        [Fact]
        public void Clear_Pair_Records_Should_Enable_Resettle()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 4, false, 0, 3, false)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "hit.b", out slot_b));
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            Assert.Equal(1, unit.Clear_Pair_Records(slot_a));
            Assert.Equal(0, unit.Clear_Pair_Records(slot_b));
            Push_Frames(core, 1);
            Assert.Equal(4, sink.Requests.Count);
            Assert.Equal(2, sink.Count_By_Key("hit.a"));
            Assert.Equal(0, unit.Clear_Pair_Records(0));
            Assert.Equal(0, unit.Clear_Pair_Records(K3D_Blocks.Slot_Capacity + 1));
            core.Dispose();
        }
        /// <summary>
        /// 接触点与方向——球 × 球命中的接触点取两球心中点；方向从带事件方指向被命中方（双向触发各得反向）。
        /// </summary>
        [Fact]
        public void Tick_Should_Carry_Contact_And_Direction()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 51, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 52, "", "", "hit.b", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            Push_Frames(core, 1);
            Assert.Equal(2, sink.Requests.Count);
            Assert.Equal(500, sink.Get_Request(0).Contact_X);
            Assert.Equal(1000, sink.Get_Request(0).Dir_X);
            Assert.Equal(500, sink.Get_Request(1).Contact_X);
            Assert.Equal(-1000, sink.Get_Request(1).Dir_X);
            core.Dispose();
        }
        /// <summary>
        /// 质量——构造期接受 0 及正数并保留；负数抛 ArgumentOutOfRangeException。
        /// </summary>
        [Fact]
        public void Mass_Should_Reject_Negative()
        {
            long[] radii = new long[1] { 1000 };
            long[] positions = new long[3];
            K3D_Group_Type type = new K3D_Group_Type("test.mass", "body", true, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), 2500);
            Assert.Equal(2500, type.Mass);
            Assert.Throws<ArgumentOutOfRangeException>(() => new K3D_Group_Type("test.mass", "body", true, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), -1));
        }

        /// <summary>
        /// 胶囊组形态约束——多球 / 多胶囊 / 动量体双球不直立 一律构造期拒装。
        /// </summary>
        [Fact]
        public void Group_Shape_Should_Reject_Invalid_Forms()
        {
            long[] three_radii = new long[3] { 1000, 1000, 1000 };
            long[] three_positions = new long[9];
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.form3", "body", false, false, 1, true, 0, 0, three_radii, three_positions, Array.Empty<K3D_Capsule_Def>(), 0));
            long[] two_radii = new long[2] { 1000, 1000 };
            long[] two_positions = new long[6];
            K3D_Capsule_Def[] two_capsules = new K3D_Capsule_Def[2];
            two_capsules[0] = new K3D_Capsule_Def(0, 1);
            two_capsules[1] = new K3D_Capsule_Def(0, 1);
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.form2c", "body", false, false, 1, true, 0, 0, two_radii, two_positions, two_capsules, 0));
            K3D_Capsule_Def[] one_capsule = new K3D_Capsule_Def[1];
            one_capsule[0] = new K3D_Capsule_Def(0, 1);
            long[] flat_positions = new long[6] { 0, 0, 0, 1000, 0, 0 };
            Assert.Throws<ArgumentException>(() => new K3D_Group_Type("test.tilt", "body", true, false, 1, true, 0, 0, two_radii, flat_positions, one_capsule, 1000));
        }

        /// <summary>
        /// 动量推进——贴地位移用旧速度 + 摩擦减速；离地重力加速；只对质量 &gt; 0 的槽生效。
        /// </summary>
        [Fact]
        public void Advance_Motion_Should_Move_And_Apply_Gravity()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            long[] radii = new long[2] { 500, 500 };
            long[] positions = new long[6] { 0, 0, 500, 0, 0, 1500 };
            K3D_Capsule_Def[] capsule = new K3D_Capsule_Def[1];
            capsule[0] = new K3D_Capsule_Def(0, 1);
            K3D_Group_Type body = new K3D_Group_Type("test.upright", "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000, 0, 0, 100, 0, 0);
            K3D_Group_Unit unit = New_Unit(core, Packs(body), sink);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 100);
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.upright", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 10000;
            Push_Frames(core, 1);
            Assert.Equal(660, unit.Get_Group_Origin(slot).X);
            Assert.Equal(0, unit.Get_Group_Origin(slot).Z);
            long vx_after = core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1];
            Assert.True(vx_after < 10000);
            Assert.True(vx_after > 0);
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 10000));
            core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1] = 0;
            Push_Frames(core, 1);
            Assert.Equal(-156, core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1]);
            core.Dispose();
        }

        /// <summary>
        /// Isqrt——查表 + 定点线性插值：近似结果落在正确量级且单调。
        /// </summary>
        [Fact]
        public void K3D_Math_Isqrt_Should_Be_Approximate()
        {
            Assert.Equal(0, K3D_Math.Isqrt(0));
            Assert.Equal(0, K3D_Math.Isqrt(-1));
            long r1 = K3D_Math.Isqrt(1000000);
            Assert.True(r1 >= 990 && r1 <= 1000);
            long r2 = K3D_Math.Isqrt(4000000);
            Assert.True(r2 >= 1990 && r2 <= 2000);
            Assert.True(K3D_Math.Isqrt(1000001) >= r1);
        }
        /// <summary>
        /// 速度块——清槽把速度三块归零。
        /// </summary>
        [Fact]
        public void Velocity_Blocks_Should_Zero_On_Clear_Slot()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 1, true, 0, 0, false)), sink);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out slot));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 5000;
            core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1] = 6000;
            core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1] = 7000;
            Assert.Equal(K3D_Destroy_Result.Destroy_OK, unit.Destroy_Group(slot));
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1]);
            core.Dispose();
        }

        /// <summary>
        /// 位置修正——体积碰撞对按质量反比分摊穿透深度（质量 4:1 → 轻方 4/5、重方 1/5）；法线 A 指向 B；不影响 Y / Z。
        /// </summary>
        [Fact]
        public void Fix_Position_Should_Split_Penetration_By_Mass()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 4000)), null);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            Push_Frames(core, 1);
            Assert.InRange(unit.Get_Group_Origin(slot_a).X, -830, -780);
            Assert.InRange(unit.Get_Group_Origin(slot_b).X, 1180, 1220);
            Assert.Equal(0, unit.Get_Group_Origin(slot_a).Y);
            Assert.Equal(0, unit.Get_Group_Origin(slot_a).Z);
            core.Dispose();
        }

        /// <summary>
        /// 动量交换——恢复系数 e = 0.2（Fermi_Restitution）：等质量对撞后各自反弹（v_a = −200 · v_b = +200），位置各让一半。
        /// </summary>
        [Fact]
        public void Exchange_Momentum_Should_Bounce_Equal_Mass_Head_On()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 1000)), null);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1] = 1000;
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_b - 1] = -1000;
            Push_Frames(core, 1);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1], -210, -190);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_b - 1], 190, 210);
            Assert.InRange(unit.Get_Group_Origin(slot_a).X, -530, -470);
            Assert.InRange(unit.Get_Group_Origin(slot_b).X, 1470, 1530);
            core.Dispose();
        }
        /// <summary>
        /// 弹性系数 e = 0.2——等质量撞击静止靶：碰后 v_a = 400 · v_b = 600（相对分离速度 = 0.2 × 接近速度 1000）。
        /// </summary>
        [Fact]
        public void Exchange_Momentum_Should_Keep_Relative_Separation_At_Restitution()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 1000)), null);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1] = 1000;
            Push_Frames(core, 1);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1], 390, 410);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_b - 1], 590, 610);
            core.Dispose();
        }

        /// <summary>
        /// 动量交换——质量 0 = 不可推动：其速度与位置不变，可推动方法向相对速度按 e 反弹（−1000 → +200）并全量让位。
        /// </summary>
        [Fact]
        public void Momentum_Should_Not_Move_Immovable()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.fixed", 1000, 0), Make_Solid_Group("test.body", 1000, 1000)), null);
            Start_Core(core, unit);
            int slot_fixed = 0;
            int slot_body = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.fixed", 0, 0, "", "", "", out slot_fixed));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 0, "", "", "", out slot_body));
            Assert.True(unit.Set_Group_Origin(slot_body, 1000, 0, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_body - 1] = -1000;
            Push_Frames(core, 1);
            Assert.Equal(0, unit.Get_Group_Origin(slot_fixed).X);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_fixed - 1]);
            Assert.InRange(unit.Get_Group_Origin(slot_body).X, 1990, 2015);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_body - 1], 190, 210);
            core.Dispose();
        }

        /// <summary>
        /// 分离态无冲量——相对速度沿法线非负时不改速度；位置修正照常（穿透仍按质量分摊）。
        /// </summary>
        [Fact]
        public void Momentum_Should_Skip_Separating_Pair()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 1000)), null);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1] = -1000;
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_b - 1] = 1000;
            Push_Frames(core, 1);
            Assert.Equal(-1000, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_a - 1]);
            Assert.Equal(1000, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot_b - 1]);
            Assert.InRange(unit.Get_Group_Origin(slot_a).X, -530, -470);
            Assert.InRange(unit.Get_Group_Origin(slot_b).X, 1470, 1530);
            core.Dispose();
        }

        /// <summary>
        /// 统一发事件——事件顺序 = 槽号升序 + 槽内 Key Ordinal 升序；体积碰撞为 false 的组位置不被修正。
        /// </summary>
        [Fact]
        public void Hit_Events_Should_Be_Ordered_By_Slot()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.body", 1000, 3, false, 0, 2, false)), sink);
            Start_Core(core, unit);
            int slot_1 = 0;
            int slot_2 = 0;
            int slot_3 = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 10, "", "", "hit.1", out slot_1));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 20, "", "", "hit.2", out slot_2));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 30, "", "", "hit.3", out slot_3));
            Push_Frames(core, 1);
            Assert.Equal(6, sink.Requests.Count);
            Assert.Equal(10, sink.Get_Request(0).Source_Entity);
            Assert.Equal(20, sink.Get_Request(0).Target_Entity);
            Assert.Equal(10, sink.Get_Request(1).Source_Entity);
            Assert.Equal(30, sink.Get_Request(1).Target_Entity);
            Assert.Equal(20, sink.Get_Request(2).Source_Entity);
            Assert.Equal(10, sink.Get_Request(2).Target_Entity);
            Assert.Equal(20, sink.Get_Request(3).Source_Entity);
            Assert.Equal(30, sink.Get_Request(3).Target_Entity);
            Assert.Equal(30, sink.Get_Request(4).Source_Entity);
            Assert.Equal(10, sink.Get_Request(4).Target_Entity);
            Assert.Equal(30, sink.Get_Request(5).Source_Entity);
            Assert.Equal(20, sink.Get_Request(5).Target_Entity);
            Assert.Equal(0, unit.Get_Group_Origin(slot_1).X);
            Assert.Equal(0, unit.Get_Group_Origin(slot_2).X);
            Assert.Equal(0, unit.Get_Group_Origin(slot_3).X);
            core.Dispose();
        }

        /// <summary>
        /// 碰撞即毁处置在统一发事件之后——炸弹同时压到两个目标：两个目标都收到碰撞槽位，炸弹随后销毁。
        /// </summary>
        [Fact]
        public void Collide_Destroy_Should_Raise_All_Pair_Hit_Events()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Type bomb = Make_Ball_Group("test.bomb", 1000, 3, false, 0, 2, true);
            K3D_Group_Type wall = Make_Ball_Group("test.wall", 1000, 3, false, 0, 2, false);
            K3D_Group_Unit unit = New_Unit(core, Packs(bomb, wall), sink);
            Start_Core(core, unit);
            int slot_bomb = 0;
            int slot_wall_1 = 0;
            int slot_wall_2 = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.bomb", 0, 0, "", "dead.bomb", "", out slot_bomb));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.wall", 0, 0, "", "", "hit.wall", out slot_wall_1));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.wall", 0, 0, "", "", "hit.wall", out slot_wall_2));
            Assert.True(unit.Set_Group_Origin(slot_wall_1, -1500, 0, 0));
            Assert.True(unit.Set_Group_Origin(slot_wall_2, 1500, 0, 0));
            Push_Frames(core, 1);
            Assert.False(unit.Has_Group(slot_bomb));
            Assert.True(unit.Has_Group(slot_wall_1));
            Assert.True(unit.Has_Group(slot_wall_2));
            Assert.Equal(2, sink.Count_By_Key("hit.wall"));
            Assert.Equal(1, sink.Count_By_Key("dead.bomb"));
            core.Dispose();
        }
        /// <summary>
        /// 方向写入——槽号越界或空槽拒绝；合法写入后方向块可读，速度块不被清零；(0, 0) = 无输入。
        /// </summary>
        [Fact]
        public void Set_Group_Move_Dir_Should_Validate_And_Keep_Velocity()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Walker_Group("test.walker")), null);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.walker", 0, 0, "", "", "", out slot));
            Assert.False(unit.Set_Group_Move_Dir(0, 1000, 0));
            Assert.False(unit.Set_Group_Move_Dir(K3D_Blocks.Slot_Capacity + 1, 1000, 0));
            Assert.False(unit.Set_Group_Move_Dir(2, 1000, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 7777;
            Assert.True(unit.Set_Group_Move_Dir(slot, 600, 800));
            Assert.Equal(600, core.Data.Get_Int(K3D_Blocks.Slot_Move_Dir_X)[slot - 1]);
            Assert.Equal(800, core.Data.Get_Int(K3D_Blocks.Slot_Move_Dir_Y)[slot - 1]);
            Assert.Equal(7777, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.True(unit.Set_Group_Move_Dir(slot, 0, 0));
            Assert.Equal(0, core.Data.Get_Int(K3D_Blocks.Slot_Move_Dir_X)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Int(K3D_Blocks.Slot_Move_Dir_Y)[slot - 1]);
            core.Dispose();
        }
        /// <summary>
        /// 方向推进——方向 (1, 0) 写入后位置沿 +X 推进；方向清回 (0, 0) 后无输入（摩擦减速至停）。
        /// </summary>
        [Fact]
        public void Advance_Motion_Should_Follow_Move_Dir_Then_Coast()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Walker_Group("test.walker")), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 1000);
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.walker", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            Assert.True(unit.Set_Group_Move_Dir(slot, 1000, 0));
            Push_Frames(core, 10);
            Assert.True(unit.Get_Group_Origin(slot).X > 500);
            Assert.Equal(500, unit.Get_Group_Origin(slot).Y);
            Assert.True(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] > 0);
            Assert.True(unit.Set_Group_Move_Dir(slot, 0, 0));
            Push_Frames(core, 60);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            core.Dispose();
        }
        /// <summary>
        /// 构造可移动的直立胶囊组类型——双球单胶囊 · 质量 1000 · 功率 1e10 · 加速度上限 4e6 · 摩擦 1000 · 停速 1000。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <param name="friction_mu">行走阻力系数 μ（千分比 · 缺省 1000 = 1.0）。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Walker_Group(string key, long friction_mu = 1000)
        {
            long[] radii = new long[2] { 500, 500 };
            long[] positions = new long[6] { 0, 0, 500, 0, 0, 1500 };
            K3D_Capsule_Def[] capsule = new K3D_Capsule_Def[1];
            capsule[0] = new K3D_Capsule_Def(0, 1);
            return new K3D_Group_Type(key, "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000, 10000000000, 4000000, friction_mu, 0, 0);
        }

        /// <summary>
        /// 构造费米靶组类型——单球 · 无驱动（Power / Max_Force = 0）· 质量与摩擦给定。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <param name="radius">球半径（千分位定点）。</param>
        /// <param name="mass">质量（千分位定点）。</param>
        /// <param name="friction_mu">行走阻力系数 μ（千分比）。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Target_Group(string key, long radius, long mass, long friction_mu)
        {
            long[] radii = new long[1] { radius };
            long[] positions = new long[3];
            return new K3D_Group_Type(key, "target", true, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), mass, 0, 0, friction_mu);
        }

        /// <summary>
        /// 测试包表——单个包"pack.a"装给定组类型。
        /// </summary>
        /// <param name="groups">组类型集。</param>
        /// <returns>包表。</returns>
        private static K3D_Pack[] Packs(params K3D_Group_Type[] groups)
        {
            K3D_Pack[] packs = new K3D_Pack[1];
            packs[0] = new K3D_Pack("pack.a", groups);
            return packs;
        }

        /// <summary>
        /// 构造单包——"pack.a" 装给定组类型。
        /// </summary>
        /// <param name="groups">组类型集。</param>
        /// <returns>包。</returns>
        private static K3D_Pack Make_Pack(params K3D_Group_Type[] groups)
        {
            return new K3D_Pack("pack.a", groups);
        }

        /// <summary>
        /// 构造单球组类型——球位于局部原点、全帧不动、无胶囊关系。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <param name="radius">球半径（千分位定点）。</param>
        /// <param name="frame_count">帧数。</param>
        /// <param name="loop">循环标志。</param>
        /// <param name="active_start">活跃帧起点。</param>
        /// <param name="active_end">活跃帧终点。</param>
        /// <param name="collide_destroy">碰撞即毁标志。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Ball_Group(
            string key,
            long radius,
            int frame_count,
            bool loop,
            int active_start,
            int active_end,
            bool collide_destroy)
        {
            long[] radii = new long[1] { radius };
            long[] positions = new long[frame_count * 3];
            return new K3D_Group_Type(key, "body", false, collide_destroy, frame_count, loop, active_start, active_end, radii, positions, Array.Empty<K3D_Capsule_Def>(), 0);
        }

        /// <summary>
        /// 构造体积碰撞单球组类型——球位于局部原点、单帧循环、质量给定。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <param name="radius">球半径（千分位定点）。</param>
        /// <param name="mass">质量（千分位定点 · 0 = 不可推动）。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Solid_Group(string key, long radius, long mass)
        {
            long[] radii = new long[1] { radius };
            long[] positions = new long[3];
            return new K3D_Group_Type(key, "body", true, false, 1, true, 0, 0, radii, positions, Array.Empty<K3D_Capsule_Def>(), mass);
        }

        /// <summary>
        /// 建一个已装配未启动的内核——首态类型已登记。
        /// </summary>
        /// <returns>内核实例。</returns>
        private static K_Core New_Core()
        {
            return Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_k3d", Probe_State.Key),
                Register_Types);
        }

        /// <summary>
        /// 建一个已绑数据区与内核入口的 3D 判定组服务——块按规格开辟。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="packs">包表。</param>
        /// <param name="sink">槽位接收方；null 表示不绑定。</param>
        /// <returns>3D 判定组服务实例。</returns>
        private static K3D_Group_Unit New_Unit(K_Core core, K3D_Pack[] packs, K3D_Slot_Sink? sink)
        {
            K3D_Block_Spec[] specs = K3D_Group_Unit.Get_Block_Spec();
            for (int i = 0; i < specs.Length; i = i + 1)
            {
                if (specs[i].Is_String == true)
                {
                    core.Data.Add_Block_Str(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else if (specs[i].Is_Long == true)
                {
                    core.Data.Add_Block_Long(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else
                {
                    core.Data.Add_Block_Int(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
            }
            K3D_Group_Unit unit = new K3D_Group_Unit(packs);
            unit.Bind_Data(core.Data);
            unit.Bind_Core(core);
            if (sink != null)
            {
                unit.Bind_Sink(sink);
            }
            return unit;
        }

        /// <summary>
        /// 把服务注册进内核并启动。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="unit">3D 判定组服务。</param>
        private static void Start_Core(K_Core core, K3D_Group_Unit unit)
        {
            Assert.NotNull(core.Create_For_Test(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
        }

        /// <summary>
        /// 推 n 帧空帧并等待排空。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="count">帧数。</param>
        private static void Push_Frames(K_Core core, int count)
        {
            Frame_Row[] rows = new Frame_Row[count];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));
        }

        /// <summary>
        /// 登记本测试用到的单元类型。
        /// </summary>
        /// <param name="session">会话（注册表所在）。</param>
        private static void Register_Types(KRT_Session session)
        {
            session.Register_State(Probe_State.Key, (I_Core core) => new Probe_State());
        }

        /// <summary>
        /// 等待池排空——待执行数归零且已有帧执行过。
        /// </summary>
        /// <param name="core">内核实例。</param>
        /// <param name="timeout_ms">超时毫秒。</param>
        /// <returns>排空返回 true。</returns>
        private static bool Wait_For_Drain(K_Core core, int timeout_ms)
        {
            int waited = 0;
            while (waited < timeout_ms)
            {
                if (core.Pending_Count == 0 && core.Frame_Index >= 0)
                {
                    Thread.Sleep(20);
                    if (core.Pending_Count == 0)
                    {
                        return true;
                    }
                }
                Thread.Sleep(10);
                waited = waited + 10;
            }
            return false;
        }

        /// <summary>
        /// 事件接收方替身——按序捕获全部事件载荷。
        /// </summary>
        private sealed class Capture_Sink : K3D_Slot_Sink
        {
            /// <summary>
            /// 捕获的事件序列。
            /// </summary>
            private readonly List<KEV_Event> _requests;

            /// <summary>
            /// 构造空替身。
            /// </summary>
            public Capture_Sink()
            {
                _requests = new List<KEV_Event>();
            }

            /// <summary>
            /// 捕获的事件数。
            /// </summary>
            public int Count
            {
                get
                {
                    return _requests.Count;
                }
            }

            /// <summary>
            /// 全部捕获事件（按发生顺序）。
            /// </summary>
            public IReadOnlyList<KEV_Event> Requests
            {
                get
                {
                    return _requests;
                }
            }

            /// <summary>
            /// 取第 i 条捕获事件——越界返回默认值。
            /// </summary>
            /// <param name="index">序号。</param>
            /// <returns>事件载荷。</returns>
            public KEV_Event Get_Request(int index)
            {
                return _requests[index];
            }

            /// <summary>
            /// 统计某 Key 的事件数。
            /// </summary>
            /// <param name="key">事件 Key。</param>
            /// <returns>命中条数。</returns>
            public int Count_By_Key(string key)
            {
                int count = 0;
                for (int i = 0; i < _requests.Count; i = i + 1)
                {
                    if (string.Equals(_requests[i].Key, key, StringComparison.Ordinal) == true)
                    {
                        count = count + 1;
                    }
                }
                return count;
            }

            /// <summary>
            /// 接收事件载荷——只记账。
            /// </summary>
            /// <param name="e">事件载荷。</param>
            public void On_Slot(KEV_Event e)
            {
                _requests.Add(e);
            }
        }

        /// <summary>
        /// 首态替身——不换人。
        /// </summary>
        private sealed class Probe_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键。
            /// </summary>
            public const string Key = "test.k3d_state";

            /// <summary>
            /// 实例号。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号。
            /// </summary>
            private int _type_id;

            /// <summary>
            /// 单元类型键。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return Key;
                }
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Probe_K3D_State";
                }
            }

            /// <summary>
            /// 实例号。
            /// </summary>
            public int Unit_ID
            {
                get
                {
                    return _unit_id;
                }
            }

            /// <summary>
            /// 类型号。
            /// </summary>
            public int Type_ID
            {
                get
                {
                    return _type_id;
                }
            }

            /// <summary>
            /// 写入实例身份。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }

            /// <summary>
            /// 无指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 空转。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }
        /// <summary>
        /// 模板派生组类型——Radius + Height → 双球单胶囊直立形态（下球心 (0,0,R) · 上球心 (0,0,R+H) · Bound_Radius = H + 2R）。
        /// </summary>
        [Fact]
        public void Build_Entity_Type_Should_Derive_From_Template()
        {
            KE_Entity_Template template = new KE_Entity_Template("test.hero", "tg.unit", 500, "walk", 1000);
            K3D_Group_Type type = K3D_Group_Type.Build_Entity_Type("test.hero", template, 1000);
            Assert.Equal(2, type.Ball_Count);
            Assert.Single(type.Capsules);
            Assert.Equal(500, type.Ball_Radii[0]);
            Assert.Equal(500, type.Ball_Radii[1]);
            Assert.Equal(0, type.Ball_Local_Positions[0]);
            Assert.Equal(0, type.Ball_Local_Positions[1]);
            Assert.Equal(500, type.Ball_Local_Positions[2]);
            Assert.Equal(0, type.Ball_Local_Positions[3]);
            Assert.Equal(0, type.Ball_Local_Positions[4]);
            Assert.Equal(1500, type.Ball_Local_Positions[5]);
            Assert.Equal(2000, type.Bound_Radius);
            Assert.Equal(1000, type.Mass);
            Assert.Equal(500, type.Tilt_Ratio);
        }
        /// <summary>
        /// 贴地倾斜——斜坡上贴地胶囊向法线偏移（上球 X 变小）；倾斜 0 保持直立。
        /// </summary>
        [Fact]
        public void Tilt_Should_Lean_Upright_Capsule_On_Slope()
        {
            K_Core core = New_Core();
            long[] radii = new long[2] { 500, 500 };
            long[] positions = new long[6] { 0, 0, 500, 0, 0, 1500 };
            K3D_Capsule_Def[] capsule = new K3D_Capsule_Def[1];
            capsule[0] = new K3D_Capsule_Def(0, 1);
            K3D_Group_Type lean = new K3D_Group_Type("test.lean", "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000);
            K3D_Group_Type upright = new K3D_Group_Type("test.straight", "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000, 0, 0, 0, 0, 0);
            K3D_Group_Unit unit = New_Unit(core, Packs(lean, upright), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 100000);
            for (int vx = 0; vx <= 20; vx = vx + 1)
            {
                for (int vy = 0; vy <= 20; vy = vy + 1)
                {
                    local.Set_Vertex_Height(vx, vy, vx * 50000);
                }
            }
            unit.Bind_Map(local);
            int slot_lean = 0;
            int slot_upright = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.lean", 0, 0, "", "", "", out slot_lean));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.straight", 0, 0, "", "", "", out slot_upright));
            Assert.True(unit.Set_Group_Origin(slot_lean, 100000, 100000, 50000));
            Assert.True(unit.Set_Group_Origin(slot_upright, 100000, 100000, 50000));
            long lx0 = 0;
            long ly0 = 0;
            long lz0 = 0;
            long lx1 = 0;
            long ly1 = 0;
            long lz1 = 0;
            long sx0 = 0;
            long sx1 = 0;
            Read_View_Balls(unit.Get_View(), slot_lean, slot_upright, out lx0, out ly0, out lz0, out lx1, out ly1, out lz1, out sx0, out sx1);
            Assert.Equal(100000, sx0);
            Assert.Equal(100000, sx1);
            Assert.True(lx0 < 100000);
            Assert.True(lx1 < lx0);
            Assert.True(lz1 > lz0);
            Assert.Equal(100000, ly0);
            Assert.Equal(100000, ly1);
            core.Dispose();
        }
        /// <summary>
        /// 从画面帧片段中取两组的球坐标——仅测试用。
        /// </summary>
        /// <param name="view">画面帧片段。</param>
        /// <param name="slot_lean">倾斜组的槽号。</param>
        /// <param name="slot_upright">直立组的槽号。</param>
        /// <param name="lx0">倾斜组下球 X。</param>
        /// <param name="ly0">倾斜组下球 Y。</param>
        /// <param name="lz0">倾斜组下球 Z。</param>
        /// <param name="lx1">倾斜组上球 X。</param>
        /// <param name="ly1">倾斜组上球 Y。</param>
        /// <param name="lz1">倾斜组上球 Z。</param>
        /// <param name="sx0">直立组下球 X。</param>
        /// <param name="sx1">直立组上球 X。</param>
        private static void Read_View_Balls(
            string view,
            int slot_lean,
            int slot_upright,
            out long lx0,
            out long ly0,
            out long lz0,
            out long lx1,
            out long ly1,
            out long lz1,
            out long sx0,
            out long sx1)
        {
            lx0 = 0;
            ly0 = 0;
            lz0 = 0;
            lx1 = 0;
            ly1 = 0;
            lz1 = 0;
            sx0 = 0;
            sx1 = 0;
            string[] lines = view.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string[] f = lines[i].Split('|');
                if (f.Length < 6)
                {
                    continue;
                }
                if (f[0] == "球:" + slot_lean.ToString())
                {
                    if (f[1] == "0")
                    {
                        lx0 = long.Parse(f[2]);
                        ly0 = long.Parse(f[3]);
                        lz0 = long.Parse(f[4]);
                    }
                    else
                    {
                        lx1 = long.Parse(f[2]);
                        ly1 = long.Parse(f[3]);
                        lz1 = long.Parse(f[4]);
                    }
                }
                else if (f[0] == "球:" + slot_upright.ToString())
                {
                    if (f[1] == "0")
                    {
                        sx0 = long.Parse(f[2]);
                    }
                    else
                    {
                        sx1 = long.Parse(f[2]);
                    }
                }
            }
        }

        /// <summary>
        /// 静止分支——缓坡（tanθ 在 μ 与 μ_s 之间）上静止不下滑：静摩擦门槛挡住（速度与位置均不变）。
        /// </summary>
        [Fact]
        public void Static_Branch_Should_Hold_On_Gentle_Slope()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Static_Body("test.hold")), null);
            KSM_Map_Local slope = Make_Slope_Map(12);
            long slope_x = 0;
            long slope_y = 0;
            slope.Get_Ground_Slope(500, 500, out slope_x, out slope_y);
            Assert.Equal(120, slope_x);
            unit.Bind_Map(slope);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.hold", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 60));
            Push_Frames(core, 30);
            K3D_Point at = unit.Get_Group_Origin(slot);
            Assert.Equal(500, at.X);
            Assert.Equal(500, at.Y);
            Assert.Equal(60, at.Z);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1]);
            core.Dispose();
        }

        /// <summary>
        /// 静止分支——陡坡（tanθ 超过 μ_s）上重力切向大于最大静摩擦 → 起步下滑（首帧给初速度）。
        /// </summary>
        [Fact]
        public void Static_Branch_Should_Slide_On_Steep_Slope()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Static_Body("test.slide")), null);
            unit.Bind_Map(Make_Slope_Map(100));
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.slide", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 1500, 500, 750));
            Push_Frames(core, 1);
            Assert.True(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] < 0);
            Push_Frames(core, 1);
            Assert.True(unit.Get_Group_Origin(slot).X < 1500);
            core.Dispose();
        }

        /// <summary>
        /// 运动分支——无外力无摩擦（能量零变动）时自由滑行：速度矢量不被改写（长跑不漂移）。
        /// </summary>
        [Fact]
        public void Motion_Branch_Should_Glide_Without_Rewrite()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Glide_Body("test.glide")), null);
            unit.Bind_Map(new KSM_Map_Local(20, 20, 1000));
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.glide", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 7777;
            Push_Frames(core, 10);
            Assert.Equal(7777, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Z)[slot - 1]);
            Assert.Equal(1740, unit.Get_Group_Origin(slot).X);
            core.Dispose();
        }

        /// <summary>
        /// 运动分支——矢量步：垂直输入只转向不减速（v' = v + a × 16 / 1000 · 模由矢量自身得出）。
        /// </summary>
        [Fact]
        public void Motion_Branch_Should_Turn_On_Perpendicular_Input()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Walker_Group("test.turn", 0)), null);
            unit.Bind_Map(new KSM_Map_Local(20, 20, 1000));
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.turn", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 10000;
            Assert.True(unit.Set_Group_Move_Dir(slot, 0, 1000));
            Push_Frames(core, 1);
            Assert.Equal(10000, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1], 15800, 16200);
            core.Dispose();
        }

        /// <summary>
        /// 运动分支——矢量步：反向输入一帧穿零反向（功-能天然制动 · 不设刹停判据）。
        /// </summary>
        [Fact]
        public void Motion_Branch_Should_Reverse_On_Opposite_Input()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Walker_Group("test.reverse", 0)), null);
            unit.Bind_Map(new KSM_Map_Local(20, 20, 1000));
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.reverse", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 10000;
            Assert.True(unit.Set_Group_Move_Dir(slot, -1000, 0));
            Push_Frames(core, 1);
            Assert.InRange(core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1], -6200, -5800);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            core.Dispose();
        }

        /// <summary>
        /// 注入动量——缓冲块落盘：Δv = J × 1000 / Mass（同帧 [4] 写速度块 · 下帧生效）；空槽 / 越界拒。
        /// </summary>
        [Fact]
        public void Append_Inject_Should_Apply_Velocity_After_Tick()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Static_Body("test.push")), null);
            unit.Bind_Map(new KSM_Map_Local(20, 20, 1000));
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.push", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 500, 500, 0));
            Assert.False(unit.Append_Inject(0, 1000, 0, 0));
            Assert.False(unit.Append_Inject(999, 1000, 0, 0));
            Assert.True(unit.Append_Inject(slot, 5000, 0, 0));
            Push_Frames(core, 1);
            Assert.Equal(5000, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            core.Dispose();
        }

        /// <summary>
        /// 定点运算性能——单帧能量账量级（Int128 乘除 + Isqrt）：20 万轮在预算内完成。
        /// </summary>
        [Fact]
        public void Fixed_Point_Motion_Math_Should_Be_Fast()
        {
            Stopwatch watch = Stopwatch.StartNew();
            long total = 0;
            for (int i = 1; i <= 200000; i = i + 1)
            {
                Int128 v2 = (Int128)i * i;
                long v = K3D_Math.Isqrt((long)v2);
                Int128 dv2 = (Int128)2 * 1000000 * (i % 7) - (Int128)2 * 100000 * 16 / 1000;
                long v_next = K3D_Math.Isqrt((long)(v2 + dv2));
                total = total + v + v_next;
            }
            watch.Stop();
            Assert.True(total > 0);
            Assert.True(watch.ElapsedMilliseconds < 2000, "20 万轮耗时 " + watch.ElapsedMilliseconds.ToString() + " ms");
        }

        /// <summary>
        /// 构造静止门槛用组类型——质量 1000 · 无驱动（Power / Max_Force 均 0）· 摩擦 100。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Static_Body(string key)
        {
            long[] radii = new long[2] { 500, 500 };
            long[] positions = new long[6] { 0, 0, 500, 0, 0, 1500 };
            K3D_Capsule_Def[] capsule = new K3D_Capsule_Def[1];
            capsule[0] = new K3D_Capsule_Def(0, 1);
            return new K3D_Group_Type(key, "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000, 0, 0, 100, 0, 0);
        }

        /// <summary>
        /// 构造自由滑行用组类型——质量 1000 · 无驱动 · 无摩擦。
        /// </summary>
        /// <param name="key">组键。</param>
        /// <returns>组类型。</returns>
        private static K3D_Group_Type Make_Glide_Body(string key)
        {
            long[] radii = new long[2] { 500, 500 };
            long[] positions = new long[6] { 0, 0, 500, 0, 0, 1500 };
            K3D_Capsule_Def[] capsule = new K3D_Capsule_Def[1];
            capsule[0] = new K3D_Capsule_Def(0, 1);
            return new K3D_Group_Type(key, "body", true, false, 1, true, 0, 0, radii, positions, capsule, 1000, 0, 0, 0, 0, 0);
        }

        /// <summary>
        /// 构造沿 X 的斜坡地图——格距 100 · 顶点高度 = vx × step（坡度 = step × 10 千分比）。
        /// </summary>
        /// <param name="step">每格 X 的顶点高度增量（千分位定点）。</param>
        /// <returns>地图。</returns>
        private static KSM_Map_Local Make_Slope_Map(int step)
        {
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 100);
            for (int vx = 0; vx <= 20; vx = vx + 1)
            {
                for (int vy = 0; vy <= 20; vy = vy + 1)
                {
                    local.Set_Vertex_Height(vx, vy, vx * step);
                }
            }
            return local;
        }

        /// <summary>
        /// 费米 × 费米——每帧解算（不入台账 · 不发事件）：分离后叠回去，下一帧再次分离。
        /// </summary>
        [Fact]
        public void Fermi_Pair_Should_Settle_Every_Frame()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 1000)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            Push_Frames(core, 1);
            Assert.InRange(unit.Get_Group_Origin(slot_a).X, -530, -470);
            Assert.InRange(unit.Get_Group_Origin(slot_b).X, 1470, 1530);
            Assert.Empty(sink.Requests);
            Assert.Equal(0, core.Data.Get_Int(K3D_Blocks.Pair_Count)[0]);
            Assert.True(unit.Set_Group_Origin(slot_a, 0, 0, 0));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            Push_Frames(core, 1);
            Assert.InRange(unit.Get_Group_Origin(slot_a).X, -530, -470);
            Assert.InRange(unit.Get_Group_Origin(slot_b).X, 1470, 1530);
            core.Dispose();
        }

        /// <summary>
        /// 费米胶囊不带事件——创建期带 Hit Key 一律出声并忽略（撞了也不发槽位）。
        /// </summary>
        [Fact]
        public void Fermi_Group_Should_Ignore_Hit_Key()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 1000, 1000), Make_Solid_Group("test.b", 1000, 1000)), sink);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "hit.b", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_b, 1000, 0, 0));
            Push_Frames(core, 1);
            Assert.Empty(sink.Requests);
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("碰撞时槽位被忽略", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 费米推动——带方向输入的费米胶囊撞上等质量费米靶：靶被推出位移（动量交换每帧生效）。
        /// </summary>
        [Fact]
        public void Fermi_Push_Should_Move_Target()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Walker_Group("test.walker"), Make_Target_Group("test.target", 500, 1000, 1000)), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 1000);
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int walker = 0;
            int target = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.walker", 0, 0, "", "", "", out walker));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.target", 0, 0, "", "", "", out target));
            Assert.True(unit.Set_Group_Origin(walker, 5000, 5000, 0));
            Assert.True(unit.Set_Group_Origin(target, 7000, 5000, 0));
            Assert.True(unit.Set_Group_Move_Dir(walker, 1000, 0));
            Push_Frames(core, 60);
            Assert.True(unit.Get_Group_Origin(target).X > 7000);
            core.Dispose();
        }





        /// <summary>
        /// 墙截断——费米胶囊撞不可步行子格：位移被截断在墙外，被挡轴速度清零。
        /// </summary>
        [Fact]
        public void Wall_Should_Truncate_Motion_And_Zero_Blocked_Axis_Velocity()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Glide_Body("test.glide")), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 1000);
            for (int sy = 0; sy < 20 * I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                local.Set_Pass_Level(24, sy, Pass_Level.Block_Walk);
            }
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.glide", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 5000, 5000, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 20000;
            Push_Frames(core, 20);
            K3D_Point at = unit.Get_Group_Origin(slot);
            Assert.True(at.X + 500 <= 6000);
            Assert.True(at.X > 5000);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            core.Dispose();
        }
        /// <summary>
        /// 贴墙矢量拆分——斜向撞墙：被挡轴（X）速度清零，另一轴（Y）速度原样保留（沿墙滑行继续）。
        /// </summary>
        [Fact]
        public void Wall_Should_Keep_Tangential_Velocity()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Glide_Body("test.glide")), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 1000);
            for (int sy = 0; sy < 20 * I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                local.Set_Pass_Level(24, sy, Pass_Level.Block_Walk);
            }
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int slot = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.glide", 0, 0, "", "", "", out slot));
            Assert.True(unit.Set_Group_Origin(slot, 5000, 5000, 0));
            core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1] = 20000;
            core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1] = 1000;
            Push_Frames(core, 20);
            K3D_Point at = unit.Get_Group_Origin(slot);
            Assert.True(at.X + 500 <= 6000);
            Assert.Equal(0, core.Data.Get_Long(K3D_Blocks.Velocity_X)[slot - 1]);
            Assert.Equal(1000, core.Data.Get_Long(K3D_Blocks.Velocity_Y)[slot - 1]);
            Assert.True(at.Y > 5000);
            core.Dispose();
        }

        /// <summary>
        /// 位置修正过墙截断——费米对分离时被墙挡住的一方落点仍在墙外（修正后一定可存在）。
        /// </summary>
        [Fact]
        public void Fix_Position_Should_Be_Truncated_By_Wall()
        {
            K_Core core = New_Core();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Solid_Group("test.a", 500, 1000), Make_Solid_Group("test.b", 500, 1000)), null);
            KSM_Map_Local local = new KSM_Map_Local(20, 20, 1000);
            for (int sy = 0; sy < 20 * I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                local.Set_Pass_Level(24, sy, Pass_Level.Block_Walk);
            }
            unit.Bind_Map(local);
            Start_Core(core, unit);
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.a", 0, 0, "", "", "", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.b", 0, 0, "", "", "", out slot_b));
            Assert.True(unit.Set_Group_Origin(slot_a, 4800, 5000, 0));
            Assert.True(unit.Set_Group_Origin(slot_b, 5300, 5000, 0));
            Push_Frames(core, 1);
            Assert.True(unit.Get_Group_Origin(slot_b).X + 500 <= 6000);
            Assert.True(unit.Get_Group_Origin(slot_a).X < 4800);
            core.Dispose();
        }

        /// <summary>
        /// 玻色 × 费米——事件对走 64 预算与事件台账（一次存在期一次），费米侧不参与物理解算。
        /// </summary>
        [Fact]
        public void Bose_Fermi_Pair_Should_Raise_Hit_Event_Once()
        {
            K_Core core = New_Core();
            Capture_Sink sink = new Capture_Sink();
            K3D_Group_Unit unit = New_Unit(core, Packs(Make_Ball_Group("test.atk", 1000, 3, false, 0, 2, false), Make_Solid_Group("test.body", 1000, 1000)), sink);
            Start_Core(core, unit);
            int slot_atk = 0;
            int slot_body = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.atk", 0, 10, "", "", "hit.atk", out slot_atk));
            Assert.Equal(K3D_Create_Result.Create_OK, unit.Create_Group("pack.a", "test.body", 0, 20, "", "", "", out slot_body));
            Push_Frames(core, 1);
            Assert.Equal(1, sink.Count_By_Key("hit.atk"));
            Assert.Equal(1, core.Data.Get_Int(K3D_Blocks.Pair_Count)[0]);
            Push_Frames(core, 1);
            Assert.Equal(1, sink.Count_By_Key("hit.atk"));
            Assert.Equal(0, unit.Get_Group_Origin(slot_atk).X);
            Assert.Equal(0, unit.Get_Group_Origin(slot_body).X);
            core.Dispose();
        }
    }
}
