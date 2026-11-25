namespace Keel_Tree
{
    /// <summary>
    /// Keel 用户数据目录的单点——各模块拼路径一律引用此处的目录名常量。
    /// 主根挂在操作系统用户数据目录下，各子目录按用途分列：观测发现层、运行日志……。
    /// </summary>
    public static class Keel_Dirs
    {
        /// <summary>
        /// Keel 系列用户目录主根名——各 Keel 工具与模块共用。
        /// </summary>
        public const string Keel_Dir_Root = "KeelGames";

        /// <summary>
        /// 运行日志目录名——内核实例每次启动在其下建一个时间戳子目录。
        /// </summary>
        public const string Runtime_Log_Dir = "runtimelog";

        /// <summary>
        /// 观测发现层目录名——跨进程发现用的实例卡目录。
        /// </summary>
        public const string Obs_Dir = "keel_obs";
    }
}
