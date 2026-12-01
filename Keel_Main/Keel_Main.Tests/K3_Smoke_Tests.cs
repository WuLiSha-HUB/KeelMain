using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K3 冒烟——指令派发:按槽序、按指令码路由、空槽跳过、单槽隔离、登记随实例生命周期。
    /// </summary>
    public class K3_Smoke_Tests
    {
        /// <summary>
        /// 启动态替身——内核构造需要，只占位不做任何事。
        /// </summary>
        private sealed class Boot_State : I_Boot_State
        {
            /// <summary>
            /// 接收内核入口——替身忽略。
            /// </summary>
            /// <param name="core">内核入口。</param>
            public void Set_Core(I_Core core)
            {
            }
            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Boot";
                }
            }

            /// <summary>
            /// 实例号——替身不参与身份分配。
            /// </summary>
            public int Unit_ID
            {
                get
                {
                    return 0;
                }
            }

            /// <summary>
            /// 类型号——替身不参与身份分配。
            /// </summary>
            public int Type_ID
            {
                get
                {
                    return 0;
                }
            }

            /// <summary>
            /// 接收身份——替身忽略。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
            }

            /// <summary>
            /// 声明的指令码——不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return new int[0];
            }

            /// <summary>
            /// 取指令委托——不接指令。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为空。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 每帧动作——空。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Boot\nTotal:启动占位\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Boot\nCount:0\n";
            }
        }

        /// <summary>
        /// 记录型单元——声明一批指令码，把收到的槽按顺序记下来；同时记录 Tick 帧号。
        /// </summary>
        private sealed class Fake_Unit : I_Cats_Unit
        {
            /// <summary>
            /// 本单元声明的指令码。
            /// </summary>
            private readonly int[] _codes;
            /// <summary>
            /// 收到的槽记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<Frame_Slot> _slots;
            /// <summary>
            /// 被 Tick 的帧号（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _ticks;
            /// <summary>
            /// 实例号——由内核写入。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——由内核写入。
            /// </summary>
            private int _type_id;

            /// <summary>
            /// 构造记录器。
            /// </summary>
            /// <param name="codes">本单元声明的指令码。</param>
            public Fake_Unit(int[] codes)
            {
                _codes = codes;
                _slots = new List<Frame_Slot>();
                _ticks = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Fake_Unit";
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
            /// 接收身份——由内核创建路径调用。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }

            /// <summary>
            /// 声明的指令码清单。
            /// </summary>
            /// <returns>指令码清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return _codes;
            }

            /// <summary>
            /// 取指定指令码的处理委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>处理委托；未声明返回 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                for (int i = 0; i < _codes.Length; i = i + 1)
                {
                    if (_codes[i] == op)
                    {
                        return Handle;
                    }
                }
                return null;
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
            /// 取 Tick 帧号副本（加锁快照）。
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
            private void Handle(Frame_Span span, Frame_Slot slot)
            {
                lock (_slots)
                {
                    _slots.Add(slot);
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
                return "#Fake_Unit\nTotal:指令记录器\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Unit\nCount:" + Get_Slots().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 抛异常的单元——验证单槽隔离。
        /// </summary>
        private sealed class Throwing_Unit : I_Cats_Unit
        {
            /// <summary>
            /// 本单元声明的指令码。
            /// </summary>
            private readonly int[] _codes;
            /// <summary>
            /// 被调用次数。
            /// </summary>
            private int _calls;
            /// <summary>
            /// 实例号——由内核写入。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——由内核写入。
            /// </summary>
            private int _type_id;

            /// <summary>
            /// 构造抛错单元。
            /// </summary>
            /// <param name="code">声明的指令码。</param>
            public Throwing_Unit(int code)
            {
                _codes = new int[] { code };
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Throwing_Unit";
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
            /// 接收身份——由内核创建路径调用。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }

            /// <summary>
            /// 声明的指令码清单。
            /// </summary>
            /// <returns>指令码清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return _codes;
            }

            /// <summary>
            /// 取指定指令码的处理委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>处理委托；未声明返回 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                if (_codes[0] == op)
                {
                    return Handle;
                }
                return null;
            }

            /// <summary>
            /// 每次都抛异常。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">本槽。</param>
            private void Handle(Frame_Span span, Frame_Slot slot)
            {
                _calls = _calls + 1;
                throw new System.InvalidOperationException("unit 故意抛错");
            }

            /// <summary>
            /// 每帧动作——空。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Throwing_Unit\nTotal:抛错单元\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Throwing_Unit\nCount:" + _calls.ToString() + "\n";
            }
        }

        /// <summary>
        /// 两条指令分属两个指令码——各自收到一次，参数原样送达，槽序即派发序。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Route_By_Command_Code()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Fake_Unit first = new Fake_Unit(new int[] { (1 << 16) | 5 });
            Fake_Unit second = new Fake_Unit(new int[] { (2 << 16) | 6 });
            Assert.NotNull(core.Create(first));
            Assert.NotNull(core.Create(second));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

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
        /// 同一指令码的多条指令按槽序先后到达——派发顺序即槽序，不按参数排。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Keep_Slot_Order()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Fake_Unit unit = new Fake_Unit(new int[] { (1 << 16) | 1 });
            Assert.NotNull(core.Create(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(3,
                Build_Slot(1, 1, 1, 30, 0),
                Build_Slot(1, 1, 1, 10, 0),
                Build_Slot(1, 1, 1, 20, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> slots = unit.Get_Slots();
            Assert.Equal(3, slots.Count);
            Assert.Equal(30, slots[0].Arg_1);
            Assert.Equal(10, slots[1].Arg_1);
            Assert.Equal(20, slots[2].Arg_1);
            core.Dispose();
        }

        /// <summary>
        /// 未登记的指令码被跳过，同帧其余槽照常派发；空槽不派发。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Skip_Unknown_And_Empty_Slots()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Fake_Unit unit = new Fake_Unit(new int[] { (1 << 16) | 1 });
            Assert.NotNull(core.Create(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(3,
                Build_Slot(1, 7, 1, 41, 0),
                Build_Slot(1, 0, 0, 0, 0),
                Build_Slot(1, 1, 1, 42, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> slots = unit.Get_Slots();
            Assert.Single(slots);
            Assert.Equal(42, slots[0].Arg_1);
            core.Dispose();
        }

        /// <summary>
        /// 单元的处理委托抛异常只废掉本槽，同帧后续槽照常派发。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Isolate_Handler_Exception()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Throwing_Unit thrower = new Throwing_Unit((9 << 16) | 1);
            Fake_Unit unit = new Fake_Unit(new int[] { (1 << 16) | 1 });
            Assert.NotNull(core.Create(thrower));
            Assert.NotNull(core.Create(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(2,
                Build_Slot(1, 9, 1, 0, 0),
                Build_Slot(1, 1, 1, 99, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            Assert.Equal(1, thrower.Calls);
            List<Frame_Slot> slots = unit.Get_Slots();
            Assert.Single(slots);
            Assert.Equal(99, slots[0].Arg_1);
            // 单槽异常不应把内核打成 Faulted
            Assert.Equal(Core_State.Running, core.Core_State);
            core.Dispose();
        }

        /// <summary>
        /// 创建门禁:同码冲突拒绝并出声；登记随实例生命周期，运行期创建不再被登记窗口拒绝。
        /// </summary>
        [Fact]
        public void Create_Should_Reject_Code_Conflict_And_Allow_Runtime()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            int shared_code = (1 << 16) | 1;
            Fake_Unit first = new Fake_Unit(new int[] { shared_code });
            Fake_Unit conflict = new Fake_Unit(new int[] { shared_code });
            Assert.NotNull(core.Create(first));
            Assert.Null(core.Create(conflict));

            // 空入参拒绝
            Assert.Null(core.Create((I_Cats_Unit)null!));

            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            // 运行期创建不再被「只允许装配期登记」拒绝
            Fake_Unit late = new Fake_Unit(new int[] { (4 << 16) | 1 });
            Assert.NotNull(core.Create(late));
            Assert.True(late.Unit_ID > 0);

            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string pulled = log.Pull_Logs(out count);
            Assert.Contains("创建被拒 ｜ 原因=指令码冲突", pulled);
            Assert.Contains("创建被拒 ｜ 原因=单元为空", pulled);
            Assert.Contains("创建 cats 单元 ｜ unit_id=" + late.Unit_ID.ToString(), pulled);
            core.Dispose();
        }

        /// <summary>
        /// 同一实例既被 Tick 又收指令——单元身份与指令归属落在同一实例上。
        /// </summary>
        [Fact]
        public void Same_Unit_Should_Tick_And_Receive_Command()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Fake_Unit unit = new Fake_Unit(new int[] { (3 << 16) | 1 });
            Assert.NotNull(core.Create(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(1,
                Build_Slot(1, 3, 1, 77, 0), default(Frame_Slot))));
            Assert.True(Wait_For_Drain(core, 3000));

            List<Frame_Slot> slots = unit.Get_Slots();
            Assert.Single(slots);
            Assert.Equal(77, slots[0].Arg_1);
            Assert.Single(unit.Get_Ticks());
            core.Dispose();
        }

        /// <summary>
        /// 来源为玩家的指令派发时出声一条——含帧号、来源与解出的系统段 / 指令号；来源为内核的不出声。
        /// </summary>
        [Fact]
        public void Dispatch_Should_Log_Player_Sourced_Command()
        {
            K_Core core = new K_Core(false, new Boot_State(), Core_Start.New_Game("test_seed"));
            Fake_Unit unit = new Fake_Unit(new int[] { (1 << 16) | 1 });
            Assert.NotNull(core.Create(unit));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frame(Build_Row(2,
                Build_Slot(0, 1, 1, 11, 0),
                Build_Slot(-1, 1, 1, 22, 0))));
            Assert.True(Wait_For_Drain(core, 3000));

            KRT_Log log = (KRT_Log)core.Log;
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
