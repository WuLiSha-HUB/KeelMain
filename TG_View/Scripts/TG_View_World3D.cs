using Godot;
using TG_Game;

namespace TG_View
{
    /// <summary>
    /// 测试世界外观——3D 空间 + 摄像机 + 棋盘地面 + 实体圆片。
    /// 节点树由 Main.tscn 声明；本脚本只配资源（Mesh / Material / MultiMesh）与每帧属性，
    /// 不建树、不改节点名——符合「UI 结构先落 .tscn，运行时零建树」。
    /// 数据只来自画面帧（实体位置与半径）与门面给出的地图网格。
    /// </summary>
    public partial class TG_View_World3D : Node3D
    {
        /// <summary>
        /// 世界单位到引擎单位的换算——100 世界单位 = 1 米，故 100000 千分位定点 = 1 引擎单位。
        /// </summary>
        public const float Fixed_Per_Unit = 100000.0f;

        /// <summary>
        /// 实体圆片高度（引擎单位）——只作可视厚度，不参与任何判定。
        /// </summary>
        public const float Entity_Height = 0.4f;

        /// <summary>
        /// 实体圆片池容量——与空间地图槽位上限一致。
        /// </summary>
        public const int Entity_Pool_Size = 64;

        /// <summary>
        /// 世界边长（引擎单位）。
        /// </summary>
        private float _world_size;

        /// <summary>
        /// 半边长（引擎单位）——逻辑原点是左下角，渲染以中心为原点。
        /// </summary>
        private float _half_size;

        /// <summary>
        /// 实体实例网格——一次绘制全部圆片，避免逐实体建节点。
        /// </summary>
        private MultiMesh _entity_mesh = null!;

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
        /// 进入场景树：取节点、配资源、摆相机。
        /// </summary>
        public override void _Ready()
        {
            int map_size = TG_World_Data.Get_Map_Size();
            int cell_size = TG_World_Data.Get_Cell_Size();
            _world_size = (float)map_size * (float)cell_size / Fixed_Per_Unit;
            _half_size = _world_size * 0.5f;
            _camera = GetNode<Camera3D>("World_Camera");
            _ground = GetNode<MeshInstance3D>("World_Ground");
            _entities = GetNode<MultiMeshInstance3D>("World_Entities");
            Build_Camera();
            Build_Ground();
            Build_Entities();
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
            _entity_mesh.VisibleInstanceCount = used;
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
        /// 镜头单次平移步长——世界边长的百分之五。
        /// </summary>
        /// <returns>步长（引擎单位）。</returns>
        public float Get_Pan_Step()
        {
            return _world_size * 0.05f;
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
        /// 摆摄像机——俯视全景，位置与视角均为固定值（节点已入树，可用 LookAt）。
        /// </summary>
        private void Build_Camera()
        {
            _camera.Position = new Vector3(0.0f, _world_size * 0.62f, _world_size * 0.72f);
            _camera.LookAt(new Vector3(0.0f, 0.0f, _world_size * 0.05f), Vector3.Up);
            _camera.Current = true;
        }

        /// <summary>
        /// 配地面——一张平面铺一张按格生成的棋盘纹理，不为每格建面片。
        /// </summary>
        private void Build_Ground()
        {
            byte[] grid = TG_World_Data.Get_Grid_Copy();
            int map_size = TG_World_Data.Get_Map_Size();
            ImageTexture texture = Build_Ground_Texture(grid, map_size);
            PlaneMesh mesh = new PlaneMesh();
            mesh.Size = new Vector2(_world_size, _world_size);
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoTexture = texture;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            _ground.Mesh = mesh;
            _ground.MaterialOverride = material;
            _ground.Position = new Vector3(0.0f, 0.0f, 0.0f);
        }

        /// <summary>
        /// 棋盘纹理——按显示格聚合：一个显示格覆盖 step×step 个逻辑格，
        /// 实心逻辑格过半才判为障碍。用「任一实心即障碍」会让 8% 密度的随机障碍把整图染深
        /// （64 格中至少一个实心的概率 ≈ 99.5%），画出全深画面。
        /// </summary>
        /// <param name="grid">网格字节。</param>
        /// <param name="map_size">逻辑边长（格数）。</param>
        /// <returns>纹理。</returns>
        private static ImageTexture Build_Ground_Texture(byte[] grid, int map_size)
        {
            int display = 128;
            int step = map_size / display;
            if (step < 1)
            {
                step = 1;
            }
            int half = (step * step) / 2;
            if (half < 1)
            {
                half = 1;
            }
            Image image = Image.CreateEmpty(display, display, false, Image.Format.Rgba8);
            Color open = new Color(0.78f, 0.80f, 0.74f);
            Color solid = new Color(0.20f, 0.22f, 0.26f);
            for (int dy = 0; dy < display; dy = dy + 1)
            {
                for (int dx = 0; dx < display; dx = dx + 1)
                {
                    int blocked = 0;
                    for (int sy = 0; sy < step; sy = sy + 1)
                    {
                        for (int sx = 0; sx < step; sx = sx + 1)
                        {
                            int gx = dx * step + sx;
                            int gy = dy * step + sy;
                            if (gx >= map_size || gy >= map_size)
                            {
                                continue;
                            }
                            if (grid[gy * map_size + gx] != 0)
                            {
                                blocked = blocked + 1;
                            }
                        }
                    }
                    if (blocked * 4 >= step * step)
                    {
                        image.SetPixel(dx, display - 1 - dy, solid);
                    }
                    else
                    {
                        image.SetPixel(dx, display - 1 - dy, open);
                    }
                }
            }
            return ImageTexture.CreateFromImage(image);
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
            Aabb bounds = new Aabb(new Vector3(-_half_size, -1.0f, -_half_size), new Vector3(_world_size, 4.0f, _world_size));
            _entity_mesh.CustomAabb = bounds;
            _entities.Multimesh = _entity_mesh;
        }

        /// <summary>
        /// 应用一条实体行——格式「实例号|X|Y|Z|半径」，写到指定实例下标。
        /// </summary>
        /// <param name="slot">实例下标。</param>
        /// <param name="payload">Entity 冒号后的正文。</param>
        private void Apply_Entity(int slot, string payload)
        {
            string[] parts = payload.Split('|');
            if (parts.Length < 5)
            {
                return;
            }
            long world_x = Parse_Long(parts[1]);
            long world_y = Parse_Long(parts[2]);
            long world_radius = Parse_Long(parts[4]);
            float engine_x = (float)world_x / Fixed_Per_Unit - _half_size;
            float engine_z = (float)world_y / Fixed_Per_Unit - _half_size;
            float radius = (float)world_radius / Fixed_Per_Unit;
            float shown = radius * 30.0f;
            if (shown < 5.0f)
            {
                shown = 5.0f;
            }
            Basis basis = Basis.Identity.Scaled(new Vector3(shown, 1.0f, shown));
            Vector3 origin = new Vector3(engine_x, Entity_Height * 0.5f, engine_z);
            _entity_mesh.SetInstanceTransform(slot, new Transform3D(basis, origin));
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
