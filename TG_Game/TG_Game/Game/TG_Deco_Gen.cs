using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 装饰物生成器——从已装载地图确定性生成一批纯外观占位物。
    /// 同一种子 + 同一地图 = 同一份清单：外观层不生成、只读文件，因此不会出现两侧不一致。
    /// 随机数由本类自持（xorshift64），不占内核随机源——装饰物不属于演进状态。
    /// </summary>
    public static class TG_Deco_Gen
    {
        /// <summary>
        /// 生成种子——装配配置，改动即换一批摆位。
        /// </summary>
        public const ulong Default_Seed = 0x2545F4914F6CDD1DUL;

        /// <summary>
        /// 抽样步长（格）——每 <c>Sample_Step × Sample_Step</c> 格至多一个装饰物。
        /// </summary>
        public const int Sample_Step = 4;

        /// <summary>
        /// 缩放下限（千分位）。
        /// </summary>
        public const int Scale_Min = 800;

        /// <summary>
        /// 缩放上限（千分位）。
        /// </summary>
        public const int Scale_Max = 1200;

        /// <summary>
        /// 草地放置树木的概率（百分之一为单位）。
        /// </summary>
        public const int Grass_Tree_Percent = 8;

        /// <summary>
        /// 岩地放置巨岩的概率（百分之一为单位）。
        /// </summary>
        public const int Rock_Percent = 10;

        /// <summary>
        /// 沙地放置灌木的概率（百分之一为单位）。
        /// </summary>
        public const int Sand_Bush_Percent = 5;

        /// <summary>
        /// 生成一份装饰物集合。
        /// </summary>
        /// <param name="map">已装载的地图——决定可通行格、地形与地面高度。</param>
        /// <returns>装饰物集合（类型表 + 实例表）。</returns>
        public static TG_Deco_Set Gen(I_Map map)
        {
            TG_Deco_Set set = new TG_Deco_Set("deco_base");
            set.Types.Add(new TG_Deco_Type(10, "deco_tree_pine", "", 150000, 600000, 1));
            set.Types.Add(new TG_Deco_Type(11, "deco_rock_big", "", 100000, 120000, 2));
            set.Types.Add(new TG_Deco_Type(12, "deco_bush", "", 50000, 70000, 0));
            ulong state = Default_Seed;
            int half_cell = map.Cell_Size / 2;
            for (int gy = 0; gy < map.Size_Y; gy = gy + Sample_Step)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + Sample_Step)
                {
                    int terrain_id = map.Get_Terrain(gx, gy);
                    if (map.Get_Pass_Level(gx * I_Map.Sub_Per_Cell, gy * I_Map.Sub_Per_Cell) != Pass_Level.Pass_Free)
                    {
                        terrain_id = TG_Map_Gen.Terrain_Rock;
                    }
                    state = Next_State(state);
                    int roll = (int)(state % 100UL);
                    int type_id = Pick_Type(terrain_id, roll);
                    if (type_id == 0)
                    {
                        continue;
                    }
                    int x = gx * map.Cell_Size + half_cell;
                    int y = gy * map.Cell_Size + half_cell;
                    int z = Cell_Height(map, gx, gy);
                    state = Next_State(state);
                    int yaw = (int)(state % 1000UL);
                    state = Next_State(state);
                    int scale = Scale_Min + (int)(state % (ulong)(Scale_Max - Scale_Min + 1));
                    set.Instances.Add(new TG_Deco_Instance(type_id, x, y, z, yaw, scale));
                }
            }
            return set;
        }

        /// <summary>
        /// 按地形与掷点选类型——返回 0 表示该位置不放装饰物。
        /// </summary>
        /// <param name="terrain_id">地形编号。</param>
        /// <param name="roll">0..99 的掷点。</param>
        /// <returns>类型编号；不放返回 0。</returns>
        private static int Pick_Type(int terrain_id, int roll)
        {
            if (terrain_id == 1)
            {
                if (roll < Grass_Tree_Percent)
                {
                    return 10;
                }
                return 0;
            }
            if (terrain_id == 2)
            {
                if (roll < Rock_Percent)
                {
                    return 11;
                }
                return 0;
            }
            if (terrain_id == 3)
            {
                if (roll < Sand_Bush_Percent)
                {
                    return 12;
                }
                return 0;
            }
            return 0;
        }

        /// <summary>
        /// 取一格的地面高度——四个格点高度的平均值，作为装饰物落点 Z。
        /// </summary>
        /// <param name="map">地图。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>地面高度（千分位定点）。</returns>
        private static int Cell_Height(I_Map map, int gx, int gy)
        {
            long sum = 0;
            sum = sum + map.Get_Vertex_Height(gx, gy);
            sum = sum + map.Get_Vertex_Height(gx + 1, gy);
            sum = sum + map.Get_Vertex_Height(gx, gy + 1);
            sum = sum + map.Get_Vertex_Height(gx + 1, gy + 1);
            return (int)(sum / 4);
        }

        /// <summary>
        /// xorshift64 单步——纯整数、无浮点、同输入同输出。
        /// </summary>
        /// <param name="state">当前状态。</param>
        /// <returns>下一个状态。</returns>
        private static ulong Next_State(ulong state)
        {
            ulong value = state;
            if (value == 0)
            {
                value = 0x9E3779B97F4A7C15UL;
            }
            value = value ^ (value << 13);
            value = value ^ (value >> 7);
            value = value ^ (value << 17);
            return value;
        }
    }
}
