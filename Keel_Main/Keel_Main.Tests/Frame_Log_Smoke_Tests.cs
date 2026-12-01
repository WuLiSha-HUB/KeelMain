using System.IO;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 帧落盘冒烟——稀疏规则、帧行形态、录像头骨架、内存窗口回收。
    /// 全程用内存 IO 替身，不碰真实磁盘。
    /// </summary>
    public class Frame_Log_Smoke_Tests
    {
        /// <summary>
        /// 空帧整帧不落；有内容帧落标题 + 稀疏槽 / 轴 KV。
        /// </summary>
        [Fact]
        public void Frame_Log_Should_Skip_Empty_Frames_And_Write_Content_Only()
        {
            File_IO_Fake io = new File_IO_Fake();
            Log_Fake log = new Log_Fake();
            KRT_Frame_Log frame_log = new KRT_Frame_Log(io, log, true, "MEM/run");

            frame_log.Append(0, default(Frame_Row));

            Frame_Row row = default(Frame_Row);
            row.Slot_Count = 1;
            row.Slots[0].Owner = 2;
            row.Slots[0].Op = 131074;
            row.Slots[0].Arg_1 = 7;
            row.Axis[0] = 1000;
            frame_log.Append(1, row);

            Frame_Row empty_slots = default(Frame_Row);
            empty_slots.Slot_Count = 2;
            frame_log.Append(2, empty_slots);

            frame_log.Flush_Once();
            string text = io.Read_Text(Path.Combine("MEM/run", "frames.txt"));
            Assert.Contains("Kind:Frame_Log", text);
            Assert.Contains("#1\n", text);
            Assert.DoesNotContain("#0\n", text);
            Assert.DoesNotContain("#2\n", text);
            Assert.Contains("Slot:0|2|131074|7|0", text);
            Assert.Contains("Axis:0|1000", text);
            frame_log.Dispose();
        }

        /// <summary>
        /// 录像头只写一次，字段与结构常量齐备。
        /// </summary>
        [Fact]
        public void Frame_Log_Should_Write_Head_Skeleton_Once()
        {
            File_IO_Fake io = new File_IO_Fake();
            Log_Fake log = new Log_Fake();
            KRT_Frame_Log frame_log = new KRT_Frame_Log(io, log, true, "MEM/run");

            frame_log.Write_Head_Once("host_demo", 16, 1000, 400);
            frame_log.Write_Head_Once("ignored", 32, 1, 1);

            string text = io.Read_Text(Path.Combine("MEM/run", "framehead.txt"));
            Assert.Contains("Kind:Frame_Head", text);
            Assert.Contains("#Head\n", text);
            Assert.Contains("Seed:host_demo", text);
            Assert.Contains("Step_Ms:16", text);
            Assert.Contains("Slot_Max:8", text);
            Assert.Contains("Player_Max:3", text);
            Assert.Contains("Pool_Watermark:1000", text);
            Assert.Contains("Pool_Reclaim_Count:400", text);
            Assert.DoesNotContain("ignored", text);
            frame_log.Dispose();
        }

        /// <summary>
        /// 长跑后内存池长度落回窗口区间（600–1000 帧）——回收按 1000 触发、单次 400。
        /// </summary>
        [Fact]
        public void Core_Pool_Should_Stay_Within_Window()
        {
            K_Core core = new K_Core(false, new Test_Boot_State(), Core_Start.New_Game("test_seed"));
            core.Start();
            Frame_Row[] rows = new Frame_Row[3000];
            core.Push_Frames(rows);
            core.Dispose();

            Assert.True(core.Pool_Count <= 1000);
            Assert.True(core.Pool_Count >= 600);
        }

        /// <summary>
        /// 帧池回收是常态机制——回收本身不出声，日志里不出现回收条目（失败才由帧落盘模块出声）。
        /// </summary>
        [Fact]
        public void Reclaim_Should_Not_Emit_Log()
        {
            K_Core core = new K_Core(false, new Test_Boot_State(), Core_Start.New_Game("test_seed"));
            core.Start();
            Frame_Row[] rows = new Frame_Row[3000];
            core.Push_Frames(rows);
            core.Dispose();

            KRT_Log log = (KRT_Log)core.Log;
            int count;
            string text = log.Pull_Logs(out count);
            Assert.Contains("内核启动", text);
            Assert.DoesNotContain("帧池回收", text);
        }
    }
}
