namespace Keel_Editor_Core
{
    /// <summary>
    /// 行为类型——三型（平整化 / 悬崖 / 划线）；行为 = 决定「写什么值」，笔刷（`ED_Map_Brush_Type`）决定「写哪些槽位」
    /// （口径 → docs/editor.md §14.5 · K131）。
    /// </summary>
    public enum ED_Map_Op_Type
    {
        /// <summary>
        /// 平整化——取锚点高度值，笔刷内全部顶点写成该值（K132）。
        /// </summary>
        Flatten = 0,

        /// <summary>
        /// 悬崖——高度按坡向写入 + 通行子格随高度差联动（K133）。
        /// </summary>
        Cliff = 1,

        /// <summary>
        /// 划线——路径 → 采样点序列 → 沿用笔刷（K134）。
        /// </summary>
        Line = 2
    }

    /// <summary>
    /// 地图采样点坐标——该层采样点下标（`pass` 子格 / `terrain` 格 / `height` 顶点），一层一个坐标系（口径 → docs/editor.md §14.2 · K131）。
    /// 纯值类型；不进序列化。
    /// </summary>
    public struct ED_Map_Point
    {
        /// <summary>
        /// 采样点 X 下标。
        /// </summary>
        public int X { get; set; }

        /// <summary>
        /// 采样点 Y 下标。
        /// </summary>
        public int Y { get; set; }
    }

    /// <summary>
    /// 行为入参——三型共用（`Layer` + `Brush_Type` + 坐标 + 值）；划线走 `Path`，其余走中心坐标（K131）。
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

        /// <summary>
        /// 路径（划线用）——为空表示按中心坐标；非空时按路径采样点序列逐点套笔刷。
        /// </summary>
        public ED_Map_Point[]? Path { get; set; }
    }

    /// <summary>
    /// 行为接口——三型行为各一实现，按键 `ED_Map_Op_Registry` 取用（K131）。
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
        /// 读行为键——稳定小写（`flatten` / `cliff` / `line`），由 `ED_Map_Op_Registry.Get_Type_Key` 单点定义。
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
