using System.Threading;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K5 冒烟——画面帧聚合:固定顺序、互斥期间段落不消失、单单元异常不中断聚合。
    /// </summary>
    public class K5_Smoke_Tests
    {
        /// <summary>
        /// state 桩——View 输出自身名与 Tick 计数。
        /// </summary>
        private sealed class Stub_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            private readonly string _name;
            /// <summary>
            /// 被 Tick 的次数。
            /// </summary>
            private int _ticks;

            /// <summary>
            /// 构造桩。
            /// </summary>
            /// <param name="name">单元名。</param>
            public Stub_State(string name)
            {
                _name = name;
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return _name;
                }
            }

            /// <summary>
            /// 空推进——只累加计数。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                _ticks = _ticks + 1;
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>信息。</returns>
            public string Get_Unit_Info()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>View 串。</returns>
            public string Get_View()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }
            /// <summary>
            /// 实例号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _type_id;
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
            /// 写入实例身份——内核创建路径调用一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令，返回空清单。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令码处理委托——替身不接指令，一律返回 null。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }
        }

        /// <summary>
        /// modal 桩——View 输出自身名与 Tick 计数。
        /// </summary>
        private sealed class Stub_Modal : I_Modal_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            private readonly string _name;
            /// <summary>
            /// 被 Tick 的次数。
            /// </summary>
            private int _ticks;

            /// <summary>
            /// 构造桩。
            /// </summary>
            /// <param name="name">单元名。</param>
            public Stub_Modal(string name)
            {
                _name = name;
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return _name;
                }
            }

            /// <summary>
            /// 空推进——只累加计数。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                _ticks = _ticks + 1;
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>信息。</returns>
            public string Get_Unit_Info()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>View 串。</returns>
            public string Get_View()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }
            /// <summary>
            /// 实例号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _type_id;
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
            /// 写入实例身份——内核创建路径调用一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令，返回空清单。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令码处理委托——替身不接指令，一律返回 null。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }
        }

        /// <summary>
        /// cats 桩——View 输出自身名与 Tick 计数。
        /// </summary>
        private sealed class Stub_Cats : I_Cats_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            private readonly string _name;
            /// <summary>
            /// 被 Tick 的次数。
            /// </summary>
            private int _ticks;

            /// <summary>
            /// 构造桩。
            /// </summary>
            /// <param name="name">单元名。</param>
            public Stub_Cats(string name)
            {
                _name = name;
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return _name;
                }
            }

            /// <summary>
            /// 空推进——只累加计数。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                _ticks = _ticks + 1;
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>信息。</returns>
            public string Get_Unit_Info()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>View 串。</returns>
            public string Get_View()
            {
                return "#" + _name + "\nTicks:" + _ticks.ToString() + "\n";
            }
            /// <summary>
            /// 实例号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _type_id;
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
            /// 写入实例身份——内核创建路径调用一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令，返回空清单。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令码处理委托——替身不接指令，一律返回 null。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }
        }

        /// <summary>
        /// 坏 state 桩——View 抛异常，用于验证聚合隔离。
        /// </summary>
        private sealed class Throwing_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "state_bad";
                }
            }

            /// <summary>
            /// 空推进。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>信息。</returns>
            public string Get_Unit_Info()
            {
                return "#state_bad\n";
            }

            /// <summary>
            /// 画面片段——故意抛异常。
            /// </summary>
            /// <returns>不会返回。</returns>
            public string Get_View()
            {
                throw new System.InvalidOperationException("View 故意抛错");
            }
            /// <summary>
            /// 实例号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _type_id;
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
            /// 写入实例身份——内核创建路径调用一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令，返回空清单。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令码处理委托——替身不接指令，一律返回 null。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }
        }

        /// <summary>
        /// 画面帧按固定顺序拼接:Frame 头 → state → modal → cats。
        /// </summary>
        [Fact]
        public void Frame_View_Should_Order_Sections()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Stub_State state = new Stub_State("state_main");
            Stub_Modal modal = new Stub_Modal("modal_help");
            Stub_Cats cats = new Stub_Cats("cats_counter");
            Assert.NotNull(core.Create_For_Test(state));
            Assert.NotNull(core.Create_For_Test(modal));
            Assert.NotNull(core.Create_For_Test(cats));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] rows = new Frame_Row[2];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));

            string view = core.Get_Frame_View();
            int frame_head = view.IndexOf("#Frame", System.StringComparison.Ordinal);
            int state_at = view.IndexOf("#state_main", System.StringComparison.Ordinal);
            int modal_at = view.IndexOf("#modal_help", System.StringComparison.Ordinal);
            int cats_at = view.IndexOf("#cats_counter", System.StringComparison.Ordinal);
            Assert.True(frame_head >= 0);
            Assert.True(frame_head < state_at);
            Assert.True(state_at < modal_at);
            Assert.True(modal_at < cats_at);
            Assert.Contains("Frame_Index:1", view);
            core.Dispose();
        }

        /// <summary>
        /// modal 占住 Exclusive 时，state 的段落仍出现在画面帧里，但计数不再推进。
        /// </summary>
        [Fact]
        public void Frame_View_Should_Keep_Blocked_State_Section()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Stub_State state = new Stub_State("state_main");
            Stub_Modal modal = new Stub_Modal("modal_help");
            Stub_Cats cats = new Stub_Cats("cats_counter");
            Assert.NotNull(core.Create_For_Test(state));
            Assert.NotNull(core.Create_For_Test(modal));
            Assert.NotNull(core.Create_For_Test(cats));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] rows = new Frame_Row[3];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));

            string view = core.Get_Frame_View();
            // state 被 modal 压住——段落存在但 Tick 计数为 0
            Assert.Contains("#state_main\nTicks:0", view);
            // modal 与 cats 都在推进
            Assert.Contains("#modal_help\nTicks:3", view);
            Assert.Contains("#cats_counter\nTicks:3", view);
            core.Dispose();
        }

        /// <summary>
        /// 单个单元 View 抛异常只丢它自己那一段，其余段落照常聚合。
        /// </summary>
        [Fact]
        public void Frame_View_Should_Isolate_Throwing_Unit()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Throwing_State bad = new Throwing_State();
            Stub_Cats cats = new Stub_Cats("cats_counter");
            Assert.NotNull(core.Create_For_Test(bad));
            Assert.NotNull(core.Create_For_Test(cats));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] rows = new Frame_Row[1];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));

            string view = core.Get_Frame_View();
            Assert.Contains("#Frame", view);
            Assert.Contains("#cats_counter", view);
            Assert.DoesNotContain("state_bad", view);
            Assert.Equal(Core_State.Running, core.Core_State);
            core.Dispose();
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
