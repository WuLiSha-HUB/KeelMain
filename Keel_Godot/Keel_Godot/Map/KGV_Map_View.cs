namespace Keel_Godot
{
    /// <summary>
    /// 地图只读视图——外观侧（地形渲染 / 格点拾取）需要的地图数据面。
    /// 由消费方实现（编辑器侧 `EDG_Map_View` 包 `I_Map`）；本库不引 `Keel_Main`，只认本接口。
    /// 口径与 `I_Map` 同：格点高度 / 格距为千分位定点 · 子格 4×4 · 通行等级 0..3。
    /// </summary>
    public interface KGV_Map_View
    {
        /// <summary>
        /// 地图横向格数。
        /// </summary>
        int Size_X
        {
            get;
        }

        /// <summary>
        /// 地图纵向格数。
        /// </summary>
        int Size_Y
        {
            get;
        }

        /// <summary>
        /// 格距（千分位定点）——一个最小格对应的世界单位。
        /// </summary>
        int Cell_Size
        {
            get;
        }

        /// <summary>
        /// 地形种类数——地形号取值域为 1..Terrain_Count。
        /// </summary>
        int Terrain_Count
        {
            get;
        }

        /// <summary>
        /// 每格子格数——一格沿每边分四个子格。
        /// </summary>
        const int Sub_Per_Cell = 4;

        /// <summary>
        /// 取格子的地形编号——越界返回 0（无地形）。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地形编号（1 起）；越界或未铺设返回 0。</returns>
        int Get_Terrain(int gx, int gy);

        /// <summary>
        /// 取地形键。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>地形键；编号无效返回空串。</returns>
        string Get_Terrain_Key(int terrain_id);

        /// <summary>
        /// 取地形图集索引——外观层据此选贴图。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        int Get_Terrain_Atlas(int terrain_id);

        /// <summary>
        /// 取格点高度（千分位定点）——格点阵列尺寸为 (Size_X + 1) × (Size_Y + 1)。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        int Get_Vertex_Height(int vx, int vy);

        /// <summary>
        /// 取格点坡度（千分比 · 1000 = 1:1）——内部格点中心差分、边界单侧差分；越界写出 0。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        void Get_Vertex_Slope(int vx, int vy, out long slope_x, out long slope_y);

        /// <summary>
        /// 取子格通行等级——子格坐标域为 [0, Size_X × Sub_Per_Cell) × [0, Size_Y × Sub_Per_Cell)；越界返回 3（不可存在）。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级（0..3 原始等级）。</returns>
        int Get_Pass_Level(int sx, int sy);
    }
}
