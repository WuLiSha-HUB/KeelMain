using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K3 冒烟——指令派发:按槽序、按系统段路由、空槽跳过、单槽隔离、登记门禁。
    /// </summary>
    public class K3_Smoke_Tests
    {
        /// <summary>
        /// 记录型命令处理者——把收到的槽按顺序记下来，供断言。
        /// </summary>
        private sealed class Fake_Handler : I_Command_Handler
        {
            /// <summary>
            /// 负责的系统段。
            /// </summary>
            private readonly int _system_id;
            /// <summary>
            /// 收到的槽记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<Frame_Slot> _slots;

            /// <summary>
            /// 构造记录器。
            /// </summary>
            /// <param name="system_id">负责的系统段。</param>
            public Fake_Handler(int system_id)
            {
                _system_id = system_id;
                _slots = new List<Frame_Slot>();
            }

            /// <summary>
            /// 负责的系统段。
            /// </summary>
            public int System_Id
            {
                get
                {
                    return _system_id;
                }
            }

            /// <summary>
            /// 取收到的槽副本（加锁快照）。
            /// </summary>
            /// <returns>槽副本。</returns>
            public List<Frame_Slot> Get_Slots()
            {
                lock (_slots)
                {
                    return new List<Frame_Slot>(_slots);
                }
            }

            /// <summary>
            /// 记录一条指令。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">本槽。</param>
            public void Handle_Command(Frame_Span span, Frame_Slot slot)
            {
                lock (_slots)
                {
                    _slots.Add(slot);
                }
            }
        }

        /// <summary>
        /// 抛异常的处理者——验证单槽隔离。
        /// </summary>
        private sealed class Throwing_Handler : I_Command_Handler
        {
            /// <summary>
            /// 被调用次数。
            /// </summary>
            private int _calls;

            /// <summary>
            /// 负责的系统段。
            /// </summary>
            public int System_Id
            {
                get
                {
                    return 9;
                }
            }

            /// <summary>
            /// 被调用次数。
            /// </summary>
            public int Calls
            {
                get
                {
                    return _calls;
                }
            }

            /// <summary>
            /// 每次都抛异常。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">本槽。</param>
            public void Handle_Command(Frame_Span span, Frame_Slot slot)
            {
                _calls = _calls + 1;
                throw new System.InvalidOperationException("handler 故意抛错");
            }
        }

        /// <summary>
        /// 同时是 cats 单元与命令处理者——验证两个维度互不干扰。
        /// </summary>
        private sealed class Fake_Dual_Unit : I_Cats_Unit, I_Command_Handler
        {
            /// <summary>
            /// 收到的指令条数（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _commands;
            /// <summary>
            /// 被 Tick 的帧号（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _ticks;

            /// <summary>
            /// 构造记录器。
            /// </summary>
            public Fake_Dual_Unit()
            {
                _commands = new List<int>();
                _ticks = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Fake_Dual";
                }
            }

            /// <summary>
            /// 负责的系统段。
            /// </summary>
            public int System_Id
            {
                get
                {
                    return 3;
                }
            }

            /// <summary>
            /// 取收到的指令参数副本。
            /// </summary>
            /// <returns>Arg_1 副本。</returns>
            public List<int> Get_Commands()
            {
                lock (_commands)
                {
                    return new List<int>(_commands);
                }
            }

            /// <summary>
            /// 取 Tick 帧号副本。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Ticks()
            {
                lock (_ticks)
                {
                    return new List<int>(_ticks);
                }
            }

            /// <summary>
            /// 记录一条指令。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">本槽。</param>
            public void Handle_Command(Frame_Span span, Frame_Slot slot)
            {
                lock (_commands)
                {
                    _commands.Add(slot.Arg_1);
                }
            }

            /// <summary>
            /// 记录一次 Tick。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_ticks)
                {
                    _ticks.Add(span.Frame_Index);
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_Dual\nTotal:双角色记录器\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Dual\nCount:" + Get_Commands().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 两条指令分属两个系统段——各自收到一次，参数原样送达，槽序即派发序。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Route_By_System_Segment()
        {
            K_Core core = new K_Core(false);
            Fake_Handler first = new Fake_Handler(1);
            Fake_Handler second = new Fake_Handler(2);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(first));
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(second));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(2,
                Build_Slot(1, 1, 5, 7, 8),
                Build_Slot(2, 2, 6, 11, 12))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> first_slots = first.Get_Slots();
            List<Frame_Slot> second_slots = second.Get_Slots();
            Assert.Single(first_slots);
            Assert.Single(second_slots);
            Assert.Equal(1, first_slots[0].Owner);
            Assert.Equal((1 << 16) | 5, first_slots[0].Op);
            Assert.Equal(7, first_slots[0].Arg_1);
            Assert.Equal(8, first_slots[0].Arg_2);
            Assert.Equal(2, second_slots[0].Owner);
            Assert.Equal(11, second_slots[0].Arg_1);
            Assert.Equal(12, second_slots[0].Arg_2);
            core.Dispose();
        }

        /// <summary>
        /// 同系统段的两条指令按槽序先后到达——派发顺序即槽序，不按参数排。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Keep_Slot_Order()
        {
            K_Core core = new K_Core(false);
            Fake_Handler handler = new Fake_Handler(1);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(handler));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(3,
                Build_Slot(1, 1, 2, 30, 0),
                Build_Slot(1, 1, 1, 10, 0),
                Build_Slot(1, 1, 3, 20, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> slots = handler.Get_Slots();
            Assert.Equal(3, slots.Count);
            Assert.Equal(30, slots[0].Arg_1);
            Assert.Equal(10, slots[1].Arg_1);
            Assert.Equal(20, slots[2].Arg_1);
            core.Dispose();
        }

        /// <summary>
        /// 未登记的系统段被跳过，同帧其余槽照常派发；空槽不派发。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Skip_Unknown_And_Empty_Slots()
        {
            K_Core core = new K_Core(false);
            Fake_Handler handler = new Fake_Handler(1);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(handler));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(3,
                Build_Slot(1, 7, 1, 41, 0),
                Build_Slot(1, 0, 0, 0, 0),
                Build_Slot(1, 1, 1, 42, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> slots = handler.Get_Slots();
            Assert.Single(slots);
            Assert.Equal(42, slots[0].Arg_1);
            core.Dispose();
        }

        /// <summary>
        /// 处理者抛异常只废掉本槽，同帧后续槽照常派发。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Isolate_Handler_Exception()
        {
            K_Core core = new K_Core(false);
            Throwing_Handler thrower = new Throwing_Handler();
            Fake_Handler handler = new Fake_Handler(1);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(thrower));
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(handler));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(2,
                Build_Slot(1, 9, 1, 0, 0),
                Build_Slot(1, 1, 1, 99, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            Assert.Equal(1, thrower.Calls);
            List<Frame_Slot> slots = handler.Get_Slots();
            Assert.Single(slots);
            Assert.Equal(99, slots[0].Arg_1);
            // 单槽异常不应把内核打成 Faulted
            Assert.Equal(Core_State.Running, core.Core_State);
            core.Dispose();
        }

        /// <summary>
        /// 登记门禁:null 拒绝、同段重复拒绝、运行期登记拒绝。
        /// </summary>
        [Fact]
        public void Register_Command_Should_Reject_Invalid_Duplicate_And_Running()
        {
            K_Core core = new K_Core(false);
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Register_Command(null!));

            Fake_Handler first = new Fake_Handler(1);
            Fake_Handler same_segment = new Fake_Handler(1);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(first));
            Assert.Equal(Control_Result.Control_Fail_Duplicate, core.Register_Command(same_segment));

            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));
            Fake_Handler late = new Fake_Handler(4);
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Register_Command(late));
            core.Dispose();
        }

        /// <summary>
        /// 同一实例既是 cats 单元又是命令处理者——两条通道各自生效。
        /// </summary>
        [Fact]
        public void Dual_Role_Instance_Should_Serve_Both_Channels()
        {
            K_Core core = new K_Core(false);
            Fake_Dual_Unit unit = new Fake_Dual_Unit();
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(unit));
            core.Register_Cats(unit);
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(1,
                Build_Slot(1, 3, 1, 77, 0), default(Frame_Slot))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<int> commands = unit.Get_Commands();
            Assert.Single(commands);
            Assert.Equal(77, commands[0]);
            Assert.Single(unit.Get_Ticks());
            core.Dispose();
        }
        /// <summary>
        /// 来源为玩家的指令派发时出声一条——含帧号、来源与解出的系统段 / 指令号；来源为内核的不出声。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Log_Player_Sourced_Command()
        {
            K_Core core = new K_Core(false);
            Fake_Handler handler = new Fake_Handler(1);
            Assert.Equal(Control_Result.Control_OK, core.Register_Command(handler));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(2,
                Build_Slot(0, 1, 1, 11, 0),
                Build_Slot(-1, 1, 1, 22, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            K_Log log = (K_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);

            Assert.Contains("玩家指令 ｜ frame=0 ｜ owner=0 ｜ system=1 ｜ cmd=1", pulled);
            Assert.Equal(2, pulled.Split("玩家指令").Length);
            core.Dispose();
        }

        /// <summary>
        /// 构造一条指令槽。
        /// </summary>
        /// <param name="owner">发起者。</param>
        /// <param name="system_id">系统段。</param>
        /// <param name="command_id">段内指令号。</param>
        /// <param name="arg_1">第一参数。</param>
        /// <param name="arg_2">第二参数。</param>
        /// <returns>槽实例。</returns>
        private static Frame_Slot Build_Slot(int owner, int system_id, int command_id, int arg_1, int arg_2)
        {
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = owner;
            slot.Op = (system_id << 16) | command_id;
            slot.Arg_1 = arg_1;
            slot.Arg_2 = arg_2;
            return slot;
        }

        /// <summary>
        /// 构造一帧指令集。
        /// </summary>
        /// <param name="slot_count">有效槽数。</param>
        /// <param name="slot_0">第 0 槽。</param>
        /// <param name="slot_1">第 1 槽。</param>
        /// <param name="slot_2">第 2 槽。</param>
        /// <returns>帧实例。</returns>
        private static Frame_Row Build_Row(int slot_count, Frame_Slot slot_0, Frame_Slot slot_1, Frame_Slot slot_2)
        {
            Frame_Row row = new Frame_Row();
            row.Slot_Count = slot_count;
            row.Slots[0] = slot_0;
            row.Slots[1] = slot_1;
            row.Slots[2] = slot_2;
            return row;
        }

        /// <summary>
        /// 构造一帧指令集（两槽）。
        /// </summary>
        /// <param name="slot_count">有效槽数。</param>
        /// <param name="slot_0">第 0 槽。</param>
        /// <param name="slot_1">第 1 槽。</param>
        /// <returns>帧实例。</returns>
        private static Frame_Row Build_Row(int slot_count, Frame_Slot slot_0, Frame_Slot slot_1)
        {
            return Build_Row(slot_count, slot_0, slot_1, default(Frame_Slot));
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
    }
}
