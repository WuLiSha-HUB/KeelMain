using System.Collections.Generic;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 地形贴图面生成器（K106）——按 docs/art-asset-spec.md §八 的角形图集规则，把地图的地形层展开成逐格贴图面：
    /// 每地形一张 4 × 4 角形图（槽位 = 图集索引），层序 = 图集索引递增（大者在上），
    /// 角点层号 = 相邻 4 格图集索引的最大者（出界格与未铺设格不参与），格层集合 = 四角层号去重升序；
    /// 最低层 mask = 15 不透明满铺，其余层按 mask 取片 alpha 叠上。
    /// 每层一个 surface（逐像素受光材质，render_priority = 层号保叠序）；每顶点法线取所在格点坡度场（K162）；
    /// 缺贴图的层整层跳过（不渲染、不出占位）。
    /// </summary>
    public static class KGV_Terrain_Surface
    {
        /// <summary>
        /// 单片边长（像素）——一片 = 一格 = 1 m → 128 px/m。
        /// </summary>
        public const int Tile_Px = 128;

        /// <summary>
        /// 角形图集每边片数（4 × 4 = 16 片 · 片 = 角形掩码）。
        /// </summary>
        public const int Atlas_Side = 4;

        /// <summary>
        /// 角形图集边长（像素）——4 × 128 = 512。
        /// </summary>
        public const int Atlas_Px = 512;

        /// <summary>
        /// 叠层离地抬升（引擎单位）——叠层与底层共顶点同高，底层不透明写深度后同深度叠层会被挡回；
        /// 抬 2 mm 过深度测试，同时仍受前方地形（任何地形）的视线遮挡。
        /// </summary>
        public const float Overlay_Lift = 0.002f;

        /// <summary>
        /// 地形键 → 贴图路径——`res://Assets/Terrain/terrain_<地形键>.png`（落点 → docs/art-asset-spec.md §八）。
        /// </summary>
        /// <param name="terrain_key">地形键（取自 #Terrain）。</param>
        /// <returns>资源路径。</returns>
        public static string Get_Texture_Path(string terrain_key)
        {
            return "res://Assets/Terrain/terrain_" + terrain_key + ".png";
        }

        /// <summary>
        /// 生成地形贴图面——按角形图集规则逐格铺片；每层拆两 surface：
        /// 底层（mask = 15 满铺）不透明写深度（整片地形受镜头视线遮挡）· 叠层透明（render_priority = 层号 − 16，抬 Overlay_Lift）。
        /// 缺贴图的层整层跳过；地形号 0 与地形键空的地形不建层。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <param name="quad_count">输出：面片总数（底 + 叠）。</param>
        /// <returns>贴图面网格（无可用地形时为空网格）。</returns>
        public static ArrayMesh Build_Mesh(KGV_Map_View map, float fixed_per_unit, float height_scale, out int quad_count)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int slot_count = Atlas_Side * Atlas_Side;
            Texture2D?[] textures = new Texture2D?[slot_count];
            for (int terrain_id = 1; terrain_id <= map.Terrain_Count; terrain_id = terrain_id + 1)
            {
                int atlas = map.Get_Terrain_Atlas(terrain_id);
                if (atlas < 0 || atlas >= slot_count)
                {
                    continue;
                }
                string terrain_key = map.Get_Terrain_Key(terrain_id);
                if (string.IsNullOrEmpty(terrain_key) == true)
                {
                    continue;
                }
                if (textures[atlas] != null)
                {
                    continue;
                }
                string path = Get_Texture_Path(terrain_key);
                if (ResourceLoader.Exists(path) == false)
                {
                    continue;
                }
                Texture2D? texture = ResourceLoader.Load(path) as Texture2D;
                if (texture != null)
                {
                    textures[atlas] = texture;
                }
            }
            int corner_w = size_x + 1;
            int corner_h = size_y + 1;
            int[] corner_layer = new int[corner_w * corner_h];
            for (int i = 0; i < corner_layer.Length; i = i + 1)
            {
                corner_layer[i] = -1;
            }
            for (int vy = 0; vy < corner_h; vy = vy + 1)
            {
                for (int vx = 0; vx < corner_w; vx = vx + 1)
                {
                    int best = -1;
                    for (int dy = -1; dy <= 0; dy = dy + 1)
                    {
                        for (int dx = -1; dx <= 0; dx = dx + 1)
                        {
                            int cx = vx + dx;
                            int cy = vy + dy;
                            if (cx < 0 || cx >= size_x || cy < 0 || cy >= size_y)
                            {
                                continue;
                            }
                            int terrain_id = map.Get_Terrain(cx, cy);
                            if (terrain_id <= 0)
                            {
                                continue;
                            }
                            int atlas = map.Get_Terrain_Atlas(terrain_id);
                            if (atlas < 0 || atlas >= slot_count)
                            {
                                continue;
                            }
                            if (atlas > best)
                            {
                                best = atlas;
                            }
                        }
                    }
                    corner_layer[vy * corner_w + vx] = best;
                }
            }
            Vector3[] corner_normals = new Vector3[corner_w * corner_h];
            for (int vy = 0; vy < corner_h; vy = vy + 1)
            {
                for (int vx = 0; vx < corner_w; vx = vx + 1)
                {
                    corner_normals[vy * corner_w + vx] = Get_Vertex_Normal(map, vx, vy, height_scale);
                }
            }
            List<Vector3>[] base_vertices = new List<Vector3>[slot_count];
            List<Vector2>[] base_uvs = new List<Vector2>[slot_count];
            List<Vector3>[] base_normals = new List<Vector3>[slot_count];
            List<Vector3>[] overlay_vertices = new List<Vector3>[slot_count];
            List<Vector2>[] overlay_uvs = new List<Vector2>[slot_count];
            List<Vector3>[] overlay_normals = new List<Vector3>[slot_count];
            for (int a = 0; a < slot_count; a = a + 1)
            {
                base_vertices[a] = new List<Vector3>();
                base_uvs[a] = new List<Vector2>();
                base_normals[a] = new List<Vector3>();
                overlay_vertices[a] = new List<Vector3>();
                overlay_uvs[a] = new List<Vector2>();
                overlay_normals[a] = new List<Vector3>();
            }
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)size_x * cell * 0.5f;
            float half_y = (float)size_y * cell * 0.5f;
            quad_count = 0;
            Vector3 overlay_lift = new Vector3(0.0f, Overlay_Lift, 0.0f);
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int l00 = corner_layer[gy * corner_w + gx];
                    int l10 = corner_layer[gy * corner_w + gx + 1];
                    int l01 = corner_layer[(gy + 1) * corner_w + gx];
                    int l11 = corner_layer[(gy + 1) * corner_w + gx + 1];
                    int lowest = int.MaxValue;
                    if (l00 >= 0 && l00 < lowest)
                    {
                        lowest = l00;
                    }
                    if (l10 >= 0 && l10 < lowest)
                    {
                        lowest = l10;
                    }
                    if (l01 >= 0 && l01 < lowest)
                    {
                        lowest = l01;
                    }
                    if (l11 >= 0 && l11 < lowest)
                    {
                        lowest = l11;
                    }
                    if (lowest == int.MaxValue)
                    {
                        continue;
                    }
                    Vector3 p00 = new Vector3((float)gx * cell - half_x, (float)map.Get_Vertex_Height(gx, gy) / fixed_per_unit * height_scale, (float)gy * cell - half_y);
                    Vector3 p10 = new Vector3((float)(gx + 1) * cell - half_x, (float)map.Get_Vertex_Height(gx + 1, gy) / fixed_per_unit * height_scale, (float)gy * cell - half_y);
                    Vector3 p01 = new Vector3((float)gx * cell - half_x, (float)map.Get_Vertex_Height(gx, gy + 1) / fixed_per_unit * height_scale, (float)(gy + 1) * cell - half_y);
                    Vector3 p11 = new Vector3((float)(gx + 1) * cell - half_x, (float)map.Get_Vertex_Height(gx + 1, gy + 1) / fixed_per_unit * height_scale, (float)(gy + 1) * cell - half_y);
                    Vector3 n00 = corner_normals[gy * corner_w + gx];
                    Vector3 n10 = corner_normals[gy * corner_w + gx + 1];
                    Vector3 n01 = corner_normals[(gy + 1) * corner_w + gx];
                    Vector3 n11 = corner_normals[(gy + 1) * corner_w + gx + 1];
                    if (textures[lowest] != null)
                    {
                        Append_Quad(base_vertices[lowest], base_uvs[lowest], base_normals[lowest], p00, p10, p01, p11, n00, n10, n01, n11, 15);
                        quad_count = quad_count + 1;
                    }
                    for (int corner = 0; corner < 4; corner = corner + 1)
                    {
                        int layer = l00;
                        if (corner == 1)
                        {
                            layer = l10;
                        }
                        else if (corner == 2)
                        {
                            layer = l01;
                        }
                        else if (corner == 3)
                        {
                            layer = l11;
                        }
                        if (layer <= lowest)
                        {
                            continue;
                        }
                        bool seen = false;
                        for (int earlier = 0; earlier < corner; earlier = earlier + 1)
                        {
                            int other = l00;
                            if (earlier == 1)
                            {
                                other = l10;
                            }
                            else if (earlier == 2)
                            {
                                other = l01;
                            }
                            else if (earlier == 3)
                            {
                                other = l11;
                            }
                            if (other == layer)
                            {
                                seen = true;
                                break;
                            }
                        }
                        if (seen == true)
                        {
                            continue;
                        }
                        int mask = 0;
                        if (l00 >= layer)
                        {
                            mask = mask + 1;
                        }
                        if (l10 >= layer)
                        {
                            mask = mask + 2;
                        }
                        if (l01 >= layer)
                        {
                            mask = mask + 4;
                        }
                        if (l11 >= layer)
                        {
                            mask = mask + 8;
                        }
                        if (mask == 0)
                        {
                            continue;
                        }
                        if (textures[layer] == null)
                        {
                            continue;
                        }
                        Append_Quad(overlay_vertices[layer], overlay_uvs[layer], overlay_normals[layer], p00 + overlay_lift, p10 + overlay_lift, p01 + overlay_lift, p11 + overlay_lift, n00, n10, n01, n11, mask);
                        quad_count = quad_count + 1;
                    }
                }
            }
            ArrayMesh mesh = new ArrayMesh();
            for (int a = 0; a < slot_count; a = a + 1)
            {
                Texture2D? texture = textures[a];
                if (texture == null)
                {
                    continue;
                }
                if (base_vertices[a].Count > 0)
                {
                    Godot.Collections.Array arrays = new Godot.Collections.Array();
                    arrays.Resize((int)Mesh.ArrayType.Max);
                    arrays[(int)Mesh.ArrayType.Vertex] = base_vertices[a].ToArray();
                    arrays[(int)Mesh.ArrayType.Normal] = base_normals[a].ToArray();
                    arrays[(int)Mesh.ArrayType.TexUV] = base_uvs[a].ToArray();
                    mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                    mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, Build_Material(texture, a, false));
                }
                if (overlay_vertices[a].Count > 0)
                {
                    Godot.Collections.Array arrays = new Godot.Collections.Array();
                    arrays.Resize((int)Mesh.ArrayType.Max);
                    arrays[(int)Mesh.ArrayType.Vertex] = overlay_vertices[a].ToArray();
                    arrays[(int)Mesh.ArrayType.Normal] = overlay_normals[a].ToArray();
                    arrays[(int)Mesh.ArrayType.TexUV] = overlay_uvs[a].ToArray();
                    mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                    mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, Build_Material(texture, a, true));
                }
            }
            return mesh;
        }

        /// <summary>
        /// 按块切出地形贴图面——先按全图建一份贴图面（角形图集规则不变），再按面片中心所属块分桶，
        /// 每块一张 ArrayMesh（块边界与格线对齐、无跨块面片）；材质沿用全图那一份，全块一致（K150）。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="fixed_per_unit">世界单位到引擎单位的换算。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <param name="chunk_cells">块边长（格 · 须 &gt; 0）。</param>
        /// <param name="quad_counts">输出：逐块面片数（下标 = 块号）。</param>
        /// <returns>逐块贴图面网格（空块为 null；下标 = 块号）。</returns>
        public static ArrayMesh?[] Build_Chunk_Meshes(KGV_Map_View map, float fixed_per_unit, float height_scale, int chunk_cells, out int[] quad_counts)
        {
            int quad_total = 0;
            ArrayMesh whole = Build_Mesh(map, fixed_per_unit, height_scale, out quad_total);
            int chunk_x = (map.Size_X + chunk_cells - 1) / chunk_cells;
            int chunk_y = (map.Size_Y + chunk_cells - 1) / chunk_cells;
            int chunk_count = chunk_x * chunk_y;
            quad_counts = new int[chunk_count];
            int surface_count = whole.GetSurfaceCount();
            List<Vector3>?[,] chunk_vertices = new List<Vector3>?[chunk_count, surface_count];
            List<Vector3>?[,] chunk_normals = new List<Vector3>?[chunk_count, surface_count];
            List<Vector2>?[,] chunk_uvs = new List<Vector2>?[chunk_count, surface_count];
            float cell = (float)map.Cell_Size / fixed_per_unit;
            float half_x = (float)map.Size_X * cell * 0.5f;
            float half_y = (float)map.Size_Y * cell * 0.5f;
            float chunk_size = (float)chunk_cells * cell;
            for (int s = 0; s < surface_count; s = s + 1)
            {
                Godot.Collections.Array arrays = whole.SurfaceGetArrays(s);
                Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                Vector2[] uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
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
                    int chunk_index = cy * chunk_x + cx;
                    quad_counts[chunk_index] = quad_counts[chunk_index] + 1;
                    List<Vector3>? bucket = chunk_vertices[chunk_index, s];
                    if (bucket == null)
                    {
                        bucket = new List<Vector3>();
                        chunk_vertices[chunk_index, s] = bucket;
                        chunk_normals[chunk_index, s] = new List<Vector3>();
                        chunk_uvs[chunk_index, s] = new List<Vector2>();
                    }
                    List<Vector3> bucket_normals = chunk_normals[chunk_index, s]!;
                    List<Vector2> bucket_uvs = chunk_uvs[chunk_index, s]!;
                    for (int k = 0; k < 6; k = k + 1)
                    {
                        bucket.Add(vertices[q + k]);
                        bucket_normals.Add(normals[q + k]);
                        bucket_uvs.Add(uvs[q + k]);
                    }
                }
            }
            ArrayMesh?[] result = new ArrayMesh?[chunk_count];
            for (int chunk_index = 0; chunk_index < chunk_count; chunk_index = chunk_index + 1)
            {
                ArrayMesh? built = null;
                for (int s = 0; s < surface_count; s = s + 1)
                {
                    List<Vector3>? bucket = chunk_vertices[chunk_index, s];
                    if (bucket == null || bucket.Count == 0)
                    {
                        continue;
                    }
                    if (built == null)
                    {
                        built = new ArrayMesh();
                    }
                    Godot.Collections.Array arrays = new Godot.Collections.Array();
                    arrays.Resize((int)Mesh.ArrayType.Max);
                    arrays[(int)Mesh.ArrayType.Vertex] = bucket.ToArray();
                    arrays[(int)Mesh.ArrayType.Normal] = chunk_normals[chunk_index, s]!.ToArray();
                    arrays[(int)Mesh.ArrayType.TexUV] = chunk_uvs[chunk_index, s]!.ToArray();
                    built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                    built.SurfaceSetMaterial(built.GetSurfaceCount() - 1, whole.SurfaceGetMaterial(s));
                }
                result[chunk_index] = built;
            }
            return result;
        }

        /// <summary>
        /// 追加一张四边形面与它的角形片 UV——片 (row, col) = (mask / 4, mask % 4)；
        /// 角形图图像上方 = 世界高 Y 侧（低 Y 在图像下方）。
        /// </summary>
        /// <param name="vertices">该层的顶点缓冲。</param>
        /// <param name="uvs">该层的 UV 缓冲。</param>
        /// <param name="normals">该层的法线缓冲。</param>
        /// <param name="p00">低 X 低 Y 角（世界坐标）。</param>
        /// <param name="p10">高 X 低 Y 角。</param>
        /// <param name="p01">低 X 高 Y 角。</param>
        /// <param name="p11">高 X 高 Y 角。</param>
        /// <param name="n00">低 X 低 Y 角的格点法线。</param>
        /// <param name="n10">高 X 低 Y 角的格点法线。</param>
        /// <param name="n01">低 X 高 Y 角的格点法线。</param>
        /// <param name="n11">高 X 高 Y 角的格点法线。</param>
        /// <param name="mask">角形掩码（0–15）。</param>
        private static void Append_Quad(List<Vector3> vertices, List<Vector2> uvs, List<Vector3> normals,
            Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11, Vector3 n00, Vector3 n10, Vector3 n01, Vector3 n11, int mask)
        {
            int row = mask / Atlas_Side;
            int col = mask % Atlas_Side;
            float inset = 0.5f / (float)Atlas_Px;
            float u0 = (float)col / (float)Atlas_Side + inset;
            float u1 = (float)(col + 1) / (float)Atlas_Side - inset;
            float v0 = (float)row / (float)Atlas_Side + inset;
            float v1 = (float)(row + 1) / (float)Atlas_Side - inset;
            Vector2 uv00 = new Vector2(u0, v1);
            Vector2 uv10 = new Vector2(u1, v1);
            Vector2 uv01 = new Vector2(u0, v0);
            Vector2 uv11 = new Vector2(u1, v0);
            vertices.Add(p00);
            uvs.Add(uv00);
            normals.Add(n00);
            vertices.Add(p10);
            uvs.Add(uv10);
            normals.Add(n10);
            vertices.Add(p11);
            uvs.Add(uv11);
            normals.Add(n11);
            vertices.Add(p00);
            uvs.Add(uv00);
            normals.Add(n00);
            vertices.Add(p11);
            uvs.Add(uv11);
            normals.Add(n11);
            vertices.Add(p01);
            uvs.Add(uv01);
            normals.Add(n01);
        }

        /// <summary>
        /// 格点法线——取格点坡度（`KGV_Map_View.Get_Vertex_Slope`）按可视高度换算成法线：
        /// N = normalize(−slope_x × height_scale / 1000, 1, −slope_y × height_scale / 1000)
        /// （逻辑 Z-up → 引擎 Y-up · 可视放大计入 · 平地得 (0,1,0)）。
        /// </summary>
        /// <param name="map">地图视图。</param>
        /// <param name="vx">格点 X 下标（0..Size_X）。</param>
        /// <param name="vy">格点 Y 下标（0..Size_Y）。</param>
        /// <param name="height_scale">高度可视放大系数。</param>
        /// <returns>单位法线。</returns>
        private static Vector3 Get_Vertex_Normal(KGV_Map_View map, int vx, int vy, float height_scale)
        {
            long slope_x = 0;
            long slope_y = 0;
            map.Get_Vertex_Slope(vx, vy, out slope_x, out slope_y);
            float nx = -(float)slope_x * height_scale / 1000.0f;
            float nz = -(float)slope_y * height_scale / 1000.0f;
            Vector3 normal = new Vector3(nx, 1.0f, nz);
            return normal.Normalized();
        }

        /// <summary>
        /// 地形层材质——贴图 · 受光（逐像素 · 粗糙度 1）· 双面可见（K162）。
        /// 底层（overlay = false）不透明：写深度，整片地形受镜头视线遮挡；
        /// 叠层（overlay = true）alpha 混合 · render_priority = 层号 − 16（层内大者在上，且整体低于 0 让 debug 层与笔刷浮层压在上面）。
        /// </summary>
        /// <param name="texture">角形图集贴图。</param>
        /// <param name="layer">层号（= 图集索引）。</param>
        /// <param name="overlay">true = 叠层（透明）· false = 底层（不透明写深度）。</param>
        /// <returns>材质。</returns>
        public static StandardMaterial3D Build_Material(Texture2D texture, int layer, bool overlay)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoTexture = texture;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
            material.Roughness = 1.0f;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            if (overlay == true)
            {
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.RenderPriority = layer - Atlas_Side * Atlas_Side;
            }
            return material;
        }
    }
}
