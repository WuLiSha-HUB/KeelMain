using Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 块网格——把地图按固定边长切成正方块：地形与装饰物按块建节点，镜头距离裁切以块为单位（K150）。
    /// 块边长 <see cref="Cells"/> 格（格 = 1 米）；块号 = cy × 块列数 + cx（行主序）。
    /// </summary>
    public static class EDG_Chunk_Grid
    {
        /// <summary>
        /// 块边长（格 · 等于米）——实际地图多为 32×32 格，一块即整图；1024² 压测图为 32×32 块。
        /// </summary>
        public const int Cells = 32;

        /// <summary>
        /// 横向块数——按块边长向上取整。
        /// </summary>
        /// <param name="size_x">地图格宽。</param>
        /// <returns>块列数。</returns>
        public static int Get_Count_X(int size_x)
        {
            return (size_x + Cells - 1) / Cells;
        }

        /// <summary>
        /// 纵向块数——按块边长向上取整。
        /// </summary>
        /// <param name="size_y">地图格高。</param>
        /// <returns>块行数。</returns>
        public static int Get_Count_Y(int size_y)
        {
            return (size_y + Cells - 1) / Cells;
        }

        /// <summary>
        /// 块号——行主序（cy × 块列数 + cx）。
        /// </summary>
        /// <param name="cx">块列号。</param>
        /// <param name="cy">块行号。</param>
        /// <param name="count_x">块列数。</param>
        /// <returns>块号。</returns>
        public static int Get_Index(int cx, int cy, int count_x)
        {
            return cy * count_x + cx;
        }

        /// <summary>
        /// 块的世界包围盒——X / Z 取该块格范围（末块按地图边截），Y 取上下各一份 <paramref name="top"/> 的高度余量。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="cx">块列号。</param>
        /// <param name="cy">块行号。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="top">高度余量（引擎单位 · 上下各一份）。</param>
        /// <returns>包围盒。</returns>
        public static Aabb Get_Box(I_Map map, int cx, int cy, float fixed_per_unit, float top)
        {
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            int gx0 = cx * Cells;
            int gy0 = cy * Cells;
            int gx1 = gx0 + Cells;
            if (gx1 > map.Size_X)
            {
                gx1 = map.Size_X;
            }
            int gy1 = gy0 + Cells;
            if (gy1 > map.Size_Y)
            {
                gy1 = map.Size_Y;
            }
            Vector3 origin = new Vector3((float)gx0 * cell - half_x, -top, (float)gy0 * cell - half_y);
            Vector3 size = new Vector3((float)(gx1 - gx0) * cell, top * 2.0f, (float)(gy1 - gy0) * cell);
            return new Aabb(origin, size);
        }
    }
}
