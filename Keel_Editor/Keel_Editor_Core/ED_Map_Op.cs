namespace Keel_Editor_Core
{
    /// <summary>
    /// 行为类型——一型（平整化）；行为 = 决定「写什么值」，笔刷（`ED_Map_Brush_Type`）决定「写哪些槽位」
    /// （口径 → docs/editor.md §14.5 · K131）。
    /// </summary>
    public enum ED_Map_Op_Type
    {
        /// <summary>
        /// 平整化——取锚点高度值，笔刷内全部顶点写成该值（K132）。
        /// </summary>
        Flatten = 0
    }

    /// <summary>
    /// 行为入参——平整化用（`Layer` + `Brush_Type` + 坐标）；目标值取锚点（中心点）当前高度（K131）。
    /// </summary>
    public struct ED_Map_Op_Args
    {
        /// <summary>
        /// 目标属性层（决定采样点阵）。
        /// </summary>
        public ED_Map_Layer Layer { get; set; }

        /// <summary>
        /// 笔刷类型（决定写哪些槽位）。
        /// </summary>
        public ED_Map_Brush_Type Brush_Type { get; set; }

        /// <summary>
        /// 中心 X 下标（该层采样点坐标）。
        /// </summary>
        public int Center_X { get; set; }

        /// <summary>
        /// 中心 Y 下标（该层采样点坐标）。
        /// </summary>
        public int Center_Y { get; set; }

        /// <summary>
        /// 目标值（值域同 `ED_Map_Edit_Model` 原子写面）。
        /// </summary>
        public int Value { get; set; }
    }

    /// <summary>
    /// 行为接口——一型行为一实现，按键 `ED_Map_Op_Registry` 取用（K131）。
    /// 只负责改模型；一次执行 = 一次落盘由调用方负责。
    /// </summary>
    public interface ED_Map_Op
    {
        /// <summary>
        /// 读行为类型。
        /// </summary>
        /// <returns>行为类型。</returns>
        ED_Map_Op_Type Get_Type();

        /// <summary>
        /// 读行为键——稳定小写（`flatten`），由 `ED_Map_Op_Registry.Get_Type_Key` 单点定义。
        /// </summary>
        /// <returns>行为键。</returns>
        string Get_Key();

        /// <summary>
        /// 执行行为——把目标值写进笔刷覆盖的槽位（只改模型，不落盘）。
        /// </summary>
        /// <param name="model">地图可写副本。</param>
        /// <param name="args">行为入参。</param>
        /// <returns>`Edit_OK` 已写；`Edit_Rejected` 被拒。</returns>
        ED_Map_Edit_Result Apply(ED_Map_Edit_Model model, ED_Map_Op_Args args);
    }
}
