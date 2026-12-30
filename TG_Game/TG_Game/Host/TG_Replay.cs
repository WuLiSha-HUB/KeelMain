using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 回放器——从录像目录重建内核并重放：起点快照 + 帧序列 → 终态。
    /// 回放是套壳层的一种：内核不知道自己在回放，只是被喂帧（<c>design-online.md</c> §一）。
    /// 本类属逻辑层（可见 I_Core）；平台层只经门面，拿不到内核。
    /// </summary>
    public static class TG_Replay
    {
        /// <summary>
        /// 从录像目录重放到终帧——返回终态包文本，与录制侧的终态快照逐字节可比。
        /// </summary>
        /// <param name="run_dir">运行目录（含 snapshot_-1.txt 与 frames.txt）。</param>
        /// <param name="final_frame">输出——重放后的终帧号；失败为 -1。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>终态包文本；失败为空串。</returns>
        public static string Replay_To_End(string run_dir, out int final_frame, out string error)
        {
            final_frame = -1;
            error = string.Empty;
            I_Frame_Reader reader = new K_Frame_Reader();
            string start_text;
            Frame_Read_Result snapshot_result = reader.Read_Snapshot(run_dir, -1, out start_text);
            if (snapshot_result != Frame_Read_Result.Read_OK)
            {
                error = "起点快照读取失败 ｜ " + snapshot_result.ToString();
                return string.Empty;
            }
            Frame_Row[] rows;
            Frame_Read_Result frames_result = reader.Read_Frames(run_dir, out rows);
            if (frames_result != Frame_Read_Result.Read_OK)
            {
                error = "帧序列读取失败 ｜ " + frames_result.ToString();
                return string.Empty;
            }
            I_File_IO file_io = new KRT_File_IO();
            I_Runtime runtime = new KRT_Runtime(file_io, false);
            TG_Session.Load_Map(runtime, file_io);
            KRT_Session session = (KRT_Session)runtime.Open_Session();
            TG_Session.Register_Unit_Types(session, runtime.Map);
            I_Core core = TG_Session.Build_Core(session, Core_Start.From_Snapshot(Core_Snapshot.Of(-1, start_text)));
            core.Start();
            if (rows.Length > 0)
            {
                core.Push_Frames(rows);
            }
            Wait_For_Drain(core, rows.Length);
            string pack = core.Data.Get_Pack();
            final_frame = core.Frame_Index;
            core.Dispose();
            session.Dispose();
            return pack;
        }

        /// <summary>
        /// 等待池排空——待执行数归零且已跑到期望帧号。
        /// </summary>
        /// <param name="core">内核实例。</param>
        /// <param name="frame_count">期望跑完的帧数。</param>
        private static void Wait_For_Drain(I_Core core, int frame_count)
        {
            for (int i = 0; i < 600; i = i + 1)
            {
                if (core.Pending_Count == 0 && core.Frame_Index >= frame_count - 1)
                {
                    return;
                }
                System.Threading.Thread.Sleep(10);
            }
        }
    }
}
