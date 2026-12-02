using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K1 冒烟——推 10 帧，断言 cats 单元被调用 10 次且帧号依次 0..9。
    /// </summary>
    public class K_Core_Smoke_Tests
    {
        /// <summary>
        /// 假 cats 单元——只记录被调用的帧号，不持有演进数据。
        /// </summary>
        private sealed class Fake_Cats_Unit : I_Cats_Unit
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
            /// 被调用时的帧号记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _frame_indexes;
            /// <summary>
            /// 最近一帧收到的逻辑步长（毫秒）——用于断言内核把 Step_Ms 注入了入参。
            /// </summary>
            private int _last_step_ms;

            /// <summary>
            /// 构造记录器。
            /// </summary>
            public Fake_Cats_Unit()
            {
                _frame_indexes = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Fake_Cats";
                }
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

            /// <summary>
            /// 取帧号记录副本（加锁快照，供断言使用）。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Frame_Indexes()
            {
                lock (_frame_indexes)
                {
                    return new List<int>(_frame_indexes);
                }
            }
            /// <summary>
            /// 最近一帧收到的逻辑步长（毫秒）。
            /// </summary>
            public int Last_Step_Ms
            {
                get
                {
                    return _last_step_ms;
                }
            }

            /// <summary>
            /// 每帧记录一次帧号。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_frame_indexes)
                {
                    _frame_indexes.Add(span.Frame_Index);
                    _last_step_ms = span.Step_Ms;
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_Cats\nTotal:帧号记录器\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Cats\nCount:" + Get_Frame_Indexes().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 装配期注册 cats → 启动 → 推 10 帧 → 调用 10 次、帧号 0..9、Pending 归零。
        /// </summary>
        [Fact]
        public void Push_Ten_Frames_Should_Tick_Ten_Times()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));

            Fake_Cats_Unit unit = new Fake_Cats_Unit();
            Assert.NotNull(core.Create_For_Test(unit));
            Assert.True(unit.Unit_ID > 0);

            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            Assert.Equal(Core_State.Running, core.Core_State);

            Frame_Row[] rows = new Frame_Row[10];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));

            bool drained = Wait_For_Drain(core, 3000);
            Assert.True(drained);

            List<int> indexes = unit.Get_Frame_Indexes();
            Assert.Equal(10, indexes.Count);
            for (int i = 0; i < indexes.Count; i = i + 1)
            {
                Assert.Equal(i, indexes[i]);
            }
            Assert.Equal(16, unit.Last_Step_Ms);
            Assert.Equal(9, core.Frame_Index);
            Assert.Equal(0, core.Pending_Count);
            Assert.Equal(1000, core.Pool_Watermark);

            core.Dispose();
            Assert.Equal(Core_State.Stopped, core.Core_State);
            Assert.Equal(Push_Result.Push_Rejected_Stopped, core.Push_Frame(default(Frame_Row)));
        }
        /// <summary>
        /// 帧耗时窗口——推 10 帧后快照含单帧 / 平均 / 峰值三字段，且峰值不小于平均。
        /// </summary>
        [Fact]
        public void Core_Info_Should_Expose_Frame_Cost_Window()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] rows = new Frame_Row[10];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));

            string info = core.Get_Core_Info();
            Assert.Contains("Frame_Cost_Ns:", info);
            Assert.Contains("Frame_Cost_Avg_Ns:", info);
            Assert.Contains("Frame_Cost_Max_Ns:", info);

            long average = Parse_Info_Value(info, "Frame_Cost_Avg_Ns");
            long peak = Parse_Info_Value(info, "Frame_Cost_Max_Ns");
            Assert.True(average >= 0);
            Assert.True(peak >= average);

            core.Dispose();
        }
        /// <summary>
        /// Unit 段——快照含当前态 / modal 层数与栈顶 / cats 与 dogs 清单。
        /// </summary>
        [Fact]
        public void Core_Info_Should_Expose_Units_Section()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Fake_Cats_Unit cats = new Fake_Cats_Unit();
            Assert.NotNull(core.Create_For_Test(cats));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] rows = new Frame_Row[3];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            Assert.True(Wait_For_Drain(core, 3000));

            string info = core.Get_Core_Info();
            Assert.Contains("#Units", info);
            Assert.Contains("State:", info);
            Assert.Contains("Modal_Count:0", info);
            Assert.Contains("Modal_Top:", info);
            Assert.Contains("Cats_Count:2", info);
            Assert.Contains("Cats:Fake_Cats|2|1", info);
            Assert.Contains("Dogs_Count:0", info);
            core.Dispose();
        }
        /// <summary>
        /// 从 Core Info 串取某键的值——按行匹配「Key:值」。
        /// </summary>
        /// <param name="info">Core Info 串。</param>
        /// <param name="key">键名。</param>
        /// <returns>解析出的数值；未命中返回 -1。</returns>
        private static long Parse_Info_Value(string info, string key)
        {
            string prefix = key + ":";
            string[] lines = info.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.StartsWith(prefix) == true)
                {
                    return long.Parse(line.Substring(prefix.Length));
                }
            }
            return -1;
        }

        /// <summary>
        /// 未启动的内核拒收帧。
        /// </summary>
        [Fact]
        public void Push_Before_Start_Should_Be_Rejected()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Assert.Equal(Core_State.Stopped, core.Core_State);
            Assert.Equal(Push_Result.Push_Rejected_Stopped, core.Push_Frame(default(Frame_Row)));
            Assert.Equal(-1, core.Frame_Index);
            Assert.Equal(0, core.Pending_Count);
            core.Dispose();
        }

        /// <summary>
        /// 数据区块注册 / 取用 / 台账三段串格式。
        /// </summary>
        [Fact]
        public void Data_Space_Should_Register_And_Report()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            core.Data.Add_Block_Long(1000, 4, "单位坐标");
            core.Data.Add_Block_Int(0, 2, "玩家位置");

            long[] read_back = core.Data.Get_Long(1000).ToArray();
            Assert.Equal(4, read_back.Length);
            core.Data.Get_Long(1000)[1] = 42L;
            Assert.Equal(42L, core.Data.Get_Long_Read(1000)[1]);

            string info = core.Data.Get_Space_Info();
            Assert.Contains("#Int", info);
            Assert.Contains("0:玩家位置", info);
            Assert.Contains("#Long", info);
            Assert.Contains("1000:单位坐标", info);
            Assert.Contains("#Bool", info);
            Assert.Contains("#Str", info);
            core.Dispose();
        }

        /// <summary>
        /// 创建后销毁 → 单元不再被调用。
        /// </summary>
        [Fact]
        public void Destroy_Should_Stop_Ticking()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Fake_Cats_Unit unit = new Fake_Cats_Unit();
            core.Create_For_Test(unit);

            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            Frame_Row[] first = new Frame_Row[3];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(first));
            Assert.True(Wait_For_Drain(core, 3000));
            Assert.Equal(3, unit.Get_Frame_Indexes().Count);

            Assert.Equal(Control_Result.Control_OK, core.Destroy(unit.Unit_ID));
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(unit.Unit_ID));

            Frame_Row[] second = new Frame_Row[2];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(second));
            Assert.True(Wait_Until(core, 4));
            // 注销在帧末生效——生效前的最后一帧（帧 3）仍执行，此后不再调用
            Assert.Equal(4, unit.Get_Frame_Indexes().Count);
            core.Dispose();
        }

        /// <summary>
        /// 等待池排空——帧号追平且待执行数归零。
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
                    return true;
                }
                Thread.Sleep(10);
                waited = waited + 10;
            }
            return false;
        }

        /// <summary>
        /// 等待帧号推进到指定值。
        /// </summary>
        /// <param name="core">内核实例。</param>
        /// <param name="target_frame">目标帧号。</param>
        /// <returns>已推进返回 true。</returns>
        private static bool Wait_Until(K_Core core, int target_frame)
        {
            int waited = 0;
            while (waited < 3000)
            {
                if (core.Frame_Index >= target_frame && core.Pending_Count == 0)
                {
                    return true;
                }
                Thread.Sleep(10);
                waited = waited + 10;
            }
            return false;
        }
    }
}
