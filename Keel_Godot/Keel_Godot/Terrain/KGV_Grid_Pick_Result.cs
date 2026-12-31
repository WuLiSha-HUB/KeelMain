using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 格点拾取读数——一次射线的命中结果（K64）：格坐标 + 地形号 + 通行 + 顶点高度 + 命中点世界坐标。
    /// 值是地图视图的直读结果，不做插值与推测；未命中时 <see cref="Hit"/> 为 false。
    /// </summary>
    public readonly struct KGV_Grid_Pick_Result
    {
        /// <summary>
        /// 是否命中地形。
        /// </summary>
        public bool Hit
        {
            get;
        }

        /// <summary>
        /// 格 X 下标。
        /// </summary>
        public int Grid_X
        {
            get;
        }

        /// <summary>
        /// 格 Y 下标。
        /// </summary>
        public int Grid_Y
        {
            get;
        }

        /// <summary>
        /// 地形编号（0 = 无地形）。
        /// </summary>
        public int Terrain_Id
        {
            get;
        }

        /// <summary>
        /// 子格 X 下标（碰撞格，格内 4×4）。
        /// </summary>
        public int Sub_X
        {
            get;
        }

        /// <summary>
        /// 子格 Y 下标（碰撞格，格内 4×4）。
        /// </summary>
        public int Sub_Y
        {
            get;
        }

        /// <summary>
        /// 命中子格的通行等级（0..3 原始等级 · 口径同 `I_Map.Get_Pass_Level`）。
        /// </summary>
        public int Pass
        {
            get;
        }

        /// <summary>
        /// 格点高度（千分位定点，格左下角顶点直读）。
        /// </summary>
        public int Vertex_Height
        {
            get;
        }

        /// <summary>
        /// 命中点世界坐标（引擎单位）。
        /// </summary>
        public Vector3 World_Position
        {
            get;
        }

        /// <summary>
        /// 构造一次命中结果。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <param name="sub_x">子格 X。</param>
        /// <param name="sub_y">子格 Y。</param>
        /// <param name="terrain_id">地形编号。</param>
        /// <param name="pass">子格通行等级（0..3 原始等级）。</param>
        /// <param name="vertex_height">格点高度。</param>
        /// <param name="world_position">命中点世界坐标。</param>
        public KGV_Grid_Pick_Result(int grid_x, int grid_y, int sub_x, int sub_y, int terrain_id, int pass, int vertex_height, Vector3 world_position)
        {
            Hit = true;
            Grid_X = grid_x;
            Grid_Y = grid_y;
            Sub_X = sub_x;
            Sub_Y = sub_y;
            Terrain_Id = terrain_id;
            Pass = pass;
            Vertex_Height = vertex_height;
            World_Position = world_position;
        }

        /// <summary>
        /// 未命中的读数——射线打在空处或地图外。
        /// </summary>
        public static KGV_Grid_Pick_Result Miss
        {
            get
            {
                return new KGV_Grid_Pick_Result();
            }
        }
    }
}
