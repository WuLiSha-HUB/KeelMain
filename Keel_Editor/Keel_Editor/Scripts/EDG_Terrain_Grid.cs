using Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 地形网格线生成器——按逻辑格顶点连成正交网格线段：横纵相邻顶点逐段相连，顶点高度取地图顶点阵列
    /// 并按可视放大，是地形的真实逻辑空间骨架（口径 → docs/asset-spec.md §八）。
    /// 颜色取 <see cref="EDG_Colors.Debug_Terrain"/> 单点——本类不定色。
    /// </summary>
    public static class EDG_Terrain_Grid
    {
        /// <summary>
        /// 构建地形网格线网格——逻辑格顶点 (Size_X + 1) × (Size_Y + 1)，沿 X / Z 两向逐段相连。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>线框网格（`PrimitiveType.Lines`，每次一段两顶点）。</returns>
        public static ArrayMesh Build_Mesh(I_Map map, float fixed_per_unit, float height_scale)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)size_x * cell * 0.5f;
            float half_y = (float)size_y * cell * 0.5f;
            int vertex_x = size_x + 1;
            int vertex_y = size_y + 1;
            Vector3[] grid = new Vector3[vertex_x * vertex_y];
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    float world_x = (float)vx * cell - half_x;
                    float world_z = (float)vy * cell - half_y;
                    float world_y = (float)map.Get_Vertex_Height(vx, vy) / fixed_per_unit * height_scale;
                    grid[vy * vertex_x + vx] = new Vector3(world_x, world_y, world_z);
                }
            }
            int segment_count = size_x * vertex_y + size_y * vertex_x;
            Vector3[] points = new Vector3[segment_count * 2];
            int cursor = 0;
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int index = vy * vertex_x + vx;
                    if (vx < size_x)
                    {
                        points[cursor] = grid[index];
                        points[cursor + 1] = grid[index + 1];
                        cursor = cursor + 2;
                    }
                    if (vy < size_y)
                    {
                        points[cursor] = grid[index];
                        points[cursor + 1] = grid[index + vertex_x];
                        cursor = cursor + 2;
                    }
                }
            }
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
            mesh.SurfaceSetMaterial(0, Build_Material());
            return mesh;
        }

        /// <summary>
        /// 地形网格线材质——黄色 · 无光照（线框不做透明混合）。
        /// </summary>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Material()
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = EDG_Colors.Debug_Terrain;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return material;
        }
    }
}
