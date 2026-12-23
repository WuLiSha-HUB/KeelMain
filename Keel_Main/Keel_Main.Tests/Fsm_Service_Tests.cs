using System;
using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 状态机服务——建机 / 销毁 / 事件输入 / 超时迁移 / 装配期校验的对外判据。
    /// 内核用真装配（类型注册表 + 已装配未启动态），Tick 走真推帧。
    /// </summary>
    public class Fsm_Service_Tests
    {
        /// <summary>
        /// 机器键常量——测试模板用。
        /// </summary>
        private const string Machine_A = "test.fsm.basic";

        /// <summary>
        /// 创建状态机——槽号从 1 起、状态为初始态、驻留帧为 0、活跃数加一。
        /// </summary>
        [Fact]
        public void Create_Should_Fill_Slot()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            KST_Fsm_Create_Result result = service.Create_Fsm(Machine_A, out slot);

            Assert.Equal(KST_Fsm_Create_Result.Create_OK, result);
            Assert.Equal(1, slot);
            Assert.Equal(1, service.Get_Fsm_Count());
            Assert.True(service.Has_Fsm(slot));
            Assert.Equal(1, service.Get_State(slot));
            Assert.Equal(0, service.Get_State_Frame(slot));
            core.Dispose();
        }

        /// <summary>
        /// 机器键未登记——拒绝且不出槽（计数不变）。
        /// </summary>
        [Fact]
        public void Create_Should_Report_Key_Not_Found()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            KST_Fsm_Create_Result result = service.Create_Fsm("test.fsm.missing", out slot);

            Assert.Equal(KST_Fsm_Create_Result.Create_Key_Not_Found, result);
            Assert.Equal(0, slot);
            Assert.Equal(0, service.Get_Fsm_Count());
            core.Dispose();
        }

        /// <summary>
        /// 销毁——清槽、活跃数回落；重复销毁与越界一律报未找到。
        /// </summary>
        [Fact]
        public void Destroy_Should_Clear_Slot()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);

            Assert.Equal(KST_Fsm_Destroy_Result.Destroy_OK, service.Destroy_Fsm(slot));
            Assert.Equal(0, service.Get_Fsm_Count());
            Assert.False(service.Has_Fsm(slot));
            Assert.Equal(0, service.Get_State(slot));
            Assert.Equal(KST_Fsm_Destroy_Result.Destroy_Not_Found, service.Destroy_Fsm(slot));
            Assert.Equal(KST_Fsm_Destroy_Result.Destroy_Not_Found, service.Destroy_Fsm(0));
            Assert.Equal(KST_Fsm_Destroy_Result.Destroy_Not_Found, service.Destroy_Fsm(KST_Fsm_Blocks.Slot_Capacity + 1));
            core.Dispose();
        }

        /// <summary>
        /// 销毁后再创建——槽号取最小空闲号复用。
        /// </summary>
        [Fact]
        public void Destroy_Then_Create_Should_Reuse_Slot()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int first = 0;
            int second = 0;
            service.Create_Fsm(Machine_A, out first);
            service.Create_Fsm(Machine_A, out second);
            Assert.Equal(1, first);
            Assert.Equal(2, second);

            service.Destroy_Fsm(first);
            int reused = 0;
            service.Create_Fsm(Machine_A, out reused);
            Assert.Equal(first, reused);
            core.Dispose();
        }

        /// <summary>
        /// 事件命中精确转移——状态迁移、驻留帧清零。
        /// </summary>
        [Fact]
        public void Send_Event_Should_Transition()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);

            KST_Fsm_Event_Result result = service.Send_Event(slot, "attack.start");
            Assert.Equal(KST_Fsm_Event_Result.Event_Accepted, result);
            Assert.Equal(2, service.Get_State(slot));
            Assert.Equal(0, service.Get_State_Frame(slot));
            core.Dispose();
        }

        /// <summary>
        /// 事件命中任意态通配——当前态无精确转移时走 From_State = 0 的通配边。
        /// </summary>
        [Fact]
        public void Send_Event_Should_Use_Wildcard()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);

            KST_Fsm_Event_Result result = service.Send_Event(slot, "hit");
            Assert.Equal(KST_Fsm_Event_Result.Event_Accepted, result);
            Assert.Equal(3, service.Get_State(slot));
            core.Dispose();
        }

        /// <summary>
        /// 事件未命中——报未匹配，状态不动。
        /// </summary>
        [Fact]
        public void Send_Event_Should_Report_No_Match()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);

            KST_Fsm_Event_Result result = service.Send_Event(slot, "attack.end");
            Assert.Equal(KST_Fsm_Event_Result.Event_No_Match, result);
            Assert.Equal(1, service.Get_State(slot));
            core.Dispose();
        }

        /// <summary>
        /// 事件输入到空槽或越界槽号——报槽空。
        /// </summary>
        [Fact]
        public void Send_Event_Should_Report_Slot_Empty()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            Assert.Equal(KST_Fsm_Event_Result.Event_Slot_Empty, service.Send_Event(1, "hit"));
            Assert.Equal(KST_Fsm_Event_Result.Event_Slot_Empty, service.Send_Event(0, "hit"));
            Assert.Equal(KST_Fsm_Event_Result.Event_Slot_Empty, service.Send_Event(KST_Fsm_Blocks.Slot_Capacity + 1, "hit"));
            core.Dispose();
        }

        /// <summary>
        /// 超时迁移——驻留帧达 Duration_Frames 即迁 Timeout_State 并清零驻留帧。
        /// </summary>
        [Fact]
        public void Tick_Should_Timeout_To_Timeout_State()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());
            Assert.NotNull(core.Create_For_Test(service));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);
            Assert.Equal(KST_Fsm_Event_Result.Event_Accepted, service.Send_Event(slot, "attack.start"));
            Assert.Equal(2, service.Get_State(slot));

            Frame_Row[] two = new Frame_Row[2];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(two));
            Assert.True(Wait_For_Drain(core, 3000));
            Assert.Equal(2, service.Get_State(slot));
            Assert.Equal(2, service.Get_State_Frame(slot));

            Frame_Row[] one = new Frame_Row[1];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(one));
            Assert.True(Wait_For_Drain(core, 3000));
            Assert.Equal(3, service.Get_State(slot));
            Assert.Equal(0, service.Get_State_Frame(slot));
            core.Dispose();
        }

        /// <summary>
        /// 无超时帧数的状态——驻留帧照常累加，状态不迁。
        /// </summary>
        [Fact]
        public void Tick_Should_Keep_State_Without_Duration()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());
            Assert.NotNull(core.Create_For_Test(service));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            int slot = 0;
            service.Create_Fsm(Machine_A, out slot);

            Frame_Row[] rows = new Frame_Row[5];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));
            Assert.Equal(1, service.Get_State(slot));
            Assert.Equal(5, service.Get_State_Frame(slot));
            core.Dispose();
        }

        /// <summary>
        /// 服务保持内敛——View 与 Info 空串、不接指令。
        /// </summary>
        [Fact]
        public void Service_Should_Stay_Internal()
        {
            K_Core core = New_Core();
            KST_Fsm_Service service = New_Service(core, Machines());

            Assert.Equal(string.Empty, service.Get_View());
            Assert.Equal(string.Empty, service.Get_Unit_Info());
            Assert.Empty(service.Get_Command_Codes());
            Assert.Null(service.Get_Command_Delegate(1));
            core.Dispose();
        }

        /// <summary>
        /// 装配期校验——状态重号 / 初始态不存在 / 超时去向不存在 / 转移指向不存在的状态 / 转移重复 / 机器键重复，一律抛异常拒装。
        /// </summary>
        [Fact]
        public void Invalid_Machine_Should_Be_Rejected()
        {
            KST_Fsm_State_Def[] one = new KST_Fsm_State_Def[1];
            one[0] = new KST_Fsm_State_Def(1, "idle", 0, 0);
            KST_Fsm_Edge_Def[] no_edges = new KST_Fsm_Edge_Def[0];

            KST_Fsm_State_Def[] duplicate_states = new KST_Fsm_State_Def[2];
            duplicate_states[0] = new KST_Fsm_State_Def(1, "a", 0, 0);
            duplicate_states[1] = new KST_Fsm_State_Def(1, "b", 0, 0);
            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(Build(1, duplicate_states, no_edges)));

            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(Build(2, one, no_edges)));

            KST_Fsm_State_Def[] bad_timeout = new KST_Fsm_State_Def[1];
            bad_timeout[0] = new KST_Fsm_State_Def(1, "idle", 3, 9);
            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(Build(1, bad_timeout, no_edges)));

            KST_Fsm_Edge_Def[] bad_to = new KST_Fsm_Edge_Def[1];
            bad_to[0] = new KST_Fsm_Edge_Def(1, "go", 9);
            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(Build(1, one, bad_to)));

            KST_Fsm_Edge_Def[] duplicate_edges = new KST_Fsm_Edge_Def[2];
            duplicate_edges[0] = new KST_Fsm_Edge_Def(1, "go", 1);
            duplicate_edges[1] = new KST_Fsm_Edge_Def(1, "go", 1);
            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(Build(1, one, duplicate_edges)));

            KST_Fsm_Machine[] duplicate_keys = new KST_Fsm_Machine[2];
            duplicate_keys[0] = new KST_Fsm_Machine(Machine_A, 1, one, no_edges);
            duplicate_keys[1] = new KST_Fsm_Machine(Machine_A, 1, one, no_edges);
            Assert.Throws<ArgumentException>(() => new KST_Fsm_Service(duplicate_keys));
        }

        /// <summary>
        /// 测试机器模板表——三态：1 空闲（无超时）· 2 攻击（3 帧超时 → 3）· 3 收招（无超时）。
        /// </summary>
        /// <returns>机器模板数组。</returns>
        private static KST_Fsm_Machine[] Machines()
        {
            KST_Fsm_State_Def[] states = new KST_Fsm_State_Def[3];
            states[0] = new KST_Fsm_State_Def(1, "idle", 0, 0);
            states[1] = new KST_Fsm_State_Def(2, "attack", 3, 3);
            states[2] = new KST_Fsm_State_Def(3, "recover", 0, 0);
            KST_Fsm_Edge_Def[] edges = new KST_Fsm_Edge_Def[4];
            edges[0] = new KST_Fsm_Edge_Def(1, "attack.start", 2);
            edges[1] = new KST_Fsm_Edge_Def(2, "attack.end", 3);
            edges[2] = new KST_Fsm_Edge_Def(0, "hit", 3);
            edges[3] = new KST_Fsm_Edge_Def(3, "idle", 1);
            KST_Fsm_Machine[] machines = new KST_Fsm_Machine[1];
            machines[0] = new KST_Fsm_Machine(Machine_A, 1, states, edges);
            return machines;
        }

        /// <summary>
        /// 构造单机器模板数组——校验用例用。
        /// </summary>
        /// <param name="init_state">初始态状态号。</param>
        /// <param name="states">状态定义集。</param>
        /// <param name="edges">转移定义集。</param>
        /// <returns>机器模板数组。</returns>
        private static KST_Fsm_Machine[] Build(int init_state, KST_Fsm_State_Def[] states, KST_Fsm_Edge_Def[] edges)
        {
            KST_Fsm_Machine[] machines = new KST_Fsm_Machine[1];
            machines[0] = new KST_Fsm_Machine("test.fsm.check", init_state, states, edges);
            return machines;
        }

        /// <summary>
        /// 建一个已装配未启动的内核——首态类型已登记。
        /// </summary>
        /// <returns>内核实例。</returns>
        private static K_Core New_Core()
        {
            return Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_fsm", Probe_State.Key),
                Register_Types);
        }

        /// <summary>
        /// 建一个已绑数据区与内核入口的状态机服务——块按规格开辟。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="machines">机器模板表。</param>
        /// <returns>状态机服务实例。</returns>
        private static KST_Fsm_Service New_Service(K_Core core, KST_Fsm_Machine[] machines)
        {
            KST_Fsm_Block_Spec[] specs = KST_Fsm_Service.Get_Block_Spec();
            for (int i = 0; i < specs.Length; i = i + 1)
            {
                if (specs[i].Is_Long == true)
                {
                    core.Data.Add_Block_Long(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else
                {
                    core.Data.Add_Block_Int(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
            }
            KST_Fsm_Service service = new KST_Fsm_Service(machines);
            service.Bind_Data(core.Data);
            service.Bind_Core(core);
            return service;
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
        /// 首态替身——不换人。
        /// </summary>
        private sealed class Probe_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键。
            /// </summary>
            public const string Key = "test.fsm_state";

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
                    return "Probe_Fsm_State";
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
