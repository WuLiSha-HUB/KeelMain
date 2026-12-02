namespace Keel_Main
{
    /// <summary>
    /// 内核探针的指令号单点——系统段 -1（系统层），Op 落负数区间，肉眼可辨「内核发的」。
    /// 探针不改变演进：不写数据区、不碰帧序与注册表，只把取值写进独立账本。
    /// 语义：本帧全部阶段执行完毕后取值（End 之后），输出的就是这一帧完整跑完的世界。
    /// </summary>
    public static class Probe_Ids
    {
        /// <summary>
        /// 探针所在的系统段——系统层（负号段）。
        /// </summary>
        public const int Probe_System_Id = -1;

        /// <summary>
        /// 指令 1：一次输出全部探针内容（当前为 Core Info / Space Info / Frame View 三份；后续新增种类并入此指令）。
        /// </summary>
        public const int Probe_Command_Dump_All = 1;

        /// <summary>
        /// 指令 101：单独输出 Core Info。
        /// </summary>
        public const int Probe_Command_Core_Info = 101;

        /// <summary>
        /// 指令 102：单独输出 Space Info。
        /// </summary>
        public const int Probe_Command_Space_Info = 102;

        /// <summary>
        /// 指令 103：单独输出画面帧。
        /// </summary>
        public const int Probe_Command_Frame_View = 103;

        /// <summary>
        /// 指令 104：取一次状态快照并落盘——本帧全部阶段跑完后取值，写运行目录的 snapshot_&lt;帧号&gt;.txt。
        /// 快照即复原输入：帧号 + 数据区整区文本。
        /// </summary>
        public const int Probe_Command_Snapshot = 104;
    }
}
