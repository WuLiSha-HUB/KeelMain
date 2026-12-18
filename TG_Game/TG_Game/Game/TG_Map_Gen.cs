using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 测试地图生成器——按固定种子确定性生成三层格点数据（通行 / 地形 / 顶点高度）。
    /// 它是**导出工具**而非运行期来源：地图文件缺失时由宿主驱动一次写盘，此后一律经
    /// <see cref="I_Runtime.Load_Map"/> 从文件装载。逻辑层与外观层各自生成同一张图曾是双份真相源，
    /// 现在两侧读同一份字节，不可能分叉。
    /// 随机数由本类自持（xorshift64），不占内核随机源——地图是装配配置，不属于演进状态。
    /// </summary>
    public static class TG_Map_Gen
    {
        /// <summary>
        /// 地图生成种子——装配配置，两侧必须同值。
        /// </summary>
        public const ulong Default_Seed = 0x5DEECE66DUL;

        /// <summary>
        /// 地图边长（格数）——第一版生成正方形地图；格式本身支持矩形。
        /// </summary>
        public const int Map_Size = KSM_Map_Data.Default_Size;

        /// <summary>
        /// 外围墙厚度（格）——地图四周不可通行的圈宽。
        /// </summary>
        public const int Wall_Thickness = 2;

        /// <summary>
        /// 障碍块数量——地图内部的矩形障碍区域个数。
        /// </summary>
        public const int Block_Count = 28;

        /// <summary>
        /// 障碍块最小边长（格）。
        /// </summary>
        public const int Block_Min = 24;

        /// <summary>
        /// 障碍块最大边长（格）。
        /// </summary>
        public const int Block_Max = 72;

        /// <summary>
        /// 中心保留半径（格）——中心这块始终可通行，保证至少有一个可用落点。
        /// </summary>
        public const int Center_Clear_Radius = 16;

        /// <summary>
        /// 草地地形编号——默认地形，可通行可建造。
        /// </summary>
        public const int Terrain_Grass = 1;

        /// <summary>
        /// 岩石地形编号——墙与障碍块的地形，不可通行不可建造。
        /// </summary>
        public const int Terrain_Rock = 2;

        /// <summary>
        /// 沙地地形编号——中心保留区的地形，可通行可建造、通行代价略高。
        /// </summary>
        public const int Terrain_Sand = 3;

        /// <summary>
        /// 中心小丘半径（格）——顶点高度按它线性衰减到零，用来验证顶点阵列的落盘与取用。
        /// </summary>
        public const int Hill_Radius = 96;

        /// <summary>
        /// 中心小丘峰高（千分位定点）——2 米（1 格 = 格距 100000，即 1 米）。
        /// </summary>
        public const int Hill_Peak = 200000;

        /// <summary>
        /// 生成一张内存地图——三层格点数据齐备，可直接交给导出器落盘。
        /// </summary>
        /// <param name="seed">生成种子。</param>
        /// <returns>内存地图。</returns>
        public static KSM_Map_Local Gen(ulong seed)
        {
            int size = Map_Size;
            int center = size / 2;
            KSM_Map_Local map = new KSM_Map_Local(size, size, KSM_Map_Data.Default_Cell_Size);
            map.Set_Name("map_base");
            map.Add_Terrain("grass", 0, 1000, true);
            map.Add_Terrain("rock", 1, 0, false);
            map.Add_Terrain("sand", 2, 1200, true);
            ulong state = seed;
            if (state == 0UL)
            {
                state = 0x9E3779B97F4A7C15UL;
            }
            for (int gy = 0; gy < size; gy = gy + 1)
            {
                for (int gx = 0; gx < size; gx = gx + 1)
                {
                    bool wall = Is_Wall(gx, gy, size);
                    bool clear = Is_Center_Clear(gx, gy, center);
                    bool solid = wall;
                    int terrain_id = Terrain_Grass;
                    if (wall == true)
                    {
                        terrain_id = Terrain_Rock;
                    }
                    if (clear == true)
                    {
                        solid = false;
                        terrain_id = Terrain_Sand;
                    }
                    if (solid == true)
                    {
                        Set_Cell_Pass(map, gx, gy, Pass_Level.Block_Walk);
                    }
                    map.Set_Terrain(gx, gy, terrain_id);
                }
            }
            for (int b = 0; b < Block_Count; b = b + 1)
            {
                state = Next_State(state);
                int x0 = 64 + (int)(state % (ulong)(size - 160));
                state = Next_State(state);
                int y0 = 64 + (int)(state % (ulong)(size - 160));
                state = Next_State(state);
                int w = Block_Min + (int)(state % (ulong)(Block_Max - Block_Min + 1));
                state = Next_State(state);
                int h = Block_Min + (int)(state % (ulong)(Block_Max - Block_Min + 1));
                if (Is_Center_Clear(x0, y0, center) == true)
                {
                    continue;
                }
                for (int gy = y0; gy < y0 + h; gy = gy + 1)
                {
                    for (int gx = x0; gx < x0 + w; gx = gx + 1)
                    {
                        if (gx < 0 || gy < 0 || gx >= size || gy >= size)
                        {
                            continue;
                        }
                        if (Is_Center_Clear(gx, gy, center) == true)
                        {
                            continue;
                        }
                        Set_Cell_Pass(map, gx, gy, Pass_Level.Block_Walk);
                        map.Set_Terrain(gx, gy, Terrain_Rock);
                    }
                }
            }
            for (int vy = 0; vy <= size; vy = vy + 1)
            {
                for (int vx = 0; vx <= size; vx = vx + 1)
                {
                    map.Set_Vertex_Height(vx, vy, Hill_Height(vx, vy, center));
                }
            }
            return map;
        }

        /// <summary>
        /// 是否属于外围墙。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="size">边长。</param>
        /// <returns>是墙返回 true。</returns>
        private static bool Is_Wall(int gx, int gy, int size)
        {
            if (gx < Wall_Thickness || gy < Wall_Thickness)
            {
                return true;
            }
            if (gx >= size - Wall_Thickness || gy >= size - Wall_Thickness)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 是否落在中心保留区——保证地图至少有一个可通行落点。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="center">中心格下标。</param>
        /// <returns>在保留区返回 true。</returns>
        private static bool Is_Center_Clear(int gx, int gy, int center)
        {
            int dx = gx - center;
            int dy = gy - center;
            if (dx * dx + dy * dy <= Center_Clear_Radius * Center_Clear_Radius)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 中心小丘的格点高度——圆内线性衰减，量化到落盘存储单位。
        /// </summary>
        /// <param name="vx">格点 X 下标。</param>
        /// <param name="vy">格点 Y 下标。</param>
        /// <param name="center">中心格下标。</param>
        /// <returns>高度（千分位定点，250 的整数倍）。</returns>
        private static int Hill_Height(int vx, int vy, int center)
        {
            long dx = vx - center;
            long dy = vy - center;
            long distance_square = dx * dx + dy * dy;
            long radius_square = (long)Hill_Radius * Hill_Radius;
            if (distance_square >= radius_square)
            {
                return 0;
            }
            long raw = (radius_square - distance_square) * Hill_Peak / radius_square;
            long quantized = raw / Format_Keys.Height_Store_Unit * Format_Keys.Height_Store_Unit;
            return (int)quantized;
        }

        /// <summary>
        /// xorshift64 单步——纯整数、无浮点、同输入同输出。
        /// </summary>
        /// <param name="state">当前状态。</param>
        /// <returns>下一个状态。</returns>
        private static ulong Next_State(ulong state)
        {
            ulong value = state;
            value = value ^ (value << 13);
            value = value ^ (value >> 7);
            value = value ^ (value << 17);
            return value;
        }

        /// <summary>
        /// 把整格 4×4 子格统一设为某通行等级——生成器按整格设置用。
        /// </summary>
        /// <param name="map">内存地图。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="level">通行等级。</param>
        private static void Set_Cell_Pass(KSM_Map_Local map, int gx, int gy, Pass_Level level)
        {
            for (int sy = 0; sy < I_Map.Sub_Per_Cell; sy = sy + 1)
            {
                for (int sx = 0; sx < I_Map.Sub_Per_Cell; sx = sx + 1)
                {
                    map.Set_Pass_Level(gx * I_Map.Sub_Per_Cell + sx, gy * I_Map.Sub_Per_Cell + sy, level);
                }
            }
        }
    }
}
