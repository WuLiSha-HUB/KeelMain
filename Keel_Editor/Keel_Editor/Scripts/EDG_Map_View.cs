using Keel_Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 地图视图适配器——`I_Map` → `KGV_Map_View`（外观复用库不引 `Keel_Main`，数据经本适配器转接）。
    /// 纯转发、零状态：每个成员直调 `I_Map` 同名单点，不做任何解释。
    /// </summary>
    public sealed class EDG_Map_View : KGV_Map_View
    {
        /// <summary>
        /// 被适配的地图契约。
        /// </summary>
        private readonly I_Map _map;

        /// <summary>
        /// 构造适配器。
        /// </summary>
        /// <param name="map">地图契约。</param>
        public EDG_Map_View(I_Map map)
        {
            _map = map;
        }

        /// <summary>
        /// 地图横向格数。
        /// </summary>
        public int Size_X
        {
            get { return _map.Size_X; }
        }

        /// <summary>
        /// 地图纵向格数。
        /// </summary>
        public int Size_Y
        {
            get { return _map.Size_Y; }
        }

        /// <summary>
        /// 格距（千分位定点）。
        /// </summary>
        public int Cell_Size
        {
            get { return _map.Cell_Size; }
        }

        /// <summary>
        /// 地形种类数。
        /// </summary>
        public int Terrain_Count
        {
            get { return _map.Terrain_Count; }
        }

        /// <summary>
        /// 取格子的地形编号。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号（1 起）；越界或未铺设返回 0。</returns>
        public int Get_Terrain(int gx, int gy)
        {
            return _map.Get_Terrain(gx, gy);
        }

        /// <summary>
        /// 取地形键。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>地形键；编号无效返回空串。</returns>
        public string Get_Terrain_Key(int terrain_id)
        {
            return _map.Get_Terrain_Key(terrain_id);
        }

        /// <summary>
        /// 取地形图集索引。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        public int Get_Terrain_Atlas(int terrain_id)
        {
            return _map.Get_Terrain_Atlas(terrain_id);
        }

        /// <summary>
        /// 取格点高度（千分位定点）。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        public int Get_Vertex_Height(int vx, int vy)
        {
            return _map.Get_Vertex_Height(vx, vy);
        }

        /// <summary>
        /// 取格点坡度（千分比）——直调 `I_Map.Get_Vertex_Slope`。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <param name="slope_x">输出——X 向坡度。</param>
        /// <param name="slope_y">输出——Y 向坡度。</param>
        public void Get_Vertex_Slope(int vx, int vy, out long slope_x, out long slope_y)
        {
            _map.Get_Vertex_Slope(vx, vy, out slope_x, out slope_y);
        }

        /// <summary>
        /// 取子格通行等级——`Pass_Level` 枚举按原始整数转出（0..3）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级原始值。</returns>
        public int Get_Pass_Level(int sx, int sy)
        {
            return (int)_map.Get_Pass_Level(sx, sy);
        }
    }
}
