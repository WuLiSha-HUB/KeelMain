using System;
using System.Collections.Generic;
using Keel_Main;
using Keel_Runtime;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 复现链集成冒烟——起点快照 + 录像帧序列 → 重放 → 终态逐字节一致。
    /// 「同输入 + 同帧序 = 同结果」的消费点判据：帧序列里只要有一步没被如实重放，比对必红。
    /// </summary>
    public class Replay_Chain_Tests
    {
        /// <summary>
        /// 录像重放:同一份录像跑两遍，终态逐字节相同，且确实比起点推进了状态。
        /// </summary>
        [Fact]
        public void Replay_Should_Reproduce_Final_State()
        {
            File_IO_Fake io = new File_IO_Fake();
            string dir = "MEM/run";
            io.Create_Directory(dir);
            io.Write_Text(System.IO.Path.Combine(dir, "frames.txt"), Build_Recording(16));
            K_Frame_Reader reader = new K_Frame_Reader(io);
            Frame_Row[] rows;
            Assert.Equal(Frame_Read_Result.Read_OK, reader.Read_Frames(dir, out rows));
            Assert.Equal(16, rows.Length);

            K_Core origin = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_chain", Counter_Boot_State.Key), Register_Types);
            string start_pack = origin.Data.Get_Pack();
            origin.Dispose();

            string first = Replay_To_End(start_pack, rows);
            string second = Replay_To_End(start_pack, rows);
            Assert.Equal(first, second);
            Assert.NotEqual(start_pack, first);
        }

        /// <summary>
        /// 负例:录像里少推一帧，终态即与完整重放不同——比对判据确实会变红。
        /// </summary>
        [Fact]
        public void Replay_Should_Differ_When_Frame_Missing()
        {
            File_IO_Fake io = new File_IO_Fake();
            string dir = "MEM/run";
            io.Create_Directory(dir);
            io.Write_Text(System.IO.Path.Combine(dir, "frames.txt"), Build_Recording(16));
            K_Frame_Reader reader = new K_Frame_Reader(io);
            Frame_Row[] rows;
            Assert.Equal(Frame_Read_Result.Read_OK, reader.Read_Frames(dir, out rows));

            K_Core origin = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_chain", Counter_Boot_State.Key), Register_Types);
            string start_pack = origin.Data.Get_Pack();
            origin.Dispose();

            Frame_Row[] truncated = new Frame_Row[rows.Length - 1];
            for (int i = 0; i < truncated.Length; i = i + 1)
            {
                truncated[i] = rows[i];
            }
            string full = Replay_To_End(start_pack, rows);
            string short_one = Replay_To_End(start_pack, truncated);
            Assert.NotEqual(full, short_one);
        }
        /// <summary>
        /// 登记本测试用到的单元类型——首态与计数单元都按键控创建，复原路径据此重建。
        /// </summary>
        /// <param name="session">会话（注册表所在）。</param>
        private static void Register_Types(KRT_Session session)
        {
            session.Register_State(Counter_Boot_State.Key, (I_Core core) => new Counter_Boot_State(core));
            session.Register_Cats(Counter_Cats.Key, (I_Core core) => new Counter_Cats(core.Data));
        }

        /// <summary>
        /// 把一段帧序列喂给由起点快照重建的内核，返回终态包。
        /// </summary>
        /// <param name="start_pack">起点快照文本（帧号 -1 的装配后状态）。</param>
        /// <param name="rows">帧序列（下标即帧号）。</param>
        /// <returns>终态包文本。</returns>
        private static string Replay_To_End(string start_pack, Frame_Row[] rows)
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.From_Snapshot(Core_Snapshot.Of(-1, start_pack)), Register_Types);
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            core.Push_Frames(rows);
            for (int i = 0; i < 400; i = i + 1)
            {
                if (core.Pending_Count == 0 && core.Frame_Index >= rows.Length - 1)
                {
                    break;
                }
                System.Threading.Thread.Sleep(5);
            }
            string pack = core.Data.Get_Pack();
            string view = core.Get_Frame_View();
            core.Dispose();
            return pack + "\n----\n" + view;
        }

        /// <summary>
        /// 构造一段录像文本——每帧一条计数指令（系统段 1 · 指令号 1 · Arg_1 = 1）。
        /// </summary>
        /// <param name="frame_count">帧数。</param>
        /// <returns>frames.txt 全文。</returns>
        private static string Build_Recording(int frame_count)
        {
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.Append("#Keel\n");
            builder.Append("Protocol:" + KRT_Text.Protocol_Text + "\n");
            builder.Append("Kind:Frame_Log\n");
            for (int i = 0; i < frame_count; i = i + 1)
            {
                builder.Append("#" + i.ToString() + "\n");
                builder.Append("Slot:0|0|" + ((1 << 16) | 1).ToString() + "|1|0\n");
            }
            return builder.ToString();
        }

        /// <summary>
        /// 计数启动态替身——启动帧建计数块与计数单元。
        /// </summary>
        private sealed class Counter_Boot_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.counter_boot";

            /// <summary>
            /// 内核入口——由工厂注入（依赖经工厂注入，不再构造后回填）。
            /// </summary>
            private readonly I_Core _core;

            /// <summary>
            /// 构造启动态替身。
            /// </summary>
            /// <param name="core">内核入口。</param>
            public Counter_Boot_State(I_Core core)
            {
                _core = core;
            }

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
                return Array.Empty<int>();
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
            /// 启动帧——建计数块与计数单元（两端装配一致，复原才对齐）。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                if (_core == null)
                {
                    return;
                }
                _core.Data.Add_Block_Int(1000, 1, "计数");
                _core.Create_Cats(Counter_Cats.Key);
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Boot\nTotal:计数装配\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 计数 cats 单元——响应指令码 (1 &lt;&lt; 16) | 1，把计数块按 Arg_1 累加。
        /// </summary>
        private sealed class Counter_Cats : I_Cats_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.counter_cats";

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
            /// 本单元声明的指令码。
            /// </summary>
            private const int Count_Op = (1 << 16) | 1;

            /// <summary>
            /// 数据区入口——取计数块供画面帧输出（注入依赖，非演进状态）。
            /// </summary>
            private readonly I_Data_Space _data;

            /// <summary>
            /// 构造计数单元。
            /// </summary>
            /// <param name="data">数据区入口。</param>
            public Counter_Cats(I_Data_Space data)
            {
                _data = data;
            }

            /// <summary>
            /// 实例号。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号。
            /// </summary>
            private int _type_id;

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "cats.counter";
                }
            }

            /// <summary>
            /// 实例号——创建后不变。
            /// </summary>
            public int Unit_ID
            {
                get
                {
                    return _unit_id;
                }
            }

            /// <summary>
            /// 类型号——创建后不变。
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
            /// 本单元响应的指令码清单。
            /// </summary>
            /// <returns>指令码清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return new int[] { Count_Op };
            }

            /// <summary>
            /// 取指定指令码的处理委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>处理委托；未命中返回 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                if (op == Count_Op)
                {
                    return Handle_Count;
                }
                return null;
            }

            /// <summary>
            /// 每帧 Tick——本单元不需要逐帧动作。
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
                return "#cats.counter\nRole:计数\n";
            }

            /// <summary>
            /// 画面帧片段——输出计数块当前值（消费点判据：Unit 面随帧演进）。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                ReadOnlySpan<int> counter = _data.Get_Int_Read(1000);
                return "#cats.counter\n计数:" + counter[0].ToString() + "\n";
            }

            /// <summary>
            /// 计数指令处理——把计数块按 Arg_1 累加。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">命中的指令槽。</param>
            private void Handle_Count(Frame_Span span, Frame_Slot slot)
            {
                Span<int> counter = span.Data.Get_Int(1000);
                counter[0] = counter[0] + slot.Arg_1;
            }
        }
    }
}
