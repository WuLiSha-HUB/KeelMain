using System;
using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 事件派发单元——Key 寻路命中 / 未注册 Key 出声 / Key 表构造校验 / 与 3D 判定的真链路冒烟。
    /// 内核用真装配（类型注册表 + 已装配未启动态），槽位触发走真推帧。
    /// </summary>
    public class KEV_Dispatch_Tests
    {
        /// <summary>
        /// 命中——注册的 Key 带槽位请求调用效果一次，请求四字段原样送达。
        /// </summary>
        [Fact]
        public void On_Slot_Should_Execute_Registered_Key()
        {
            List<K3D_Slot_Request> seen = new List<K3D_Slot_Request>();
            KEV_Key_Table table = new KEV_Key_Table(new KEV_Key_Entry[1]
            {
                new KEV_Key_Entry("hit.slash", (K3D_Slot_Request request) => { seen.Add(request); })
            });
            KEV_Dispatch_Unit unit = new KEV_Dispatch_Unit(table);
            unit.On_Slot(new K3D_Slot_Request(K3D_Slot_Kind.Hit, 3, 7, "hit.slash"));
            Assert.Single(seen);
            Assert.Equal(K3D_Slot_Kind.Hit, seen[0].Slot);
            Assert.Equal(3, seen[0].Group_Slot);
            Assert.Equal(7, seen[0].Other_Slot);
            Assert.Equal("hit.slash", seen[0].Key);
        }

        /// <summary>
        /// 未注册 Key——出声（Warn 日志）且不调用任何效果。
        /// </summary>
        [Fact]
        public void Unknown_Key_Should_Log_And_Not_Execute()
        {
            K_Core core = New_Core();
            int executed = 0;
            KEV_Key_Table table = new KEV_Key_Table(new KEV_Key_Entry[1]
            {
                new KEV_Key_Entry("hit.slash", (K3D_Slot_Request request) => { executed = executed + 1; })
            });
            KEV_Dispatch_Unit unit = new KEV_Dispatch_Unit(table);
            unit.Bind_Core(core);
            unit.On_Slot(new K3D_Slot_Request(K3D_Slot_Kind.Hit, 3, 7, "hit.unknown"));
            Assert.Equal(0, executed);
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("事件 Key 未注册", pulled);
            Assert.Contains("hit.unknown", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 装配期校验——空条目集 / 空 Key / 空效果（含默认结构条目）/ 重复 Key / 空表，一律抛异常拒装。
        /// </summary>
        [Fact]
        public void Invalid_Table_Structure_Should_Be_Rejected()
        {
            KEV_Effect_Delegate effect = (K3D_Slot_Request request) => { };
            Assert.Throws<ArgumentNullException>(() => new KEV_Key_Table(null!));
            Assert.Throws<ArgumentNullException>(() => new KEV_Key_Entry(null!, effect));
            Assert.Throws<ArgumentNullException>(() => new KEV_Key_Entry("hit.a", null!));
            Assert.Throws<ArgumentException>(() => new KEV_Key_Table(new KEV_Key_Entry[1]));
            Assert.Throws<ArgumentException>(() => new KEV_Key_Table(new KEV_Key_Entry[2]
            {
                new KEV_Key_Entry("hit.a", effect),
                new KEV_Key_Entry("hit.a", effect)
            }));
            Assert.Throws<ArgumentNullException>(() => new KEV_Dispatch_Unit(null!));
        }

        /// <summary>
        /// 查表——命中返回效果方法；未命中 / 空串 / null 一律返回 null；条目数可读。
        /// </summary>
        [Fact]
        public void Get_Effect_Should_Return_Null_When_Missing()
        {
            KEV_Effect_Delegate effect = (K3D_Slot_Request request) => { };
            KEV_Key_Table table = new KEV_Key_Table(new KEV_Key_Entry[1]
            {
                new KEV_Key_Entry("hit.a", effect)
            });
            Assert.Equal(1, table.Get_Key_Count());
            Assert.NotNull(table.Get_Effect("hit.a"));
            Assert.Null(table.Get_Effect("hit.b"));
            Assert.Null(table.Get_Effect(""));
            Assert.Null(table.Get_Effect(null!));
        }

        /// <summary>
        /// 服务保持内敛——View 与 Info 空串、不接指令、不接委托。
        /// </summary>
        [Fact]
        public void Service_Should_Stay_Internal()
        {
            KEV_Key_Table table = new KEV_Key_Table(Array.Empty<KEV_Key_Entry>());
            KEV_Dispatch_Unit unit = new KEV_Dispatch_Unit(table);
            Assert.Equal("event.dispatch", unit.Unit_Key);
            Assert.Equal("KEV_Dispatch_Unit", unit.Unit_Name);
            Assert.Equal(string.Empty, unit.Get_View());
            Assert.Equal(string.Empty, unit.Get_Unit_Info());
            Assert.Empty(unit.Get_Command_Codes());
            Assert.Null(unit.Get_Command_Delegate(1));
        }

        /// <summary>
        /// 真链路冒烟——3D 判定组碰撞槽 → 注入的接收方即事件派发单元 → Key 寻路 → 效果执行一次。
        /// </summary>
        [Fact]
        public void Smoke_Should_Dispatch_Hit_From_Collision()
        {
            K_Core core = New_Core();
            List<K3D_Slot_Request> seen = new List<K3D_Slot_Request>();
            KEV_Key_Table table = new KEV_Key_Table(new KEV_Key_Entry[1]
            {
                new KEV_Key_Entry("hit.a", (K3D_Slot_Request request) => { seen.Add(request); })
            });
            KEV_Dispatch_Unit dispatch = new KEV_Dispatch_Unit(table);
            dispatch.Bind_Core(core);
            Assert.NotNull(core.Create_For_Test(dispatch));
            K3D_Group_Unit groups = New_K3D_Unit(
                core,
                Packs(
                    Make_Ball_Group("test.a", 1000, 3, false, 0, 2, false),
                    Make_Ball_Group("test.b", 1000, 3, false, 0, 2, false)),
                dispatch);
            Assert.NotNull(core.Create_For_Test(groups));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            int slot_a = 0;
            int slot_b = 0;
            Assert.Equal(K3D_Create_Result.Create_OK, groups.Create_Group("pack.a", "test.a", 0, 0, "", "", "hit.a", out slot_a));
            Assert.Equal(K3D_Create_Result.Create_OK, groups.Create_Group("pack.a", "test.b", 0, 0, "", "", "hit.b", out slot_b));
            Push_Frames(core, 1);
            Assert.Single(seen);
            Assert.Equal(K3D_Slot_Kind.Hit, seen[0].Slot);
            Assert.Equal(slot_a, seen[0].Group_Slot);
            Assert.Equal(slot_b, seen[0].Other_Slot);
            Assert.Equal("hit.a", seen[0].Key);
            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("事件 Key 未注册", pulled);
            Assert.Contains("hit.b", pulled);
            core.Dispose();
        }

        /// <summary>
        /// 建一个已装配未启动的内核——首态类型已登记。
        /// </summary>
        /// <returns>内核实例。</returns>
        private static K_Core New_Core()
        {
            return Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_kev", Probe_State.Key),
                Register_Types);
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
        /// 测试包表——单包"pack.a"装给定组类型。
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
            return new K3D_Group_Type(key, "body", false, collide_destroy, frame_count, loop, active_start, active_end, radii, positions, Array.Empty<K3D_Capsule_Def>());
        }

        /// <summary>
        /// 建一个已绑数据区与内核入口的 3D 判定组服务——块按规格开辟。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="packs">包表。</param>
        /// <param name="sink">槽位接收方。</param>
        /// <returns>3D 判定组服务实例。</returns>
        private static K3D_Group_Unit New_K3D_Unit(K_Core core, K3D_Pack[] packs, K3D_Slot_Sink sink)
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
            unit.Bind_Sink(sink);
            return unit;
        }

        /// <summary>
        /// 推 n 帧空帧并等待排空。
        /// </summary>
        /// <param name="core">内核实例。</param>
        /// <param name="count">帧数。</param>
        private static void Push_Frames(K_Core core, int count)
        {
            Frame_Row[] rows = new Frame_Row[count];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));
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
        /// 首态替身——不换人。
        /// </summary>
        private sealed class Probe_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键。
            /// </summary>
            public const string Key = "test.kev_state";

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
                    return "Probe_KEV_State";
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
    }
}
