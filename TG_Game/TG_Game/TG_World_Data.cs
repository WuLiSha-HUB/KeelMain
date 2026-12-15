using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 世界数据门面——把装配期装载的地图以纯 BCL 形态交给外观层。
    /// 外观层对 Keel 零依赖：它拿到的只有 int 与 byte[]，不认识 <see cref="I_Map"/> 任何类型。
    /// 地图只有一份来源（<see cref="I_Runtime.Load_Map"/> 装载，装配期 Attach 一次），
    /// 逻辑层与外观层读同一份字节，不存在两侧各自生成后的漂移。
    /// </summary>
    public static class TG_World_Data
    {
        /// <summary>
        /// 已装载的地图——装配期注入，未注入即取数报错（不静默回落空图）。
        /// </summary>
        private static I_Map? _map;

        /// <summary>
        /// 已装载的实体数据集——装配期注入，未注入即取数报错。
        /// 外观层只经本类的值面取类型参数（bool / int），不认 Keel 类型。
        /// </summary>
        private static I_Entity_Set? _entity_set;

        /// <summary>
        /// 注入已装载的地图——由宿主在装配期调用一次。
        /// </summary>
        /// <param name="map">地图数据源。</param>
        public static void Attach(I_Map map)
        {
            if (map == null)
            {
                throw new System.ArgumentNullException("map", "地图未装载，无法注入世界数据");
            }
            _map = map;
        }

        /// <summary>
        /// 注入已装载的实体数据集——由宿主在装配期调用一次。
        /// </summary>
        /// <param name="entity_set">实体数据集查询面。</param>
        public static void Attach_Entity_Set(I_Entity_Set entity_set)
        {
            if (entity_set == null)
            {
                throw new System.ArgumentNullException("entity_set", "实体数据集未装载，无法注入类型表");
            }
            _entity_set = entity_set;
        }

        /// <summary>
        /// 取类型的点击盒形状——`true` = 圆柱 · `false` = 方柱（口径 → `docs/entity-set.md` §三）。
        /// </summary>
        /// <param name="type_id">数据集类型号。</param>
        /// <returns>形状；类型未登记或参数缺失时返回 false 并出声。</returns>
        public static bool Get_Pick_Shape(int type_id)
        {
            return Require_Entity_Set().Get_Bool(type_id, "pick_shape");
        }

        /// <summary>
        /// 取类型的点击盒半径（千分位定点）——圆柱半径 / 方柱半边长。
        /// </summary>
        /// <param name="type_id">数据集类型号。</param>
        /// <returns>半径；类型未登记或参数缺失时返回 0 并出声。</returns>
        public static int Get_Pick_Radius(int type_id)
        {
            return Require_Entity_Set().Get_Int(type_id, "pick_radius");
        }

        /// <summary>
        /// 取类型的点击盒高度（千分位定点）——底面中心起向上。
        /// </summary>
        /// <param name="type_id">数据集类型号。</param>
        /// <returns>高度；类型未登记或参数缺失时返回 0 并出声。</returns>
        public static int Get_Pick_Height(int type_id)
        {
            return Require_Entity_Set().Get_Int(type_id, "pick_height");
        }

        /// <summary>
        /// 取已装载的实体数据集；未注入即抛错。
        /// </summary>
        /// <returns>实体数据集查询面。</returns>
        private static I_Entity_Set Require_Entity_Set()
        {
            if (_entity_set == null)
            {
                throw new System.InvalidOperationException("实体数据集未注入 ｜ 须先经 I_Runtime.Load_Entity_Set 装载并 Attach_Entity_Set");
            }
            return _entity_set;
        }

        /// <summary>
        /// 地图边长（格数）——第一版外观层按正方面绘制。
        /// </summary>
        /// <returns>横向格数。</returns>
        public static int Get_Map_Size()
        {
            return Require().Size_X;
        }

        /// <summary>
        /// 最小格的世界单位（千分位定点）——1 格 = 该值。
        /// </summary>
        /// <returns>格距。</returns>
        public static int Get_Cell_Size()
        {
            return Require().Cell_Size;
        }

        /// <summary>
        /// 可通行网格副本——行主序，0 可通行 / 1 实心。
        /// </summary>
        /// <returns>网格副本。</returns>
        public static byte[] Get_Grid_Copy()
        {
            I_Map map = Require();
            byte[] grid = new byte[(long)map.Size_X * map.Size_Y];
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (map.Is_Solid(gx, gy) == true)
                    {
                        grid[gy * map.Size_X + gx] = 1;
                    }
                }
            }
            return grid;
        }

        /// <summary>
        /// 取已装载地图；未注入即抛错。
        /// </summary>
        /// <returns>地图数据源。</returns>
        private static I_Map Require()
        {
            if (_map == null)
            {
                throw new System.InvalidOperationException("世界数据未注入 ｜ 须先经 I_Runtime.Load_Map 装载并 Attach");
            }
            return _map;
        }
        /// <summary>
        /// 地图横向格数。
        /// </summary>
        /// <returns>横向格数。</returns>
        public static int Get_Map_Size_X()
        {
            return Require().Size_X;
        }
        /// <summary>
        /// 地图纵向格数。
        /// </summary>
        /// <returns>纵向格数。</returns>
        public static int Get_Map_Size_Y()
        {
            return Require().Size_Y;
        }
        /// <summary>
        /// 地形编号网格副本——行主序，取值域 1..Terrain_Count，0 表示未铺设。
        /// </summary>
        /// <returns>地形编号数组。</returns>
        public static int[] Get_Terrain_Grid()
        {
            I_Map map = Require();
            int[] grid = new int[(long)map.Size_X * map.Size_Y];
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    grid[gy * map.Size_X + gx] = map.Get_Terrain(gx, gy);
                }
            }
            return grid;
        }
        /// <summary>
        /// 地形种类数——地形号取值域为 1..返回値。
        /// </summary>
        /// <returns>地形种类数。</returns>
        public static int Get_Terrain_Count()
        {
            return Require().Terrain_Count;
        }
        /// <summary>
        /// 顶点高度网格副本——行主序，尺寸 (Size_X + 1) × (Size_Y + 1)，单位千分位定点。
        /// </summary>
        /// <returns>顶点高度数组。</returns>
        public static int[] Get_Height_Grid()
        {
            I_Map map = Require();
            int width = map.Size_X + 1;
            int height = map.Size_Y + 1;
            int[] grid = new int[(long)width * height];
            for (int vy = 0; vy < height; vy = vy + 1)
            {
                for (int vx = 0; vx < width; vx = vx + 1)
                {
                    grid[vy * width + vx] = map.Get_Vertex_Height(vx, vy);
                }
            }
            return grid;
        }
    }
}
