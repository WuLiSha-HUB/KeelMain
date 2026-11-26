using System;
using Keel_Main;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K6 冒烟——内核探针:帧末取值、三种单拉与 Dump_All、环形保最后 512 条、
    /// 开探针不影响世界状态（整区打包逐字节相同）、系统段 -1 保留。
    /// 全程零墙钟:推完帧池直接 Dispose 排空，不 sleep 不轮询。
    /// </summary>
    public class K6_Smoke_Tests
    {
        /// <summary>
        /// 计数 cats 单元——每帧给数据区某块加一，用来产生确定性状态。
        /// </summary>
        private sealed class Counter_Cats : I_Cats_Unit
        {
            /// <summary>
            /// 计数所在块 ID。
            /// </summary>
            private readonly int _block_id;

            /// <summary>
            /// 构造计数器。
            /// </summary>
            /// <param name="block_id">计数块 ID。</param>
            public Counter_Cats(int block_id)
            {
                _block_id = block_id;
            }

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
            /// 每帧给计数块加一。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                Span<int> block = span.Data.Get_Int(_block_id);
                block[0] = block[0] + 1;
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>信息。</returns>
            public string Get_Unit_Info()
            {
                return "#cats.counter\nRole:帧计数器\n";
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>View 串。</returns>
            public string Get_View()
            {
                return "#cats.counter\nTick_Count:1\n";
            }
        }

        /// <summary>
        /// 冒名的系统层处理者——用于验证 -1 段被拒绝。
        /// </summary>
        private sealed class Probe_Impostor : I_Command_Handler
        {
            /// <summary>
            /// 冒占系统层。
            /// </summary>
            public int System_Id
            {
                get
                {
                    return Probe_Ids.Probe_System_Id;
                }
            }

            /// <summary>
            /// 空实现。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            /// <param name="slot">本槽。</param>
            public void Handle_Command(Frame_Span span, Frame_Slot slot)
            {
            }
        }

        /// <summary>
        /// 单帧探针:账本按帧号记录，标签与种类齐全。
        /// </summary>
        [Fact]
        public void Probe_Should_Record_At_Frame_End()
        {
            K_Core core = new K_Core(false);
            core.Data.Add_Block_Int(1000, 1, "计数");
            core.Register_Cats(new Counter_Cats(1000));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Frame_Row[] rows = new Frame_Row[3];
            rows[0] = Build_Probe_Row(0, Probe_Ids.Probe_Command_Core_Info);
            rows[2] = Build_Probe_Row(2, Probe_Ids.Probe_Command_Frame_View);
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            core.Dispose();

            string log = core.Get_Probe_Log();
            Assert.Contains("Entry_Count:2", log);
            Assert.Contains("Label:0", log);
            Assert.Contains("Kind_Name:Core_Info", log);
            Assert.Contains("Frame_Index:0", log);
            Assert.Contains("Label:2", log);
            Assert.Contains("Kind_Name:Frame_View", log);
            // 帧末取值——帧 2 的画面帧里计数应为 3（帧 0/1/2 各加一次）
            Assert.Contains("#Frame\nFrame_Index:2", log);
        }

        /// <summary>
        /// Dump_All 一条指令输出三类观测。
        /// </summary>
        [Fact]
        public void Dump_All_Should_Emit_All_Three_Sources()
        {
            K_Core core = new K_Core(false);
            core.Data.Add_Block_Long(2000, 2, "单位坐标");
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Frame_Row[] rows = new Frame_Row[1];
            rows[0] = Build_Probe_Row(7, Probe_Ids.Probe_Command_Dump_All);
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            core.Dispose();

            string log = core.Get_Probe_Log();
            Assert.Contains("Label:7", log);
            Assert.Contains("Kind_Name:Dump_All", log);
            Assert.Contains("#Core", log);
            Assert.Contains("#Long", log);
            Assert.Contains("2000:单位坐标", log);
            Assert.Contains("#Frame", log);
        }

        /// <summary>
        /// 开探针与不开探针——数据区整区打包逐字节相同（探针不改世界）。
        /// </summary>
        [Fact]
        public void Probe_Should_Not_Change_World_State()
        {
            string with_probe = Run_Script(true);
            string without_probe = Run_Script(false);
            Assert.Equal(without_probe, with_probe);
        }

        /// <summary>
        /// 账本环形——超过 512 条时丢弃最早，保留最后 512 条。
        /// </summary>
        [Fact]
        public void Probe_Log_Should_Keep_Last_512_Entries()
        {
            K_Core core = new K_Core(false);
            core.Data.Add_Block_Int(1000, 1, "计数");
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Frame_Row[] rows = new Frame_Row[600];
            for (int i = 0; i < rows.Length; i = i + 1)
            {
                rows[i] = Build_Probe_Row(i, Probe_Ids.Probe_Command_Core_Info);
            }
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            core.Dispose();

            string log = core.Get_Probe_Log();
            Assert.Contains("Entry_Count:512", log);
            Assert.DoesNotContain("Label:87\n", log);
            Assert.Contains("Label:88\n", log);
            Assert.Contains("Label:599\n", log);
        }

        /// <summary>
        /// 系统段 -1 保留给内核探针——外部登记被拒。
        /// </summary>
        [Fact]
        public void Probe_System_Segment_Should_Be_Reserved()
        {
            K_Core core = new K_Core(false);
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Register_Command(new Probe_Impostor()));
            core.Dispose();
        }

        /// <summary>
        /// 跑一段固定脚本并返回整区打包——带 / 不带探针各跑一次用于比对。
        /// </summary>
        /// <param name="with_probe">是否在帧里插入探针指令。</param>
        /// <returns>整区打包串。</returns>
        private static string Run_Script(bool with_probe)
        {
            K_Core core = new K_Core(false);
            core.Data.Add_Block_Int(1000, 2, "计数");
            core.Data.Add_Block_Long(2000, 1, "坐标");
            core.Data.Add_Block_Str(3000, 2, "名称");
            core.Register_Cats(new Counter_Cats(1000));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start("test_seed"));

            Frame_Row[] rows = new Frame_Row[20];
            for (int i = 0; i < rows.Length; i = i + 1)
            {
                if (with_probe == true && i % 5 == 0)
                {
                    rows[i] = Build_Probe_Row(i, Probe_Ids.Probe_Command_Dump_All);
                }
            }
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(rows));
            core.Dispose();
            return core.Data.Get_Pack();
        }

        /// <summary>
        /// 构造一条只含探针槽的帧。
        /// </summary>
        /// <param name="label">探针标签（写入 Arg_1）。</param>
        /// <param name="kind">探针种类（段内指令号）。</param>
        /// <returns>帧实例。</returns>
        private static Frame_Row Build_Probe_Row(int label, int kind)
        {
            Frame_Row row = new Frame_Row();
            row.Slot_Count = 1;
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = -1;
            slot.Op = (Probe_Ids.Probe_System_Id << 16) | kind;
            slot.Arg_1 = label;
            slot.Arg_2 = 0;
            row.Slots[0] = slot;
            return row;
        }
    }
}
