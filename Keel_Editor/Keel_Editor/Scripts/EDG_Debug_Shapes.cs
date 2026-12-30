using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// debug 对照层几何生成器（K68）——四层各一套网格与材质（阻挡格面 / 半径 / 高度 / 点击盒线框），参数只取类型事实量
    /// （口径 → docs/asset-spec.md §六 / §八）。
    /// 与 <see cref="EDG_Placeholder"/> 分工：后者产占位替代几何，本类产事实对照叠加层；
    /// 两者共用同一套尺寸口径（radius / height 走类型参数，不从模型包围盒反量）。
    /// 颜色不在本类定义——一律取 <see cref="EDG_Colors"/> 单点。
    /// </summary>
    public static class EDG_Debug_Shapes
    {
        /// <summary>
        /// debug 层离地抬升（引擎单位）——debug 内容贴地生成会与地形贴图面共面打架；
        /// 除点击盒层外统一从地面上方 0.1 m 生成（地形网格 / 阻挡格 / 半径 / 高度 / 笔刷浮层）。
        /// </summary>
        public const float Debug_Lift = 0.1f;

        /// <summary>
        /// 薄片厚度（引擎单位）——阻挡格与半径盘共用。
        /// </summary>
        public const float Slice_Thickness = 0.02f;

        /// <summary>
        /// 半径盘离地抬升（引擎单位）——与阻挡层错开，避免同平面闪烁。
        /// </summary>
        public const float Radius_Lift = 0.04f;

        /// <summary>
        /// 高度立柱半径（引擎单位）——细柱近似线框，便于从任意角度看出竖直边界。
        /// </summary>
        public const float Pole_Radius = 0.02f;

        /// <summary>
        /// 对照层透明度——半透明叠在实体几何之上，事实层与实心几何可同时读。
        /// </summary>
        public const float Layer_Alpha = 0.55f;

        /// <summary>
        /// 阻挡格面——通行等级非自由的子格贴面（子格 4×4），事实来源 = 地图通行等级图；
        /// 整格 16 子格全阻挡的格合并为一张格面（与逐子格拼出的形状等价，省顶点）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>网格。</returns>
        public static ArrayMesh Build_Block_Face_Mesh(I_Map map, float fixed_per_unit, float height_scale)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int sub = I_Map.Sub_Per_Cell;
            int full = sub * sub;
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)size_x * cell * 0.5f;
            float half_y = (float)size_y * cell * 0.5f;
            int quad_count = 0;
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int blocked = Count_Blocked_Sub(map, gx, gy);
                    if (blocked == 0)
                    {
                        continue;
                    }
                    if (blocked == full)
                    {
                        quad_count = quad_count + 1;
                    }
                    else
                    {
                        quad_count = quad_count + blocked;
                    }
                }
            }
            Vector3[] vertices = new Vector3[quad_count * 6];
            int cursor = 0;
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int blocked = Count_Blocked_Sub(map, gx, gy);
                    if (blocked == 0)
                    {
                        continue;
                    }
                    if (blocked == full)
                    {
                        Vector3 f00 = Sub_Corner(map, gx, gy, 0, 0, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                        Vector3 f10 = Sub_Corner(map, gx, gy, sub, 0, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                        Vector3 f01 = Sub_Corner(map, gx, gy, 0, sub, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                        Vector3 f11 = Sub_Corner(map, gx, gy, sub, sub, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                        Append_Quad(vertices, ref cursor, f00, f10, f01, f11);
                        continue;
                    }
                    for (int sy = 0; sy < sub; sy = sy + 1)
                    {
                        for (int sx = 0; sx < sub; sx = sx + 1)
                        {
                            if (map.Get_Pass_Level(gx * sub + sx, gy * sub + sy) == Pass_Level.Pass_Free)
                            {
                                continue;
                            }
                            Vector3 p00 = Sub_Corner(map, gx, gy, sx, sy, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Vector3 p10 = Sub_Corner(map, gx, gy, sx + 1, sy, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Vector3 p01 = Sub_Corner(map, gx, gy, sx, sy + 1, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Vector3 p11 = Sub_Corner(map, gx, gy, sx + 1, sy + 1, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Append_Quad(vertices, ref cursor, p00, p10, p01, p11);
                        }
                    }
                }
            }
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, Build_Material(EDG_Colors.Debug_Block));
            return mesh;
        }

        /// <summary>
        /// 按块切出阻挡格面——先按全图建一份阻挡格面（整格 16 子格合面规则不变），再按面片中心所属 32 米块分桶（K150）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>逐块阻挡格面网格（空块为 null；下标 = 块号）。</returns>
        public static ArrayMesh?[] Build_Block_Face_Chunk_Meshes(I_Map map, float fixed_per_unit, float height_scale)
        {
            int chunk_x = EDG_Chunk_Grid.Get_Count_X(map.Size_X);
            int chunk_y = EDG_Chunk_Grid.Get_Count_Y(map.Size_Y);
            int chunk_count = chunk_x * chunk_y;
            ArrayMesh?[] result = new ArrayMesh?[chunk_count];
            ArrayMesh whole = Build_Block_Face_Mesh(map, fixed_per_unit, height_scale);
            if (whole.GetSurfaceCount() == 0)
            {
                return result;
            }
            List<Vector3>?[] chunk_vertices = new List<Vector3>?[chunk_count];
            Godot.Collections.Array arrays = whole.SurfaceGetArrays(0);
            Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float chunk_size = (float)EDG_Chunk_Grid.Cells * cell;
            for (int q = 0; q + 5 < vertices.Length; q = q + 6)
            {
                float sum_x = 0.0f;
                float sum_z = 0.0f;
                for (int k = 0; k < 6; k = k + 1)
                {
                    sum_x = sum_x + vertices[q + k].X;
                    sum_z = sum_z + vertices[q + k].Z;
                }
                int cx = (int)Mathf.Floor((sum_x / 6.0f + half_x) / chunk_size);
                int cy = (int)Mathf.Floor((sum_z / 6.0f + half_y) / chunk_size);
                if (cx < 0)
                {
                    cx = 0;
                }
                if (cx >= chunk_x)
                {
                    cx = chunk_x - 1;
                }
                if (cy < 0)
                {
                    cy = 0;
                }
                if (cy >= chunk_y)
                {
                    cy = chunk_y - 1;
                }
                int chunk_index = EDG_Chunk_Grid.Get_Index(cx, cy, chunk_x);
                List<Vector3>? bucket = chunk_vertices[chunk_index];
                if (bucket == null)
                {
                    bucket = new List<Vector3>();
                    chunk_vertices[chunk_index] = bucket;
                }
                for (int k = 0; k < 6; k = k + 1)
                {
                    bucket.Add(vertices[q + k]);
                }
            }
            Material? material = whole.SurfaceGetMaterial(0);
            for (int chunk_index = 0; chunk_index < chunk_count; chunk_index = chunk_index + 1)
            {
                List<Vector3>? bucket = chunk_vertices[chunk_index];
                if (bucket == null || bucket.Count == 0)
                {
                    continue;
                }
                Godot.Collections.Array chunk_arrays = new Godot.Collections.Array();
                chunk_arrays.Resize((int)Mesh.ArrayType.Max);
                chunk_arrays[(int)Mesh.ArrayType.Vertex] = bucket.ToArray();
                ArrayMesh mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, chunk_arrays);
                mesh.SurfaceSetMaterial(0, material);
                result[chunk_index] = mesh;
            }
            return result;
        }

        /// <summary>
        /// 一个格内通行等级非自由的子格数——0 = 整格自由，16 = 整格阻挡。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>阻挡子格数。</returns>
        private static int Count_Blocked_Sub(I_Map map, int gx, int gy)
        {
            int sub = I_Map.Sub_Per_Cell;
            int count = 0;
            for (int sy = 0; sy < sub; sy = sy + 1)
            {
                for (int sx = 0; sx < sub; sx = sx + 1)
                {
                    if (map.Get_Pass_Level(gx * sub + sx, gy * sub + sy) != Pass_Level.Pass_Free)
                    {
                        count = count + 1;
                    }
                }
            }
            return count;
        }

        /// <summary>
        /// 格内子格角点的世界坐标——X / Z 按子格角在格内的分数位置、Y 取格四角顶点高度的双线性插值乘可视放大。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="i">子格角 X 分数步（0..sub）。</param>
        /// <param name="j">子格角 Y 分数步（0..sub）。</param>
        /// <param name="sub">每格子格数。</param>
        /// <param name="cell">格宽（引擎单位）。</param>
        /// <param name="half_x">横向半宽（引擎单位）。</param>
        /// <param name="half_y">纵向半宽（引擎单位）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>世界坐标。</returns>
        private static Vector3 Sub_Corner(I_Map map, int gx, int gy, int i, int j, int sub, float cell, float half_x, float half_y, float fixed_per_unit, float height_scale)
        {
            float tx = (float)i / (float)sub;
            float ty = (float)j / (float)sub;
            float h00 = (float)map.Get_Vertex_Height(gx, gy);
            float h10 = (float)map.Get_Vertex_Height(gx + 1, gy);
            float h01 = (float)map.Get_Vertex_Height(gx, gy + 1);
            float h11 = (float)map.Get_Vertex_Height(gx + 1, gy + 1);
            float top = h00 + (h10 - h00) * tx;
            float bottom = h01 + (h11 - h01) * tx;
            float height = top + (bottom - top) * ty;
            float world_x = ((float)gx + tx) * cell - half_x;
            float world_z = ((float)gy + ty) * cell - half_y;
            float world_y = height / fixed_per_unit * height_scale + Debug_Lift;
            return new Vector3(world_x, world_y, world_z);
        }

        /// <summary>
        /// 追加一张四边形面——两张三角形，顶点序与地形网格同向（p00 → p10 → p11 / p00 → p11 → p01）。
        /// </summary>
        /// <param name="vertices">顶点缓冲。</param>
        /// <param name="cursor">写入游标。</param>
        /// <param name="p00">左下角。</param>
        /// <param name="p10">右下角。</param>
        /// <param name="p01">左上角。</param>
        /// <param name="p11">右上角。</param>
        private static void Append_Quad(Vector3[] vertices, ref int cursor, Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11)
        {
            vertices[cursor] = p00;
            vertices[cursor + 1] = p10;
            vertices[cursor + 2] = p11;
            vertices[cursor + 3] = p00;
            vertices[cursor + 4] = p11;
            vertices[cursor + 5] = p01;
            cursor = cursor + 6;
        }

        /// <summary>
        /// 笔刷预览面——按层采样集贴地绘制：terrain 整格面 · pass 子格面 + 所属大格 4×4 分割线（5 竖 5 横 · 含外框）· height 顶点圆形标记（16 边圆盘）。
        /// 贴地口径与阻挡格面一致：高度取格四顶点双线性插值乘可视放大。
        /// 表面：0 = 填充（height 层为顶点圆盘 · 动态闪色材质）· 1 = 亮边（Lines · 仅 terrain / pass）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="layer">属性层（决定索引口径与采样面大小）。</param>
        /// <param name="samples">行主序扁平采样点索引（pass sy×Size_X×4+sx · terrain gy×Size_X+gx · height vy×(Size_X+1)+vx）；越界条目跳过。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>网格（表面 0 = 半透明填充 · 表面 1 = 亮边）。</returns>
        public static ArrayMesh Build_Brush_Samples_Mesh(I_Map map, ED_Map_Layer layer, int[] samples, float fixed_per_unit, float height_scale)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int sub = I_Map.Sub_Per_Cell;
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)size_x * cell * 0.5f;
            float half_y = (float)size_y * cell * 0.5f;
            int grid_w;
            int grid_h;
            if (layer == ED_Map_Layer.Pass)
            {
                grid_w = size_x * sub;
                grid_h = size_y * sub;
            }
            else if (layer == ED_Map_Layer.Height)
            {
                grid_w = size_x + 1;
                grid_h = size_y + 1;
            }
            else if (layer == ED_Map_Layer.Terrain)
            {
                grid_w = size_x;
                grid_h = size_y;
            }
            else
            {
                return new ArrayMesh();
            }
            int total = grid_w * grid_h;
            List<Vector3> fill = new List<Vector3>();
            List<Vector3> edge = new List<Vector3>();
            List<int> big_cells = new List<int>();
            float vertex_half = cell / (float)sub * 0.5f;
            for (int i = 0; i < samples.Length; i = i + 1)
            {
                int index = samples[i];
                if (index < 0 || index >= total)
                {
                    continue;
                }
                if (layer == ED_Map_Layer.Pass)
                {
                    int sx = index % grid_w;
                    int sy = index / grid_w;
                    int gx = sx / sub;
                    int gy = sy / sub;
                    int ix = sx % sub;
                    int iy = sy % sub;
                    Vector3 p00 = Sub_Corner(map, gx, gy, ix, iy, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p10 = Sub_Corner(map, gx, gy, ix + 1, iy, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p01 = Sub_Corner(map, gx, gy, ix, iy + 1, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p11 = Sub_Corner(map, gx, gy, ix + 1, iy + 1, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Append_Quad(fill, p00, p10, p01, p11);
                    Append_Edge_Quad(edge, p00, p10, p01, p11);
                    Add_Big_Cell(big_cells, gy * size_x + gx);
                }
                else if (layer == ED_Map_Layer.Height)
                {
                    int vx = index % grid_w;
                    int vy = index / grid_w;
                    float center_x = (float)vx * cell - half_x;
                    float center_z = (float)vy * cell - half_y;
                    Vector3 center = Height_Point_Corner(map, center_x, center_z, cell, half_x, half_y, fixed_per_unit, height_scale);
                    for (int s = 0; s < Marker_Segments; s = s + 1)
                    {
                        float angle_a = 6.2831853f * (float)s / (float)Marker_Segments;
                        float angle_b = 6.2831853f * (float)(s + 1) / (float)Marker_Segments;
                        Vector3 a = Height_Point_Corner(map, center_x + (float)Math.Cos(angle_a) * vertex_half, center_z + (float)Math.Sin(angle_a) * vertex_half, cell, half_x, half_y, fixed_per_unit, height_scale);
                        Vector3 b = Height_Point_Corner(map, center_x + (float)Math.Cos(angle_b) * vertex_half, center_z + (float)Math.Sin(angle_b) * vertex_half, cell, half_x, half_y, fixed_per_unit, height_scale);
                        fill.Add(center);
                        fill.Add(a);
                        fill.Add(b);
                    }
                }
                else
                {
                    int gx = index % size_x;
                    int gy = index / size_x;
                    Vector3 p00 = Brush_Corner(map, gx, gy, 0, 0, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p10 = Brush_Corner(map, gx, gy, 1, 0, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p01 = Brush_Corner(map, gx, gy, 0, 1, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Vector3 p11 = Brush_Corner(map, gx, gy, 1, 1, cell, half_x, half_y, fixed_per_unit, height_scale);
                    Append_Quad(fill, p00, p10, p01, p11);
                    Append_Edge_Quad(edge, p00, p10, p01, p11);
                }
            }
            if (layer == ED_Map_Layer.Pass)
            {
                for (int b = 0; b < big_cells.Count; b = b + 1)
                {
                    int big = big_cells[b];
                    int gx = big % size_x;
                    int gy = big / size_x;
                    for (int i = 0; i <= sub; i = i + 1)
                    {
                        for (int j = 0; j < sub; j = j + 1)
                        {
                            Vector3 a = Sub_Corner(map, gx, gy, i, j, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Vector3 c = Sub_Corner(map, gx, gy, i, j + 1, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            edge.Add(a);
                            edge.Add(c);
                        }
                    }
                    for (int j = 0; j <= sub; j = j + 1)
                    {
                        for (int i = 0; i < sub; i = i + 1)
                        {
                            Vector3 a = Sub_Corner(map, gx, gy, i, j, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            Vector3 c = Sub_Corner(map, gx, gy, i + 1, j, sub, cell, half_x, half_y, fixed_per_unit, height_scale);
                            edge.Add(a);
                            edge.Add(c);
                        }
                    }
                }
            }
            ArrayMesh mesh = new ArrayMesh();
            if (fill.Count == 0)
            {
                return mesh;
            }
            Godot.Collections.Array fill_arrays = new Godot.Collections.Array();
            fill_arrays.Resize((int)Mesh.ArrayType.Max);
            fill_arrays[(int)Mesh.ArrayType.Vertex] = fill.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, fill_arrays);
            if (layer == ED_Map_Layer.Height)
            {
                mesh.SurfaceSetMaterial(0, Build_Brush_Material(EDG_Colors.Debug_Pick, 1.0f));
                return mesh;
            }
            mesh.SurfaceSetMaterial(0, Build_Brush_Material(EDG_Colors.Brush_Hover, Brush_Fill_Alpha));
            Godot.Collections.Array edge_arrays = new Godot.Collections.Array();
            edge_arrays.Resize((int)Mesh.ArrayType.Max);
            edge_arrays[(int)Mesh.ArrayType.Vertex] = edge.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, edge_arrays);
            mesh.SurfaceSetMaterial(1, Build_Brush_Material(EDG_Colors.Brush_Hover, Brush_Edge_Alpha));
            return mesh;
        }
        /// <summary>
        /// 笔刷预览标记圆边数——顶点小圆按 16 段多边形绘制。
        /// </summary>
        private const int Marker_Segments = 16;
        /// <summary>
        /// 追加一张四边形面（列表版）——两张三角形，顶点序与数组版同向。
        /// </summary>
        /// <param name="vertices">顶点列表。</param>
        /// <param name="p00">左下角。</param>
        /// <param name="p10">右下角。</param>
        /// <param name="p01">左上角。</param>
        /// <param name="p11">右上角。</param>
        private static void Append_Quad(List<Vector3> vertices, Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11)
        {
            vertices.Add(p00);
            vertices.Add(p10);
            vertices.Add(p11);
            vertices.Add(p00);
            vertices.Add(p11);
            vertices.Add(p01);
        }
        /// <summary>
        /// 追加一圈四边线——四条线段首尾相连。
        /// </summary>
        /// <param name="edge">线段顶点列表。</param>
        /// <param name="p00">左下角。</param>
        /// <param name="p10">右下角。</param>
        /// <param name="p01">左上角。</param>
        /// <param name="p11">右上角。</param>
        private static void Append_Edge_Quad(List<Vector3> edge, Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11)
        {
            edge.Add(p00);
            edge.Add(p10);
            edge.Add(p10);
            edge.Add(p11);
            edge.Add(p11);
            edge.Add(p01);
            edge.Add(p01);
            edge.Add(p00);
        }
        /// <summary>
        /// 登记所属大格——采样点所属的格下标（gy × Size_X + gx），已登记则跳过（去重）。
        /// </summary>
        /// <param name="cells">大格下标列表。</param>
        /// <param name="cell_index">大格下标。</param>
        private static void Add_Big_Cell(List<int> cells, int cell_index)
        {
            for (int i = 0; i < cells.Count; i = i + 1)
            {
                if (cells[i] == cell_index)
                {
                    return;
                }
            }
            cells.Add(cell_index);
        }

        /// <summary>
        /// 笔刷预览填充透明度——半透明淡绿面压在实体几何之上仍可读出地形。
        /// </summary>
        private const float Brush_Fill_Alpha = 0.25f;

        /// <summary>
        /// 笔刷预览边框透明度——亮边勾出选中格的边界。
        /// </summary>
        private const float Brush_Edge_Alpha = 0.85f;

        /// <summary>
        /// 笔刷格角点——顶点处世界坐标：X / Z 按格角位置、Y 取该顶点高度乘可视放大。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <param name="dx">角点 X 偏移（0 左 · 1 右）。</param>
        /// <param name="dy">角点 Y 偏移（0 下 · 1 上）。</param>
        /// <param name="cell">格宽（引擎单位）。</param>
        /// <param name="half_x">横向半宽（引擎单位）。</param>
        /// <param name="half_y">纵向半宽（引擎单位）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>世界坐标。</returns>
        private static Vector3 Brush_Corner(I_Map map, int gx, int gy, int dx, int dy, float cell, float half_x, float half_y, float fixed_per_unit, float height_scale)
        {
            float height = (float)map.Get_Vertex_Height(gx + dx, gy + dy);
            float world_x = ((float)gx + (float)dx) * cell - half_x;
            float world_z = ((float)gy + (float)dy) * cell - half_y;
            float world_y = height / fixed_per_unit * height_scale + Debug_Lift;
            return new Vector3(world_x, world_y, world_z);
        }
        /// <summary>
        /// 任意世界坐标处的贴地角点——高度取格四顶点双线性插值乘可视放大（与地面可视高度同口径）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="world_x">世界 X（引擎单位）。</param>
        /// <param name="world_z">世界 Z（引擎单位）。</param>
        /// <param name="cell">格宽（引擎单位）。</param>
        /// <param name="half_x">横向半宽（引擎单位）。</param>
        /// <param name="half_y">纵向半宽（引擎单位）。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>世界坐标。</returns>
        private static Vector3 Height_Point_Corner(I_Map map, float world_x, float world_z, float cell, float half_x, float half_y, float fixed_per_unit, float height_scale)
        {
            float fx = (world_x + half_x) / cell;
            float fz = (world_z + half_y) / cell;
            int x0 = (int)Math.Floor(fx);
            int z0 = (int)Math.Floor(fz);
            float tx = fx - (float)x0;
            float tz = fz - (float)z0;
            int sx0 = Clamp_Index(x0, map.Size_X);
            int sz0 = Clamp_Index(z0, map.Size_Y);
            int sx1 = Clamp_Index(x0 + 1, map.Size_X);
            int sz1 = Clamp_Index(z0 + 1, map.Size_Y);
            float h00 = (float)map.Get_Vertex_Height(sx0, sz0);
            float h10 = (float)map.Get_Vertex_Height(sx1, sz0);
            float h01 = (float)map.Get_Vertex_Height(sx0, sz1);
            float h11 = (float)map.Get_Vertex_Height(sx1, sz1);
            float top = h00 + (h10 - h00) * tx;
            float bottom = h01 + (h11 - h01) * tx;
            float height = top + (bottom - top) * tz;
            return new Vector3(world_x, height / fixed_per_unit * height_scale + Debug_Lift, world_z);
        }
        /// <summary>
        /// 顶点下标钳制——越界采样贴边取值。
        /// </summary>
        /// <param name="value">下标。</param>
        /// <param name="max">上界（含）。</param>
        /// <returns>钳制后的下标。</returns>
        private static int Clamp_Index(int value, int max)
        {
            if (value < 0)
            {
                return 0;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }

        /// <summary>
        /// 笔刷浮层材质——固定色 + 指定透明度 + 无光照 + 双面（同 debug 层材质口径）。
        /// </summary>
        /// <param name="layer_color">层色（来自 <see cref="EDG_Colors"/>）。</param>
        /// <param name="alpha">透明度。</param>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Brush_Material(Color layer_color, float alpha)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(layer_color.R, layer_color.G, layer_color.B, alpha);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            return material;
        }

        /// <summary>
        /// 半径圆盘——半径 1 · 薄片厚，实例按类型参数 radius 缩放。
        /// </summary>
        /// <returns>网格。</returns>
        public static CylinderMesh Build_Radius_Mesh()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = Slice_Thickness;
            cylinder.Material = Build_Material(EDG_Colors.Debug_Radius);
            return cylinder;
        }

        /// <summary>
        /// 高度立柱——半径 1 · 高 1，实例按 (立柱半径, height, 立柱半径) 缩放。
        /// </summary>
        /// <returns>网格。</returns>
        public static CylinderMesh Build_Height_Mesh()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = 1.0f;
            cylinder.Material = Build_Material(EDG_Colors.Debug_Height);
            return cylinder;
        }

        /// <summary>
        /// 点击盒圆周分段数——圆柱上下两圆各按此数折线近似。
        /// </summary>
        public const int Pick_Circle_Segments = 24;

        /// <summary>
        /// 点击盒方柱线框——底面 4 边 + 顶面 4 边 + 4 根竖线（共 12 条边）。
        /// 单位网格：X / Z 取 [-1, 1]、Y 取 [0, 1]——实例按 (pick_radius, pick_height, pick_radius) 缩放。
        /// </summary>
        /// <returns>线框网格。</returns>
        public static ArrayMesh Build_Pick_Box_Mesh()
        {
            Vector3[] points = new Vector3[24];
            int cursor = 0;
            Vector3[] bottom = new Vector3[4];
            bottom[0] = new Vector3(-1.0f, 0.0f, -1.0f);
            bottom[1] = new Vector3(1.0f, 0.0f, -1.0f);
            bottom[2] = new Vector3(1.0f, 0.0f, 1.0f);
            bottom[3] = new Vector3(-1.0f, 0.0f, 1.0f);
            for (int i = 0; i < 4; i = i + 1)
            {
                Vector3 a = bottom[i];
                Vector3 b = bottom[(i + 1) % 4];
                Add_Pick_Segment(points, ref cursor, a, b);
                Add_Pick_Segment(points, ref cursor, new Vector3(a.X, 1.0f, a.Z), new Vector3(b.X, 1.0f, b.Z));
                Add_Pick_Segment(points, ref cursor, a, new Vector3(a.X, 1.0f, a.Z));
            }
            return Build_Pick_Mesh(points);
        }

        /// <summary>
        /// 点击盒圆柱线框——上下两个圆形描边 + 左上 / 左下 / 右上 / 右下四根高度线。
        /// 单位网格：底面圆心在原点、半径 1 在 XZ 平面、Y 取 [0, 1]——实例按 (pick_radius, pick_height, pick_radius) 缩放。
        /// </summary>
        /// <returns>线框网格。</returns>
        public static ArrayMesh Build_Pick_Cylinder_Mesh()
        {
            int segments = Pick_Circle_Segments;
            Vector3[] points = new Vector3[segments * 4 + 8];
            int cursor = 0;
            for (int i = 0; i < segments; i = i + 1)
            {
                float angle_0 = Mathf.Tau * (float)i / (float)segments;
                float angle_1 = Mathf.Tau * (float)(i + 1) / (float)segments;
                Vector3 low_0 = new Vector3(Mathf.Cos(angle_0), 0.0f, Mathf.Sin(angle_0));
                Vector3 low_1 = new Vector3(Mathf.Cos(angle_1), 0.0f, Mathf.Sin(angle_1));
                Add_Pick_Segment(points, ref cursor, low_0, low_1);
                Add_Pick_Segment(points, ref cursor, new Vector3(low_0.X, 1.0f, low_0.Z), new Vector3(low_1.X, 1.0f, low_1.Z));
            }
            for (int i = 0; i < 4; i = i + 1)
            {
                float angle = Mathf.Pi * 0.25f + Mathf.Pi * 0.5f * (float)i;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                Add_Pick_Segment(points, ref cursor, new Vector3(x, 0.0f, z), new Vector3(x, 1.0f, z));
            }
            return Build_Pick_Mesh(points);
        }

        /// <summary>
        /// 追加一条线框线段——每条线两点，按 `PrimitiveType.Lines` 的成对布局写入。
        /// </summary>
        /// <param name="points">顶点缓冲。</param>
        /// <param name="cursor">游标（引用回写）。</param>
        /// <param name="from">起点。</param>
        /// <param name="to">终点。</param>
        private static void Add_Pick_Segment(Vector3[] points, ref int cursor, Vector3 from, Vector3 to)
        {
            points[cursor] = from;
            points[cursor + 1] = to;
            cursor = cursor + 2;
        }

        /// <summary>
        /// 由成对顶点组出点击盒线框网格——红色无光照材质，`PrimitiveType.Lines`。
        /// </summary>
        /// <param name="points">顶点数组（每两点一条线段）。</param>
        /// <returns>线框网格。</returns>
        private static ArrayMesh Build_Pick_Mesh(Vector3[] points)
        {
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
            mesh.SurfaceSetMaterial(0, Build_Pick_Material());
            return mesh;
        }

        /// <summary>
        /// 点击盒线框材质——红色 · 无光照（线框不做透明混合）。
        /// </summary>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Pick_Material()
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = EDG_Colors.Debug_Pick;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return material;
        }

        /// <summary>
        /// 预选闪烁档点击盒线框材质——黄色 · 无光照（hover 黄框覆盖层专用）。
        /// </summary>
        /// <returns>材质。</returns>
        public static StandardMaterial3D Build_Pick_Hover_Material()
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = EDG_Colors.Debug_Pick_Hover;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return material;
        }

        /// <summary>
        /// 层材质——固定层色 + 半透明 + 无光照，两侧可见（叠在实体上不被背面剔除吃掉）。
        /// </summary>
        /// <param name="layer_color">层色（来自 <see cref="EDG_Colors"/>）。</param>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Material(Color layer_color)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(layer_color.R, layer_color.G, layer_color.B, Layer_Alpha);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            return material;
        }
    }
}
