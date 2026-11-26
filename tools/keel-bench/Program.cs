using System;
using System.Diagnostics;
using Keel_Main;
using Keel_Tree;

namespace Keel_Bench
{
    /// <summary>
    /// 纯内核吞吐基准——推满帧池后 Dispose 排空，测「一秒能跑多少帧」。
    /// 三种装配形态：空内核（只算调度开销）/ 单个 cats / 四类各一。
    /// </summary>
    public static class Program
    {
        /// <summary>
        /// 每个场景的帧数。
        /// </summary>
        private const int Frame_Count = 200000;

        /// <summary>
        /// 入口。
        /// </summary>
        public static void Main()
        {
            Console.WriteLine("[bench] core=" + Environment.ProcessorCount.ToString() + " logical cpu ｜ runtime=" + Environment.Version.ToString());
            Measure("empty", Empty_Assemble, Empty_Rows);
            Measure("one_cats", One_Cats_Assemble, Empty_Rows);
            Measure("four_kinds", Four_Kinds_Assemble, Empty_Rows);
            Measure("three_slots", Three_Slots_Assemble, Slot_Rows);
            Measure("three_slots_probe", Three_Slots_Assemble, Probe_Rows);
        }

        /// <summary>
        /// 空内核——只含调度开销。
        /// </summary>
        /// <param name="core">内核实例。</param>
        private static void Empty_Assemble(K_Core core)
        {
        }

        /// <summary>
        /// 单个 cats 单元。
        /// </summary>
        /// <param name="core">内核实例。</param>
        private static void One_Cats_Assemble(K_Core core)
        {
            core.Register_Cats(new Bench_Cats());
        }

        /// <summary>
        /// 四类各一个单元。
        /// </summary>
        /// <param name="core">内核实例。</param>
        private static void Four_Kinds_Assemble(K_Core core)
        {
            core.State_Set(new Bench_State());
            core.Modal_Push(new Bench_Modal());
            core.Register_Dogs(new Bench_Dogs());
            core.Register_Cats(new Bench_Cats());
        }

        /// <summary>
        /// 单个 cats + 每帧三槽全满（含探针）——最重的一档。
        /// </summary>
        /// <param name="core">内核实例。</param>
        private static void Three_Slots_Assemble(K_Core core)
        {
            core.Register_Cats(new Bench_Cats());
            core.Register_Command(new Bench_Handler());
        }

        /// <summary>
        /// 跑一个场景——首轮热身，次轮取结果。
        /// </summary>
        /// <param name="name">场景名。</param>
        /// <param name="assemble">装配动作。</param>
        private static void Measure(string name, Action<K_Core> assemble, Func<Frame_Row[]> build_rows)
        {
            for (int round = 0; round < 2; round = round + 1)
            {
                K_Core core = new K_Core(false);
                assemble(core);
                core.Start("bench");
                Frame_Row[] rows = build_rows();
                Stopwatch watch = Stopwatch.StartNew();
                core.Push_Frames(rows);
                core.Dispose();
                watch.Stop();
                if (round == 1)
                {
                    double ms = watch.Elapsed.TotalMilliseconds;
                    double fps = Frame_Count / (ms / 1000.0);
                    Console.WriteLine("[bench] " + name
                        + " ｜ frames=" + Frame_Count.ToString()
                        + " ｜ ms=" + ms.ToString("F1")
                        + " ｜ fps=" + fps.ToString("F0"));
                }
            }
        }

        /// <summary>
        /// 空帧批——纯调度开销。
        /// </summary>
        /// <returns>帧数组。</returns>
        private static Frame_Row[] Empty_Rows()
        {
            return new Frame_Row[Frame_Count];
        }

        /// <summary>
        /// 三槽全满批——两条普通指令 + 一条系统层空指令段（不触发探针）。
        /// </summary>
        /// <returns>帧数组。</returns>
        private static Frame_Row[] Slot_Rows()
        {
            Frame_Row[] rows = new Frame_Row[Frame_Count];
            for (int i = 0; i < Frame_Count; i = i + 1)
            {
                Frame_Row row = new Frame_Row();
                row.Slot_Count = 3;
                row.Slots[0] = Build_Slot(0, 2, 1, 7);
                row.Slots[1] = Build_Slot(1, 2, 2, 8);
                row.Slots[2] = Build_Slot(2, 2, 1, 9);
                rows[i] = row;
            }
            return rows;
        }

        /// <summary>
        /// 三槽 + 一条探针——最重的一档（每帧打点 + 每帧聚合画面帧）。
        /// </summary>
        /// <returns>帧数组。</returns>
        private static Frame_Row[] Probe_Rows()
        {
            Frame_Row[] rows = new Frame_Row[Frame_Count];
            for (int i = 0; i < Frame_Count; i = i + 1)
            {
                Frame_Row row = new Frame_Row();
                row.Slot_Count = 3;
                row.Slots[0] = Build_Slot(0, 2, 1, 7);
                row.Slots[1] = Build_Slot(1, 2, 2, 8);
                row.Slots[2] = Build_Probe_Slot(Probe_Ids.Probe_Command_Core_Info);
                rows[i] = row;
            }
            return rows;
        }

        /// <summary>
        /// 造一条普通指令槽。
        /// </summary>
        /// <param name="owner">发起者。</param>
        /// <param name="system_id">系统段。</param>
        /// <param name="command_id">指令号。</param>
        /// <param name="arg_1">参数。</param>
        /// <returns>槽。</returns>
        private static Frame_Slot Build_Slot(int owner, int system_id, int command_id, int arg_1)
        {
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = owner;
            slot.Op = (system_id << 16) | command_id;
            slot.Arg_1 = arg_1;
            slot.Arg_2 = 0;
            return slot;
        }

        /// <summary>
        /// 造一条探针槽。
        /// </summary>
        /// <param name="kind">探针种类。</param>
        /// <returns>槽。</returns>
        private static Frame_Slot Build_Probe_Slot(int kind)
        {
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = -1;
            slot.Op = (Probe_Ids.Probe_System_Id << 16) | kind;
            slot.Arg_1 = 0;
            slot.Arg_2 = 0;
            return slot;
        }
    }

    /// <summary>
    /// 空命令处理者——占系统段 2，让三槽场景不落到「未登记」分支。
    /// </summary>
    internal sealed class Bench_Handler : I_Command_Handler
    {
        /// <summary>
        /// 收到的指令条数。
        /// </summary>
        private int _count;

        /// <summary>
        /// 负责的系统段。
        /// </summary>
        public int System_Id
        {
            get
            {
                return 2;
            }
        }

        /// <summary>
        /// 空处理。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">本槽。</param>
        public void Handle_Command(Frame_Span span, Frame_Slot slot)
        {
            _count = _count + 1;
        }
    }

    /// <summary>
    /// 空 cats 单元——只占一个调用位。
    /// </summary>
    internal sealed class Bench_Cats : I_Cats_Unit
    {
        /// <summary>
        /// 被调用次数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "bench.cats";
            }
        }

        /// <summary>
        /// 空推进。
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
            return "————bench.cats——————\nTicks：" + _ticks.ToString() + "\n";
        }

        /// <summary>
        /// 画面片段。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            return "————bench.cats——————\nTicks：" + _ticks.ToString() + "\n";
        }
    }

    /// <summary>
    /// 空 dogs 单元。
    /// </summary>
    internal sealed class Bench_Dogs : I_Dogs_Unit
    {
        /// <summary>
        /// 被调用次数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "bench.dogs";
            }
        }

        /// <summary>
        /// 空推进。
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
            return "————bench.dogs——————\nTicks：" + _ticks.ToString() + "\n";
        }

        /// <summary>
        /// 画面片段。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            return "————bench.dogs——————\nTicks：" + _ticks.ToString() + "\n";
        }
    }

    /// <summary>
    /// 空 state 单元。
    /// </summary>
    internal sealed class Bench_State : I_State_Unit
    {
        /// <summary>
        /// 被调用次数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "bench.state";
            }
        }

        /// <summary>
        /// 空推进。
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
            return "————bench.state——————\nTicks：" + _ticks.ToString() + "\n";
        }

        /// <summary>
        /// 画面片段。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            return "————bench.state——————\nTicks：" + _ticks.ToString() + "\n";
        }
    }

    /// <summary>
    /// 空 modal 单元。
    /// </summary>
    internal sealed class Bench_Modal : I_Modal_Unit
    {
        /// <summary>
        /// 被调用次数。
        /// </summary>
        private int _ticks;

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "bench.modal";
            }
        }

        /// <summary>
        /// 空推进。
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
            return "————bench.modal——————\nTicks：" + _ticks.ToString() + "\n";
        }

        /// <summary>
        /// 画面片段。
        /// </summary>
        /// <returns>View 串。</returns>
        public string Get_View()
        {
            return "————bench.modal——————\nTicks：" + _ticks.ToString() + "\n";
        }
    }
}
