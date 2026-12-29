namespace Keel_Main
{
    /// <summary>
    /// 寻路分段计时读数——建图三段（位图 / HPA / 合计）+ 查询五段（起点簇内 / 终点簇内 / 抽象 A* / 重构 / 拉直输出）+ 合计与扩展节点数。
    /// 诊断量：不进块、不进快照、不参与确定性演进；单位微秒（Stopwatch 时间戳换算）。
    /// </summary>
    public struct KSM_Path_Timing
    {
        /// <summary>
        /// 建图·可通行位图段（微秒）。
        /// </summary>
        public long Build_Bitmap_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 建图·HPA 门户抽象段（微秒）。
        /// </summary>
        public long Build_Hpa_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 建图合计（微秒）——位图段起至建图返回。
        /// </summary>
        public long Build_Total_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询·起点簇内 Dijkstra（微秒）。
        /// </summary>
        public long Query_Local_Start_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询·终点簇内 Dijkstra（微秒）。
        /// </summary>
        public long Query_Local_Goal_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询·抽象 A* 段（微秒）——含种子与终点代价装填。
        /// </summary>
        public long Query_Abstract_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询·重构段（微秒）——抽象路径回溯与逐簇细化（含同簇直通的父链回溯）。
        /// </summary>
        public long Query_Reconstruct_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询·拉直与写航点段（微秒）。
        /// </summary>
        public long Query_Output_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 查询合计（微秒）——Run_Query 全程（不含建图）。
        /// </summary>
        public long Query_Total_Us
        {
            get;
            set;
        }

        /// <summary>
        /// 抽象 A* 扩展节点数（本轮查询）。
        /// </summary>
        public int Query_Expand_Count
        {
            get;
            set;
        }
    }
}
