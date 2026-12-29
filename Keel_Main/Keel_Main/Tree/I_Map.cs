namespace Keel_Main
{
    /// <summary>
    /// 地图契约——世界的静态底图（数据三类划分的「静态」层 → design-data.md §十）。
    /// 承载三层满铺格点数据：通行等级（子格 4×4）/ 地形编号（格子）/ 顶点高度（格点），外加地形属性表。
    /// 宿主启动运行环境时一次性装载，内核经会话按需拉取；不进快照、不参与演进。
    /// 热路径走单点访问，不向调用方暴露内部数组。
    /// </summary>
    public interface I_Map
    {
        /// <summary>
        /// 地图名——仅标识，不参与语义。
        /// </summary>
        string Name
        {
            get;
        }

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
        /// 地图世界宽度（千分位定点）= 格距 × 横向格数；X 坐标域为 [0, World_Extent_X)。
        /// </summary>
        long World_Extent_X
        {
            get;
        }

        /// <summary>
        /// 地图世界高度（千分位定点）= 格距 × 纵向格数；Y 坐标域为 [0, World_Extent_Y)。
        /// </summary>
        long World_Extent_Y
        {
            get;
        }

        /// <summary>
        /// 地图指纹——文件全内容按 FNV-1a 64 累积的十六进制串；快照头据此校验地图版本。
        /// </summary>
        string Hash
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
        /// 格子是否落在图内。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>图内返回 true。</returns>
        bool Is_In_Grid(int gx, int gy);

        /// <summary>
        /// 每格子格数——一格沿每边分四个子格（子格边长 = 格距 / Sub_Per_Cell）。
        /// </summary>
        const int Sub_Per_Cell = 4;

        /// <summary>
        /// 取子格通行等级——子格坐标域为 [0, Size_X × Sub_Per_Cell) × [0, Size_Y × Sub_Per_Cell)；越界返回 Block_Exist。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        Pass_Level Get_Pass_Level(int sx, int sy);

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
        /// 取地形图集索引——外观层据此选贴图，逻辑层不解释其含义。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>图集索引；编号无效返回 0。</returns>
        int Get_Terrain_Atlas(int terrain_id);

        /// <summary>
        /// 取地形通行代价（千分位定点）——寻路用，1 格 = 1000。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>通行代价；编号无效返回 0。</returns>
        int Get_Terrain_Cost(int terrain_id);

        /// <summary>
        /// 地形是否可建造。
        /// </summary>
        /// <param name="terrain_id">地形编号（1 起）。</param>
        /// <returns>可建造返回 true；编号无效返回 false。</returns>
        bool Get_Terrain_Buildable(int terrain_id);

        /// <summary>
        /// 取格点高度（千分位定点）——格点阵列尺寸为 (Size_X + 1) × (Size_Y + 1)，一格四个顶点。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        int Get_Vertex_Height(int vx, int vy);

        /// <summary>
        /// 取地面高度（千分位定点）——世界坐标 (x, y) 处四顶点双线性插值；越界返回 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <returns>地面高度（千分位定点）；越界返回 0。</returns>
        long Get_Ground_Z(long x, long y);

        /// <summary>
        /// 取地面坡度（千分比 · 1000 = 1:1）——世界坐标 (x, y) 处双线性插值；越界写出 0。
        /// </summary>
        /// <param name="x">世界 X 坐标（千分位定点）。</param>
        /// <param name="y">世界 Y 坐标（千分位定点）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        void Get_Ground_Slope(long x, long y, out long slope_x, out long slope_y);

        /// <summary>
        /// 取格点坡度（千分比 · 1000 = 1:1）——内部格点中心差分、边界单侧差分；越界写出 0。
        /// </summary>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="slope_x">输出——X 向坡度（千分比）。</param>
        /// <param name="slope_y">输出——Y 向坡度（千分比）。</param>
        void Get_Vertex_Slope(int vx, int vy, out long slope_x, out long slope_y);
    }
}
