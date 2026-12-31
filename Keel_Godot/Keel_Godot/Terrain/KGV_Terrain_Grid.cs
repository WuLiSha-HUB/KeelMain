using System.Collections.Generic;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 地形网格线生成器——按逻辑格顶点连成正交网格线段：横纵相邻顶点逐段相连，顶点高度取地图顶点阵列
    /// 并按可视放大，是地形的真实逻辑空间骨架（口径 → docs/asset-spec.md §八）。
    /// 颜色由调用方传入（编辑器取 `EDG_Colors.Debug_Terrain` 单点）——本类不定色。
    /// 线宽 2px（屏幕空间恒定）：线几何仍是 Lines，逐顶点在 UV / UV2 里带「到另一端的位移」与「侧向符号」，
    /// 由着色器按屏幕空间法向扩宽——Vulkan 的 Lines 线宽固定 1px，不扩宽到不了 2px。
    /// </summary>
    public static class KGV_Terrain_Grid
    {
        /// <summary>
        /// 网格线屏幕宽度（像素）——本层 2px；其余 debug 层与笔刷浮层保持 1px。
        /// </summary>
        public const float Line_Width_Px = 2.0f;

        /// <summary>
        /// 线宽着色器源代码——顶点阶段把线段两端投影到屏幕，取屏幕法向按 width_px 半宽向两侧扩；
        /// UV 携带另一端位移 X / Z、UV2 携带位移 Y 与侧向符号（-1 / +1）。
        /// 近平面守卫：任一端点裁剪空间 w ≤ 0（在相机背后 / 贴近平面的段）→ 不扩宽、原样输出 `clip_self` 交 GPU 裁剪——
        /// 若用极小 w 兜底去投影背后端点，会把它算出天文数字并在镜头地平线上方拉出满屏乱线。
        /// </summary>
        public const string Line_Shader_Code = "shader_type spatial;\nrender_mode unshaded, cull_disabled, depth_draw_never;\n\nuniform float width_px = 2.0;\nuniform vec2 viewport_size = vec2(1920.0, 1080.0);\nuniform vec4 line_color : source_color = vec4(1.0, 0.85, 0.0, 1.0);\n\nvoid vertex()\n{\n\tvec4 clip_self = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);\n\tvec3 other = VERTEX + vec3(UV.x, UV2.x, UV.y);\n\tvec4 clip_other = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(other, 1.0);\n\tif (clip_self.w <= 0.0001 || clip_other.w <= 0.0001)\n\t{\n\t\tPOSITION = clip_self;\n\t}\n\telse\n\t{\n\t\tvec2 half_view = viewport_size * 0.5;\n\t\tvec2 px_self = clip_self.xy / clip_self.w * half_view;\n\t\tvec2 px_other = clip_other.xy / clip_other.w * half_view;\n\t\tvec2 dir = px_other - px_self;\n\t\tif (length(dir) < 0.0001)\n\t\t{\n\t\t\tdir = vec2(1.0, 0.0);\n\t\t}\n\t\tvec2 normal = normalize(vec2(-dir.y, dir.x));\n\t\tif (normal.y < 0.0 || (normal.y == 0.0 && normal.x < 0.0))\n\t\t{\n\t\t\tnormal = -normal;\n\t\t}\n\t\tvec2 shifted = px_self + normal * (width_px * 0.5 * UV2.y);\n\t\tvec2 ndc = shifted / half_view;\n\t\tPOSITION = vec4(ndc * clip_self.w, clip_self.z, clip_self.w);\n\t}\n}\n\nvoid fragment()\n{\n\tALBEDO = line_color.rgb;\n\tALPHA = 1.0;\n}\n";

        /// <summary>
        /// 构建地形网格线网格——逻辑格顶点 (Size_X + 1) × (Size_Y + 1)，沿 X / Z 两向逐段相连。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <param name="lift">离地抬升（引擎单位）——网格线浮在地形之上不被地形遮住。</param>
        /// <param name="line_color">线色。</param>
        /// <returns>线框网格（`PrimitiveType.Lines`，每次一段两顶点；UV = 另一端位移 X / Z · UV2 = 另一端位移 Y / 侧向符号）。</returns>
        public static ArrayMesh Build_Mesh(KGV_Map_View map, float fixed_per_unit, float height_scale, float lift, Color line_color)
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
                    float world_y = (float)map.Get_Vertex_Height(vx, vy) / fixed_per_unit * height_scale + lift;
                    grid[vy * vertex_x + vx] = new Vector3(world_x, world_y, world_z);
                }
            }
            int segment_count = size_x * vertex_y + size_y * vertex_x;
            Vector3[] points = new Vector3[segment_count * 2];
            Vector2[] other_xz = new Vector2[segment_count * 2];
            Vector2[] other_y_side = new Vector2[segment_count * 2];
            int cursor = 0;
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int index = vy * vertex_x + vx;
                    if (vx < size_x)
                    {
                        Add_Segment(points, other_xz, other_y_side, ref cursor, grid[index], grid[index + 1]);
                    }
                    if (vy < size_y)
                    {
                        Add_Segment(points, other_xz, other_y_side, ref cursor, grid[index], grid[index + vertex_x]);
                    }
                }
            }
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            arrays[(int)Mesh.ArrayType.TexUV] = other_xz;
            arrays[(int)Mesh.ArrayType.TexUV2] = other_y_side;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
            mesh.SurfaceSetMaterial(0, Build_Material(line_color));
            return mesh;
        }

        /// <summary>
        /// 按块切出地形网格线——先按全图建一份线框（同一套线段），再按线段中点所属块分桶；
        /// 块边界的顶点列只归一侧块，全图线段不重不漏；材质全块共享同一份（`viewport_size` 设一处即全块生效）（K150）。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <param name="chunk_cells">块边长（格 · 须 &gt; 0）。</param>
        /// <param name="lift">离地抬升（引擎单位）。</param>
        /// <param name="line_color">线色。</param>
        /// <param name="segment_counts">输出：逐块线段数（下标 = 块号）。</param>
        /// <returns>逐块线框网格（空块为 null；下标 = 块号）。</returns>
        public static ArrayMesh?[] Build_Chunk_Meshes(KGV_Map_View map, float fixed_per_unit, float height_scale, int chunk_cells, float lift, Color line_color, out int[] segment_counts)
        {
            ArrayMesh whole = Build_Mesh(map, fixed_per_unit, height_scale, lift, line_color);
            int chunk_x = (map.Size_X + chunk_cells - 1) / chunk_cells;
            int chunk_y = (map.Size_Y + chunk_cells - 1) / chunk_cells;
            int chunk_count = chunk_x * chunk_y;
            segment_counts = new int[chunk_count];
            List<Vector3>?[] chunk_points = new List<Vector3>?[chunk_count];
            List<Vector2>?[] chunk_other_xz = new List<Vector2>?[chunk_count];
            List<Vector2>?[] chunk_other_y_side = new List<Vector2>?[chunk_count];
            Godot.Collections.Array arrays = whole.SurfaceGetArrays(0);
            Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            Vector2[] other_xz = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            Vector2[] other_y_side = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float chunk_size = (float)chunk_cells * cell;
            for (int p = 0; p + 1 < points.Length; p = p + 2)
            {
                float middle_x = (points[p].X + points[p + 1].X) * 0.5f;
                float middle_z = (points[p].Z + points[p + 1].Z) * 0.5f;
                int cx = (int)Mathf.Floor((middle_x + half_x) / chunk_size);
                int cy = (int)Mathf.Floor((middle_z + half_y) / chunk_size);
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
                int chunk_index = cy * chunk_x + cx;
                segment_counts[chunk_index] = segment_counts[chunk_index] + 1;
                List<Vector3>? bucket = chunk_points[chunk_index];
                if (bucket == null)
                {
                    bucket = new List<Vector3>();
                    chunk_points[chunk_index] = bucket;
                    chunk_other_xz[chunk_index] = new List<Vector2>();
                    chunk_other_y_side[chunk_index] = new List<Vector2>();
                }
                bucket.Add(points[p]);
                bucket.Add(points[p + 1]);
                chunk_other_xz[chunk_index]!.Add(other_xz[p]);
                chunk_other_xz[chunk_index]!.Add(other_xz[p + 1]);
                chunk_other_y_side[chunk_index]!.Add(other_y_side[p]);
                chunk_other_y_side[chunk_index]!.Add(other_y_side[p + 1]);
            }
            ArrayMesh?[] result = new ArrayMesh?[chunk_count];
            Material? material = whole.SurfaceGetMaterial(0);
            for (int chunk_index = 0; chunk_index < chunk_count; chunk_index = chunk_index + 1)
            {
                List<Vector3>? bucket = chunk_points[chunk_index];
                if (bucket == null || bucket.Count == 0)
                {
                    continue;
                }
                Godot.Collections.Array chunk_arrays = new Godot.Collections.Array();
                chunk_arrays.Resize((int)Mesh.ArrayType.Max);
                chunk_arrays[(int)Mesh.ArrayType.Vertex] = bucket.ToArray();
                chunk_arrays[(int)Mesh.ArrayType.TexUV] = chunk_other_xz[chunk_index]!.ToArray();
                chunk_arrays[(int)Mesh.ArrayType.TexUV2] = chunk_other_y_side[chunk_index]!.ToArray();
                ArrayMesh mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, chunk_arrays);
                mesh.SurfaceSetMaterial(0, material);
                result[chunk_index] = mesh;
            }
            return result;
        }

        /// <summary>
        /// 追加一条线段——两端各带「到另一端的位移」与侧向符号（-1 / +1），供着色器屏幕空间扩宽。
        /// </summary>
        /// <param name="points">端点世界坐标缓冲。</param>
        /// <param name="other_xz">另一端位移 X / Z 缓冲。</param>
        /// <param name="other_y_side">另一端位移 Y 与侧向符号缓冲。</param>
        /// <param name="cursor">写入游标。</param>
        /// <param name="a">起点。</param>
        /// <param name="b">终点。</param>
        private static void Add_Segment(Vector3[] points, Vector2[] other_xz, Vector2[] other_y_side, ref int cursor, Vector3 a, Vector3 b)
        {
            points[cursor] = a;
            points[cursor + 1] = b;
            other_xz[cursor] = new Vector2(b.X - a.X, b.Z - a.Z);
            other_xz[cursor + 1] = new Vector2(a.X - b.X, a.Z - b.Z);
            other_y_side[cursor] = new Vector2(b.Y - a.Y, -1.0f);
            other_y_side[cursor + 1] = new Vector2(a.Y - b.Y, 1.0f);
            cursor = cursor + 2;
        }

        /// <summary>
        /// 地形网格线材质——无光照 · 屏幕空间 2px 扩宽（着色器代码内置于本类，零外部资源）。
        /// </summary>
        /// <param name="line_color">线色。</param>
        /// <returns>着色器材质。</returns>
        public static ShaderMaterial Build_Material(Color line_color)
        {
            Shader shader = new Shader();
            shader.Code = Line_Shader_Code;
            ShaderMaterial material = new ShaderMaterial();
            material.Shader = shader;
            material.SetShaderParameter("width_px", Line_Width_Px);
            material.SetShaderParameter("line_color", line_color);
            return material;
        }
    }
}
