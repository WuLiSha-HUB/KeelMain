using System;
using Godot;
using Keel_Godot;
using TG_Game;

namespace TG_View
{
    /// <summary>
    /// 测试世界外观——3D 空间 + 摄像机 + 地形地面 + 装饰物虚影 + 实体圆片。
    /// 节点树由 Main.tscn 声明；本脚本只配资源（Mesh / Material / MultiMesh）与每帧属性，
    /// 不建树、不改节点名——符合「UI 结构先落 .tscn，运行时零建树」。
    /// 数据只来自画面帧（实体位置与半径）与门面给出的地图三层数据（通行 / 地形 / 顶点高度）；
    /// 装饰物是纯外观数据，由本层自持读取，逻辑层不认识它。
    /// </summary>
    public partial class TG_View_World3D : Node3D
    {
        /// <summary>
        /// 世界单位到引擎单位的换算——100 世界单位 = 1 米，故 100000 千分位定点 = 1 引擎单位。
        /// </summary>
        public const float Fixed_Per_Unit = 100000.0f;

        /// <summary>
        /// 高度的可视放大系数——地形起伏按逻辑单位换算后不足百分之一格宽，渲染时放大便于肉眼验收。
        /// 只影响呈现，不参与任何判定。
        /// </summary>
        public const float Height_Visual_Scale = 8.0f;

        /// <summary>
        /// 实体圆片高度（引擎单位）——只作可视厚度，不参与任何判定。
        /// </summary>
        public const float Entity_Height = 0.4f;

        /// <summary>
        /// 实体圆片池容量——与空间地图槽位上限一致。
        /// </summary>
        public const int Entity_Pool_Size = 64;

        /// <summary>
        /// 地面网格的显示分辨率（长边格数）——地形色与高度按显示格聚合，不为每逻辑格建面片。
        /// </summary>
        public const int Ground_Display_Size = 128;

        /// <summary>
        /// 世界横向宽度（引擎单位）。
        /// </summary>
        private float _world_x;

        /// <summary>
        /// 世界纵向宽度（引擎单位）。
        /// </summary>
        private float _world_y;

        /// <summary>
        /// 横向半宽（引擎单位）——逻辑原点是左下角，渲染以中心为原点。
        /// </summary>
        private float _half_x;

        /// <summary>
        /// 纵向半宽（引擎单位）。
        /// </summary>
        private float _half_y;

        /// <summary>
        /// 实体实例网格——一次绘制全部圆片，避免逐实体建节点。
        /// </summary>
        private MultiMesh _entity_mesh = null!;

        /// <summary>
        /// 装饰物实例网格——一次绘制全部装饰物虚影。
        /// </summary>
        private MultiMesh _deco_mesh = null!;

        /// <summary>
        /// 摄像机。
        /// </summary>
        private Camera3D _camera = null!;

        /// <summary>
        /// 地面网格节点。
        /// </summary>
        private MeshInstance3D _ground = null!;

        /// <summary>
        /// 实体多实例节点。
        /// </summary>
        private MultiMeshInstance3D _entities = null!;

        /// <summary>
        /// 装饰物多实例节点。
        /// </summary>
        private MultiMeshInstance3D _decos = null!;
        /// <summary>
        /// 实体实例的底面中心（引擎坐标）——点选与屏幕投影共用。
        /// </summary>
        private Vector3[] _entity_bottoms = new Vector3[Entity_Pool_Size];
        /// <summary>
        /// 实体实例的点击盒——形状 / 半径 / 高取数据集类型三参（`docs/entity-set.md` §三），与渲染尺寸不同源。
        /// </summary>
        private KGV_Pick_Box[] _entity_boxes = new KGV_Pick_Box[Entity_Pool_Size];
        /// <summary>
        /// 当前有效实体实例数——点选遍历用。
        /// </summary>
        private int _entity_count;

        /// <summary>
        /// 进入场景树：取节点、配资源、摆相机。
        /// </summary>
        public override void _Ready()
        {
            _camera = GetNode<Camera3D>("World_Camera");
            _ground = GetNode<MeshInstance3D>("World_Ground");
            _entities = GetNode<MultiMeshInstance3D>("World_Entities");
            _decos = GetNode<MultiMeshInstance3D>("World_Decos");
        }
        /// <summary>
        /// 按已装载的地图配置世界——须在宿主门面建立之后调用（地图与装饰物此前方可用）。
        /// 节点引用由 _Ready 取好；本方法只按数据建资源，不建树。
        /// </summary>
        public void Configure()
        {
            int size_x = TG_World_Data.Get_Map_Size_X();
            int size_y = TG_World_Data.Get_Map_Size_Y();
            int cell_size = TG_World_Data.Get_Cell_Size();
            _world_x = (float)size_x * (float)cell_size / Fixed_Per_Unit;
            _world_y = (float)size_y * (float)cell_size / Fixed_Per_Unit;
            _half_x = _world_x * 0.5f;
            _half_y = _world_y * 0.5f;
            Build_Camera();
            Build_Ground();
            Build_Entities();
            Build_Decos();
        }

        /// <summary>
        /// 按画面帧同步实体圆片——没有实体的帧把可见实例数归零。
        /// </summary>
        /// <param name="view">画面帧全文。</param>
        public void Sync(string view)
        {
            if (_entity_mesh == null)
            {
                return;
            }
            int used = 0;
            int cursor = 0;
            bool in_entity_section = false;
            while (cursor < view.Length && used < Entity_Pool_Size)
            {
                int line_end = view.IndexOf('\n', cursor);
                if (line_end < 0)
                {
                    line_end = view.Length;
                }
                string line = view.Substring(cursor, line_end - cursor);
                cursor = line_end + 1;
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    in_entity_section = string.Equals(line, "#tg.dogs.entity", System.StringComparison.Ordinal);
                    continue;
                }
                if (in_entity_section == false)
                {
                    continue;
                }
                if (line.StartsWith("Entity:", System.StringComparison.Ordinal) == false)
                {
                    continue;
                }
                Apply_Entity(used, line.Substring(7));
                used = used + 1;
            }
            _entity_count = used;
            _entity_mesh.VisibleInstanceCount = used;
        }
        /// <summary>
        /// 点选——屏幕点取最近的实体单元号；未命中返回 0。
        /// 点击盒取数据集类型三参（形状 / 半径 / 高），与渲染尺寸不同源。
        /// </summary>
        /// <param name="screen">屏幕点。</param>
        /// <returns>命中的单元号；未命中 0。</returns>
        public int Pick_Unit_At(Vector2 screen)
        {
            if (_camera == null || _entity_count <= 0)
            {
                return 0;
            }
            return KGV_Pick_Query.Pick_Unit(_camera, screen, new ReadOnlySpan<KGV_Pick_Box>(_entity_boxes, 0, _entity_count));
        }
        /// <summary>
        /// 框选——底面中心投影落在屏幕矩形内的实体单元号，写入调用方缓冲。
        /// </summary>
        /// <param name="screen">屏幕矩形。</param>
        /// <param name="unit_ids">输出缓冲。</param>
        /// <returns>写入数量。</returns>
        public int Box_Select_At(Rect2 screen, int[] unit_ids)
        {
            if (_camera == null || _entity_count <= 0 || unit_ids == null)
            {
                return 0;
            }
            return KGV_Pick_Query.Box_Select(_camera, screen, new ReadOnlySpan<KGV_Pick_Box>(_entity_boxes, 0, _entity_count), unit_ids);
        }
        /// <summary>
        /// 当前有效实体实例数。
        /// </summary>
        public int Entity_Count
        {
            get
            {
                return _entity_count;
            }
        }
        /// <summary>
        /// 实体底面中心在屏幕上的投影点——点选自检与命中核对用。
        /// </summary>
        /// <param name="index">实例下标。</param>
        /// <returns>屏幕点；相机或下标无效时返回零向量。</returns>
        public Vector2 Screen_Point_Of(int index)
        {
            if (_camera == null || index < 0 || index >= _entity_count)
            {
                return Vector2.Zero;
            }
            return _camera.UnprojectPosition(_entity_bottoms[index]);
        }
        /// <summary>
        /// 实体底面中心横向偏移点的屏幕投影——点选判别自检用：证点击盒取数据集三参而非渲染尺寸。
        /// </summary>
        /// <param name="index">实例下标。</param>
        /// <param name="offset_x">世界 X 偏移（引擎单位）。</param>
        /// <returns>屏幕点；相机或下标无效时返回零向量。</returns>
        public Vector2 Screen_Point_Offset_Of(int index, float offset_x)
        {
            if (_camera == null || index < 0 || index >= _entity_count)
            {
                return Vector2.Zero;
            }
            Vector3 point = _entity_bottoms[index] + new Vector3(offset_x, 0.0f, 0.0f);
            return _camera.UnprojectPosition(point);
        }

        /// <summary>
        /// 按相机本地轴平移镜头——右/左沿本地 X，屏幕上下沿本地 Y，与俯视角度无关。
        /// </summary>
        /// <param name="right">本地 X 方向位移（正为右）。</param>
        /// <param name="up">本地 Y 方向位移（正为屏幕上方）。</param>
        public void Pan(float right, float up)
        {
            if (_camera == null)
            {
                return;
            }
            Basis basis = _camera.GlobalTransform.Basis;
            Vector3 delta = basis.X * right + basis.Y * up;
            _camera.Position = _camera.Position + delta;
        }

        /// <summary>
        /// 镜头单次平移步长——世界长边的百分之五。
        /// </summary>
        /// <returns>步长（引擎单位）。</returns>
        public float Get_Pan_Step()
        {
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            return longest * 0.05f;
        }

        /// <summary>
        /// 数画面帧里的实体段数量——冒烟与调试用，只读串。
        /// </summary>
        /// <param name="view">画面帧全文。</param>
        /// <returns>实体数量。</returns>
        public static int Count_Entities(string view)
        {
            int count = 0;
            int cursor = 0;
            while (cursor < view.Length)
            {
                int hit = view.IndexOf("#tg.dogs.entity", cursor, System.StringComparison.Ordinal);
                if (hit < 0)
                {
                    break;
                }
                count = count + 1;
                cursor = hit + 15;
            }
            return count;
        }

        /// <summary>
        /// 摆摄像机——俯视全景，位置与视角按世界尺寸取固定比例（节点已入树，可用 LookAt）。
        /// </summary>
        private void Build_Camera()
        {
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            _camera.Position = new Vector3(0.0f, longest * 0.62f, longest * 0.72f);
            _camera.LookAt(new Vector3(0.0f, 0.0f, longest * 0.05f), Vector3.Up);
            _camera.Current = true;
        }

        /// <summary>
        /// 配地面——按显示格聚合出一张网格：顶点高度取自地图顶点阵列，颜色取自地形编号。
        /// 地形色走纹理（一格一像素），高度走顶点位移——两者都不为每逻辑格建面片。
        /// </summary>
        private void Build_Ground()
        {
            int size_x = TG_World_Data.Get_Map_Size_X();
            int size_y = TG_World_Data.Get_Map_Size_Y();
            int[] terrain = TG_World_Data.Get_Terrain_Grid();
            int[] height = TG_World_Data.Get_Height_Grid();
            int display_x = Ground_Display_Size;
            int display_y = Ground_Display_Size * size_y / size_x;
            if (display_y < 1)
            {
                display_y = 1;
            }
            ArrayMesh mesh = Build_Ground_Mesh(terrain, height, size_x, size_y, display_x, display_y);
            ImageTexture texture = Build_Ground_Texture(terrain, size_x, size_y, display_x, display_y);
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoTexture = texture;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            _ground.Mesh = mesh;
            _ground.MaterialOverride = material;
            _ground.Position = new Vector3(0.0f, 0.0f, 0.0f);
        }

        /// <summary>
        /// 建地面网格——顶点数 (display_x + 1) × (display_y + 1)，高度按顶点阵列采样。
        /// </summary>
        /// <param name="terrain">地形编号网格。</param>
        /// <param name="height">顶点高度网格。</param>
        /// <param name="size_x">逻辑横向格数。</param>
        /// <param name="size_y">逻辑纵向格数。</param>
        /// <param name="display_x">显示横向格数。</param>
        /// <param name="display_y">显示纵向格数。</param>
        /// <returns>地面网格。</returns>
        private ArrayMesh Build_Ground_Mesh(int[] terrain, int[] height, int size_x, int size_y, int display_x, int display_y)
        {
            int vertex_x = display_x + 1;
            int vertex_y = display_y + 1;
            Vector3[] vertices = new Vector3[vertex_x * vertex_y];
            Vector3[] normals = new Vector3[vertex_x * vertex_y];
            Vector2[] uvs = new Vector2[vertex_x * vertex_y];
            int height_width = size_x + 1;
            for (int vy = 0; vy < vertex_y; vy = vy + 1)
            {
                for (int vx = 0; vx < vertex_x; vx = vx + 1)
                {
                    int index = vy * vertex_x + vx;
                    float u = (float)vx / (float)display_x;
                    float v = (float)vy / (float)display_y;
                    int gx = vx * size_x / display_x;
                    int gy = vy * size_y / display_y;
                    if (gx > size_x)
                    {
                        gx = size_x;
                    }
                    if (gy > size_y)
                    {
                        gy = size_y;
                    }
                    float ground_y = (float)height[gy * height_width + gx] / Fixed_Per_Unit * Height_Visual_Scale;
                    vertices[index] = new Vector3(u * _world_x - _half_x, ground_y, (v * _world_y - _half_y));
                    normals[index] = new Vector3(0.0f, 1.0f, 0.0f);
                    uvs[index] = new Vector2(u, 1.0f - v);
                }
            }
            int[] indices = new int[display_x * display_y * 6];
            int cursor = 0;
            for (int vy = 0; vy < display_y; vy = vy + 1)
            {
                for (int vx = 0; vx < display_x; vx = vx + 1)
                {
                    int base_index = vy * vertex_x + vx;
                    indices[cursor] = base_index;
                    indices[cursor + 1] = base_index + vertex_x;
                    indices[cursor + 2] = base_index + 1;
                    indices[cursor + 3] = base_index + 1;
                    indices[cursor + 4] = base_index + vertex_x;
                    indices[cursor + 5] = base_index + vertex_x + 1;
                    cursor = cursor + 6;
                }
            }
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.TexUV] = uvs;
            arrays[(int)Mesh.ArrayType.Index] = indices;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        /// <summary>
        /// 地形纹理——一个显示格取该格覆盖区域内出现最多的地形编号，映射成颜色。
        /// </summary>
        /// <param name="terrain">地形编号网格。</param>
        /// <param name="size_x">逻辑横向格数。</param>
        /// <param name="size_y">逻辑纵向格数。</param>
        /// <param name="display_x">显示横向格数。</param>
        /// <param name="display_y">显示纵向格数。</param>
        /// <returns>纹理。</returns>
        private static ImageTexture Build_Ground_Texture(int[] terrain, int size_x, int size_y, int display_x, int display_y)
        {
            Image image = Image.CreateEmpty(display_x, display_y, false, Image.Format.Rgba8);
            for (int dy = 0; dy < display_y; dy = dy + 1)
            {
                for (int dx = 0; dx < display_x; dx = dx + 1)
                {
                    int gx = dx * size_x / display_x;
                    int gy = dy * size_y / display_y;
                    if (gx >= size_x)
                    {
                        gx = size_x - 1;
                    }
                    if (gy >= size_y)
                    {
                        gy = size_y - 1;
                    }
                    int terrain_id = terrain[gy * size_x + gx];
                    image.SetPixel(dx, display_y - 1 - dy, Terrain_Color(terrain_id));
                }
            }
            return ImageTexture.CreateFromImage(image);
        }

        /// <summary>
        /// 地形编号到占位色——真实贴图接入前的地形区分方式。
        /// </summary>
        /// <param name="terrain_id">地形编号。</param>
        /// <returns>颜色。</returns>
        private static Color Terrain_Color(int terrain_id)
        {
            if (terrain_id == 1)
            {
                return new Color(0.42f, 0.58f, 0.34f);
            }
            if (terrain_id == 2)
            {
                return new Color(0.46f, 0.46f, 0.48f);
            }
            if (terrain_id == 3)
            {
                return new Color(0.76f, 0.68f, 0.45f);
            }
            if (terrain_id == 0)
            {
                return new Color(0.30f, 0.30f, 0.34f);
            }
            return new Color(0.55f, 0.42f, 0.60f);
        }

        /// <summary>
        /// 配实体实例网格——一个 MultiMesh 承载全部圆片，靠 transform 表达位置与半径。
        /// </summary>
        private void Build_Entities()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = Entity_Height;
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(0.92f, 0.55f, 0.24f);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            cylinder.Material = material;
            _entity_mesh = new MultiMesh();
            _entity_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            _entity_mesh.UseColors = false;
            _entity_mesh.InstanceCount = Entity_Pool_Size;
            _entity_mesh.Mesh = cylinder;
            _entity_mesh.VisibleInstanceCount = 0;
            _entity_mesh.CustomAabb = Build_Bounds();
            _entities.Multimesh = _entity_mesh;
        }

        /// <summary>
        /// 配装饰物实例网格——一个 MultiMesh 承载全部虚影圆柱；按类型给半径与高度，按配色编号给颜色。
        /// 资产键本期不加载：一律虚影占位，真实美术接入时替换 Mesh 即可。
        /// </summary>
        private void Build_Decos()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = 1.0f;
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(1.0f, 1.0f, 1.0f, 0.35f);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.VertexColorUseAsAlbedo = true;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            cylinder.Material = material;
            _deco_mesh = new MultiMesh();
            _deco_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            TG_View_Deco_Set set = TG_View_Deco_Reader.Load_Default();
            _deco_mesh.UseColors = true;
            _deco_mesh.InstanceCount = set.Instances.Count;
            _deco_mesh.Mesh = cylinder;
            _deco_mesh.CustomAabb = Build_Bounds();
            for (int i = 0; i < set.Instances.Count; i = i + 1)
            {
                TG_View_Deco_Instance instance = set.Instances[i];
                TG_View_Deco_Type? type = set.Find_Type(instance.Type_Id);
                int radius = 400;
                int height = 800;
                int color_id = 0;
                if (type != null)
                {
                    radius = type.Radius;
                    height = type.Height;
                    color_id = type.Color_Id;
                }
                float engine_radius = (float)radius / Fixed_Per_Unit;
                float engine_height = (float)height / Fixed_Per_Unit;
                float scale = (float)instance.Scale / 1000.0f;
                float center_x = (float)instance.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)instance.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)instance.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity;
                basis = basis.Rotated(Vector3.Up, (float)instance.Yaw / 1000.0f);
                basis = basis.Scaled(new Vector3(engine_radius * scale, engine_height * scale, engine_radius * scale));
                Vector3 origin = new Vector3(center_x, ground_y + engine_height * scale * 0.5f, center_z);
                _deco_mesh.SetInstanceTransform(i, new Transform3D(basis, origin));
                _deco_mesh.SetInstanceColor(i, Deco_Color(color_id));
            }
            _deco_mesh.VisibleInstanceCount = set.Instances.Count;
            _decos.Multimesh = _deco_mesh;
        }

        /// <summary>
        /// 装饰物占位色——按配色编号区分树种 / 岩石 / 灌木。
        /// </summary>
        /// <param name="color_id">配色编号。</param>
        /// <returns>颜色（半透明由材质统一给）。</returns>
        private static Color Deco_Color(int color_id)
        {
            if (color_id == 1)
            {
                return new Color(0.30f, 0.55f, 0.30f);
            }
            if (color_id == 2)
            {
                return new Color(0.55f, 0.55f, 0.58f);
            }
            if (color_id == 3)
            {
                return new Color(0.45f, 0.60f, 0.25f);
            }
            return new Color(0.70f, 0.70f, 0.75f);
        }

        /// <summary>
        /// 世界包围盒——MultiMesh 剔除用，按世界尺寸加高度余量。
        /// </summary>
        /// <returns>包围盒。</returns>
        private Aabb Build_Bounds()
        {
            float top = 8.0f;
            return new Aabb(new Vector3(-_half_x, -top, -_half_y), new Vector3(_world_x, top * 2.0f, _world_y));
        }

        /// <summary>应用一条实体行——格式「槽号|单元号|X|Y|Z|半径|类型号」，写到指定实例下标并留存点选数据（底面中心 / 点击盒）。</summary>
        /// <param name="slot">实例下标。</param>
        /// <param name="payload">Entity 冒号后的正文。</param>
        private void Apply_Entity(int slot, string payload)
        {
            string[] parts = payload.Split('|');
            if (parts.Length < 7)
            {
                return;
            }
            long world_x = Parse_Long(parts[2]);
            long world_y = Parse_Long(parts[3]);
            long world_radius = Parse_Long(parts[5]);
            float engine_x = (float)world_x / Fixed_Per_Unit - _half_x;
            float engine_z = (float)world_y / Fixed_Per_Unit - _half_y;
            float radius = (float)world_radius / Fixed_Per_Unit;
            float shown = radius * 30.0f;
            if (shown < 5.0f)
            {
                shown = 5.0f;
            }
            Basis basis = Basis.Identity.Scaled(new Vector3(shown, 1.0f, shown));
            Vector3 origin = new Vector3(engine_x, Entity_Height * 0.5f, engine_z);
            _entity_mesh.SetInstanceTransform(slot, new Transform3D(basis, origin));
            if (slot < Entity_Pool_Size)
            {
                int unit_id = (int)Parse_Long(parts[1]);
                int type_id = (int)Parse_Long(parts[6]);
                KGV_Pick_Shape shape = KGV_Pick_Shape.Box;
                if (TG_World_Data.Get_Pick_Shape(type_id) == true)
                {
                    shape = KGV_Pick_Shape.Cylinder;
                }
                float box_radius = (float)TG_World_Data.Get_Pick_Radius(type_id) / Fixed_Per_Unit;
                float box_height = (float)TG_World_Data.Get_Pick_Height(type_id) / Fixed_Per_Unit;
                Vector3 bottom = new Vector3(engine_x, 0.0f, engine_z);
                _entity_bottoms[slot] = bottom;
                _entity_boxes[slot] = new KGV_Pick_Box(unit_id, shape, bottom, box_radius, box_height);
            }
        }

        /// <summary>
        /// 解析 64 位整数——解析失败按 0 处理（画面帧由逻辑层产出，理论上不会出现非法值）。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <returns>数值。</returns>
        private static long Parse_Long(string text)
        {
            long value = 0;
            bool parsed = long.TryParse(text, out value);
            if (parsed == false)
            {
                return 0;
            }
            return value;
        }
    }
}
