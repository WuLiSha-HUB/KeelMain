using System.Collections.Generic;
using Keel_Main;
using Keel_Runtime;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 复现链冒烟——帧回读（空帧补齐 / 乱序拒绝 / 缺失）· 快照往返 · 随机源确定性。
    /// 全程零墙钟：推完帧池即排空断言；文件面走内存 IO 替身。
    /// </summary>
    public class Replay_Smoke_Tests
    {
        /// <summary>
        /// 帧回读:稀疏录像按空帧补齐，帧数与内容吻合。
        /// </summary>
        [Fact]
        public void Read_Frames_Should_Fill_Gaps()
        {
            File_IO_Fake io = new File_IO_Fake();
            string dir = "MEM/run";
            io.Create_Directory(dir);
            string path = System.IO.Path.Combine(dir, "frames.txt");
            io.Write_Text(path, "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Frame_Log\n#3\nSlot:0|0|131074|7|0\n#5\nAxis:1|500\n");
            K_Frame_Reader reader = new K_Frame_Reader(io);
            Frame_Row[] rows;
            Frame_Read_Result result = reader.Read_Frames(dir, out rows);
            Assert.Equal(Frame_Read_Result.Read_OK, result);
            Assert.Equal(6, rows.Length);
            Assert.Equal(1, rows[3].Slot_Count);
            Assert.Equal(131074, rows[3].Slots[0].Op);
            Assert.Equal(7, rows[3].Slots[0].Arg_1);
            Assert.Equal(0, rows[4].Slot_Count);
            Assert.Equal(500, rows[5].Axis[1]);
        }

        /// <summary>
        /// 帧回读:帧号重复或回退一律拒绝（帧序不可还原）。
        /// </summary>
        [Fact]
        public void Read_Frames_Should_Reject_Out_Of_Order()
        {
            File_IO_Fake io = new File_IO_Fake();
            string dir = "MEM/run";
            io.Create_Directory(dir);
            io.Write_Text(System.IO.Path.Combine(dir, "frames.txt"), "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Frame_Log\n#5\n#3\n");
            K_Frame_Reader reader = new K_Frame_Reader(io);
            Frame_Row[] rows;
            Frame_Read_Result result = reader.Read_Frames(dir, out rows);
            Assert.Equal(Frame_Read_Result.Read_Fail_Order, result);
        }

        /// <summary>
        /// 帧回读:文件缺失与协议不符各自返回对应码。
        /// </summary>
        [Fact]
        public void Read_Frames_Should_Report_Missing_And_Protocol()
        {
            File_IO_Fake io = new File_IO_Fake();
            K_Frame_Reader reader = new K_Frame_Reader(io);
            Frame_Row[] rows;
            Assert.Equal(Frame_Read_Result.Read_Fail_Missing, reader.Read_Frames("MEM/none", out rows));
            string dir = "MEM/run";
            io.Create_Directory(dir);
            io.Write_Text(System.IO.Path.Combine(dir, "frames.txt"), "#Keel\nProtocol:9.9\nKind:Frame_Log\n#1\n");
            Assert.Equal(Frame_Read_Result.Read_Fail_Protocol, reader.Read_Frames(dir, out rows));
        }
        /// <summary>
        /// 登记本测试用到的单元类型——首态按键控创建，复原路径据此重建。
        /// </summary>
        /// <param name="session">会话（注册表所在）。</param>
        private static void Register_Types(KRT_Session session)
        {
            session.Register_State(Block_Boot_State.Key, (I_Core core) => new Block_Boot_State(core));
        }

        /// <summary>
        /// 快照往返:一段推进后的状态写入快照，新内核由此复原，状态逐字节相同。
        /// </summary>
        [Fact]
        public void Snapshot_Should_Roundtrip_State()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_snap", Block_Boot_State.Key), Register_Types);
            Assert.Equal(Core_Start_Result.Start_OK, source.Start());
            Frame_Row[] pushes = new Frame_Row[10];
            source.Push_Frames(pushes);
            Wait_For_Drain(source);
            string pack = source.Data.Get_Pack();
            int frame_index = source.Frame_Index;
            source.Dispose();
            Assert.True(frame_index >= 9);

            K_Core target = Test_Core_Factory.New_Core(false, Core_Start.From_Snapshot(Core_Snapshot.Of(frame_index, pack)), Register_Types);
            Assert.Equal(frame_index, target.Frame_Index);
            Assert.Equal(pack, target.Data.Get_Pack());
            target.Dispose();
        }

        /// <summary>
        /// 随机源:同种子同序列、异种子异序列。
        /// </summary>
        [Fact]
        public void Random_Should_Follow_Seed()
        {
            K_Core first = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_r"));
            Random_Source random_a = new Random_Source(first.Data);
            long a1 = random_a.Next_Long();
            long a2 = random_a.Next_Long();
            Assert.NotEqual(a1, a2);
            first.Dispose();

            K_Core second = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_r"));
            Random_Source random_b = new Random_Source(second.Data);
            Assert.Equal(a1, random_b.Next_Long());
            Assert.Equal(a2, random_b.Next_Long());
            second.Dispose();

            K_Core third = Test_Core_Factory.New_Core(false, Core_Start.New_Game("seed_other"));
            Random_Source random_c = new Random_Source(third.Data);
            Assert.NotEqual(a1, random_c.Next_Long());
            third.Dispose();
        }

        /// <summary>
        /// 等待池排空——待执行数归零且已有帧执行过。
        /// </summary>
        /// <param name="core">内核实例。</param>
        private static void Wait_For_Drain(K_Core core)
        {
            for (int i = 0; i < 200; i = i + 1)
            {
                if (core.Pending_Count == 0 && core.Frame_Index >= 0)
                {
                    return;
                }
                System.Threading.Thread.Sleep(5);
            }
        }

        /// <summary>
        /// 建块的启动态替身——启动帧里注册测试块，供复原告具对齐块清单。
        /// </summary>
        private sealed class Block_Boot_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.block_boot";

            /// <summary>
            /// 内核入口——由工厂注入（依赖经工厂注入，不再构造后回填）。
            /// </summary>
            private readonly I_Core _core;

            /// <summary>
            /// 构造启动态替身。
            /// </summary>
            /// <param name="core">内核入口。</param>
            public Block_Boot_State(I_Core core)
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
                return System.Array.Empty<int>();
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
            /// 启动帧——注册测试块（与源侧装配一致，复原才对齐）。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                if (_core == null)
                {
                    return;
                }
                _core.Data.Add_Block_Int(1000, 1, "计数");
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Boot\nTotal:建块占位\n";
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
    }
}
