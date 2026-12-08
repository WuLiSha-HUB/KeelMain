using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 拾取读数——一次射线的命中结果（K64）：格坐标 + 地形号 + 通行 + 顶点高度 + 命中点世界坐标。
    /// 值是 `I_Map` 的直读结果，不做插值与推测；未命中时 <see cref="Hit"/> 为 false。
    /// </summary>
    public readonly struct EDG_Pick_Result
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
        /// 是否不可通行（地图碰撞位图直读）。
        /// </summary>
        public bool Solid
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
        /// <param name="terrain_id">地形编号。</param>
        /// <param name="solid">是否不可通行。</param>
        /// <param name="vertex_height">格点高度。</param>
        /// <param name="world_position">命中点世界坐标。</param>
        public EDG_Pick_Result(int grid_x, int grid_y, int terrain_id, bool solid, int vertex_height, Vector3 world_position)
        {
            Hit = true;
            Grid_X = grid_x;
            Grid_Y = grid_y;
            Terrain_Id = terrain_id;
            Solid = solid;
            Vertex_Height = vertex_height;
            World_Position = world_position;
        }

        /// <summary>
        /// 未命中的读数——射线打在空处或地图外。
        /// </summary>
        public static EDG_Pick_Result Miss
        {
            get
            {
                return new EDG_Pick_Result();
            }
        }
    }
}
