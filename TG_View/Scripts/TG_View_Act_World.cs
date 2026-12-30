using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace TG_View
{
    /// <summary>
    /// 3D ACT 画面——把画面帧 #collision.group 段的世界几何画成 ImmediateMesh 线框（零资产）；
    /// 越肩镜头按 #dogs.hero 位置每帧跟随（机位参数为外观层常量 · 不决策）。
    /// 只渲染不决策：组 / 球 / 胶囊全部来自画面帧；千分位定点 ÷1000 折成米；Keel(x,y,z) → Godot(x,z,y)。
    /// </summary>
    public partial class TG_View_Act_World : Node3D
    {
        /// <summary>
        /// 千分位定点 → 引擎单位（米）的换算——Keel 坐标 ÷1000。
        /// </summary>
        private const float Fixed_Per_Unit = 1000.0f;

        /// <summary>
        /// 球线框圆的分段数。
        /// </summary>
        private const int Wire_Circle_Segments = 16;

        /// <summary>
        /// 胶囊母线条数。
        /// </summary>
        private const int Wire_Meridian_Count = 8;

        /// <summary>
        /// 越肩机位：肩胸焦点在角色位置之上的高度（引擎单位 · 米）。
        /// </summary>
        private const float Camera_Target_Height = 1.8f;

        /// <summary>
        /// 越肩机位：相机到焦点的距离（引擎单位 · 米）。
        /// </summary>
        private const float Camera_Distance = 4.8f;

        /// <summary>
        /// 越肩机位：角色右肩横向偏移（引擎单位 · 米）。
        /// </summary>
        private const float Camera_Shoulder_Offset = 0.9f;

        /// <summary>
        /// 越肩机位：初始俯仰角（弧度 · 负值让相机高于焦点俯视）。
        /// </summary>
        private const float Camera_Pitch_Default = -0.04f;

        /// <summary>
        /// 俯仰角下限（弧度）。
        /// </summary>
        private const float Camera_Pitch_Min = -0.55f;

        /// <summary>
        /// 俯仰角上限（弧度）。
        /// </summary>
        private const float Camera_Pitch_Max = 0.25f;

        /// <summary>
        /// 鼠标灵敏度：水平（弧度 / 像素）。
        /// </summary>
        private const float Mouse_Yaw_Sensitivity = 0.008f;

        /// <summary>
        /// 鼠标灵敏度：垂直（弧度 / 像素）。
        /// </summary>
        private const float Mouse_Pitch_Sensitivity = 0.004f;

        /// <summary>
        /// 地图画面段的段名。
        /// </summary>
        private const string Map_Section = "act.map";

        /// <summary>
        /// 高度渐变的满值（千分位定点 · 山高 750）。
        /// </summary>
        private const float Map_Height_Full = 750.0f;

        /// <summary>
        /// 地面低处颜色（平地）。
        /// </summary>
        private static readonly Color Map_Ground_Color = new Color(0.30f, 0.42f, 0.25f);

        /// <summary>
        /// 地面高处颜色（山顶）。
        /// </summary>
        private static readonly Color Map_Hill_Color = new Color(0.62f, 0.50f, 0.32f);

        /// <summary>
        /// 墙格颜色（外圈不可步行）。
        /// </summary>
        private static readonly Color Map_Wall_Color = new Color(0.32f, 0.32f, 0.38f);

        /// <summary>
        /// 组键 → 线框颜色（玩家冷色 · 攻击亮色 · 靶子暖色）。
        /// </summary>
        private static readonly Dictionary<string, Color> Group_Colors = new Dictionary<string, Color>(System.StringComparer.Ordinal)
        {
            { "hero", new Color(0.35f, 0.75f, 0.85f) },
            { "attack", new Color(0.95f, 0.90f, 0.60f) },
            { "target", new Color(0.90f, 0.45f, 0.30f) },
        };

        /// <summary>
        /// 未登记组键的线框颜色。
        /// </summary>
        private static readonly Color Default_Color = new Color(0.7f, 0.7f, 0.7f);

        /// <summary>
        /// 相机节点——机位在 _Ready 里摆。
        /// </summary>
        private Camera3D _camera = null!;

        /// <summary>
        /// 线框网格节点。
        /// </summary>
        private MeshInstance3D _wire = null!;

        /// <summary>
        /// ImmediateMesh 线框本体——每次刷新整面重建。
        /// </summary>
        private ImmediateMesh _mesh = null!;

        /// <summary>
        /// 地面网格节点。
        /// </summary>
        private MeshInstance3D _map_node = null!;

        /// <summary>
        /// 地面网格 ImmediateMesh 本体——按 #act.map 段重建。
        /// </summary>
        private ImmediateMesh _map_mesh = null!;

        /// <summary>
        /// 地面材质（顶点色直出 · 不受光 · 双面）——首次用到时建。
        /// </summary>
        private StandardMaterial3D? _map_material;

        /// <summary>
        /// 组键 → 线框材质（按需建，缓存复用）。
        /// </summary>
        private readonly Dictionary<string, StandardMaterial3D> _materials = new Dictionary<string, StandardMaterial3D>(System.StringComparer.Ordinal);

        /// <summary>
        /// 本次刷新建出的线段数——冒烟断言读它。
        /// </summary>
        private int _wire_segment_count;

        /// <summary>
        /// 相机水平角（弧度 · 鼠标水平移动驱动 · 进入 3D 画面时复位为 0）。
        /// </summary>
        private float _camera_yaw;

        /// <summary>
        /// 相机俯仰角（弧度 · 鼠标垂直移动驱动 · 钳在上下限内）。
        /// </summary>
        private float _camera_pitch = Camera_Pitch_Default;

        /// <summary>
        /// 角色当前世界位置（引擎坐标 · 米）——鼠标转镜头时按它重摆机位。
        /// </summary>
        private Vector3 _hero_position;

        /// <summary>
        /// 鼠标是否处于镜头捕获态（外观层自持标志，与 Input.MouseMode 同步；headless 下 MouseMode 不可写，故判定不读它）。
        /// </summary>
        private bool _mouse_captured;

        /// <summary>
        /// 一个球的世界几何（引擎单位）。
        /// </summary>
        private struct Act_Ball
        {
            /// <summary>球号（组内下标）。</summary>
            public int Index;

            /// <summary>球心（引擎坐标 · 米）。</summary>
            public Vector3 Center;

            /// <summary>半径（米）。</summary>
            public float Radius;
        }

        /// <summary>
        /// 一条胶囊关系（组内两球号）。
        /// </summary>
        private struct Act_Capsule
        {
            /// <summary>球号 A。</summary>
            public int Ball_A;

            /// <summary>球号 B。</summary>
            public int Ball_B;
        }

        /// <summary>
        /// 进入场景树：取节点、备好 ImmediateMesh、按角色原点摆越肩机位。
        /// </summary>
        public override void _Ready()
        {
            _camera = GetNode<Camera3D>("ActCamera");
            Update_Camera(Vector3.Zero);
            _wire = GetNode<MeshInstance3D>("ActWire");
            _mesh = new ImmediateMesh();
            _wire.Mesh = _mesh;
            _map_node = GetNode<MeshInstance3D>("ActMap");
            _map_mesh = new ImmediateMesh();
            _map_node.Mesh = _map_mesh;
            Visible = false;
        }

        /// <summary>
        /// 切换 3D 画面显隐（由画面帧状态段派生）——进入时复位机位并捕获鼠标，离开时释放。
        /// </summary>
        /// <param name="active">true = 显示 3D 画面。</param>
        public void Set_Active(bool active)
        {
            if (Visible == active)
            {
                return;
            }
            Visible = active;
            if (active == true)
            {
                _camera_yaw = 0.0f;
                _camera_pitch = Camera_Pitch_Default;
                Update_Camera(_hero_position);
                _mouse_captured = true;
                Input.MouseMode = Input.MouseModeEnum.Captured;
                return;
            }
            _mouse_captured = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
        /// <summary>
        /// 鼠标是否处于镜头捕获态——捕获态即 3D ACT 玩法输入态。
        /// </summary>
        /// <returns>捕获返回 true。</returns>
        public bool Is_Mouse_Captured()
        {
            return _mouse_captured;
        }
        /// <summary>
        /// 相机水平基——把相机前向与右向投影到地面（单位向量 · 世界坐标）。
        /// </summary>
        /// <param name="forward">水平前向。</param>
        /// <param name="right">水平右向。</param>
        public void Get_Camera_Ground_Axis(out Vector3 forward, out Vector3 right)
        {
            forward = -_camera.GlobalTransform.Basis.Z;
            forward.Y = 0.0f;
            forward = forward.Normalized();
            right = _camera.GlobalTransform.Basis.X;
            right.Y = 0.0f;
            right = right.Normalized();
        }
        /// <summary>
        /// 鼠标输入——捕获态下移动鼠标转镜头（yaw / pitch）；Esc 切换鼠标捕获（释放 / 恢复）。仅 3D 画面可见时生效。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _Input(InputEvent @event)
        {
            if (Visible == false)
            {
                return;
            }
            InputEventMouseMotion? motion = @event as InputEventMouseMotion;
            if (motion != null)
            {
                if (_mouse_captured == true)
                {
                    _camera_yaw = _camera_yaw - motion.Relative.X * Mouse_Yaw_Sensitivity;
                    _camera_pitch = Mathf.Clamp(_camera_pitch - motion.Relative.Y * Mouse_Pitch_Sensitivity, Camera_Pitch_Min, Camera_Pitch_Max);
                    Update_Camera(_hero_position);
                }
                return;
            }
            InputEventKey? key = @event as InputEventKey;
            if (key != null && key.Pressed == true && key.Keycode == Key.Escape)
            {
                _mouse_captured = !_mouse_captured;
                Input.MouseMode = _mouse_captured == true ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
            }
        }

        /// <summary>
        /// 本次刷新建出的线段数——0 表示线框为空。
        /// </summary>
        /// <returns>线段数。</returns>
        public int Get_Wire_Segment_Count()
        {
            return _wire_segment_count;
        }

        /// <summary>
        /// 按画面帧重画线框并跟镜头——#collision.group 组 / 球 / 胶囊全量重建 · #dogs.hero 位置定越肩机位。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        public void Refresh_World(TG_View_Frame_Reader reader)
        {
            _mesh.ClearSurfaces();
            _wire_segment_count = 0;
            _hero_position = Read_Hero_Position(reader);
            Update_Camera(_hero_position);
            Dictionary<int, List<Act_Ball>> balls_by_slot = Parse_Balls(reader);
            Dictionary<int, List<Act_Capsule>> capsules_by_slot = Parse_Capsules(reader);
            string[] group_rows = reader.Get_Rows("collision.group", "组");
            for (int i = 0; i < group_rows.Length; i = i + 1)
            {
                string[] fields = group_rows[i].Split('|');
                if (fields.Length < 2)
                {
                    continue;
                }
                int slot = 0;
                if (Try_Parse_Int(fields[0], out slot) == false)
                {
                    continue;
                }
                List<Act_Ball>? balls;
                if (balls_by_slot.TryGetValue(slot, out balls) == false || balls == null)
                {
                    continue;
                }
                _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines, Get_Material(fields[1]));
                for (int b = 0; b < balls.Count; b = b + 1)
                {
                    Append_Ball(balls[b].Center, balls[b].Radius);
                }
                List<Act_Capsule>? capsules;
                if (capsules_by_slot.TryGetValue(slot, out capsules) == true && capsules != null)
                {
                    for (int c = 0; c < capsules.Count; c = c + 1)
                    {
                        Act_Ball ball_a;
                        Act_Ball ball_b;
                        if (Try_Find_Ball(balls, capsules[c].Ball_A, out ball_a) == false)
                        {
                            continue;
                        }
                        if (Try_Find_Ball(balls, capsules[c].Ball_B, out ball_b) == false)
                        {
                            continue;
                        }
                        Append_Capsule(ball_a.Center, ball_a.Radius, ball_b.Center, ball_b.Radius);
                    }
                }
                _mesh.SurfaceEnd();
            }
            Rebuild_Map_Mesh(reader);
        }

        /// <summary>
        /// 按画面帧 #act.map 段重建地面网格——逐格两个三角（顶点高度贴地），顶点色按高度渐变（墙格另色）。
        /// 缺段即清空（非 3D ACT 态）；网格数据不合形即留空（不猜）。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        private void Rebuild_Map_Mesh(TG_View_Frame_Reader reader)
        {
            _map_mesh.ClearSurfaces();
            if (reader.Has_Section(Map_Section) == false)
            {
                return;
            }
            int size_x = reader.Get_Int(Map_Section, "尺寸X");
            int size_y = reader.Get_Int(Map_Section, "尺寸Y");
            int cell = reader.Get_Int(Map_Section, "格距");
            string[] height_rows = reader.Get_Rows(Map_Section, "高度");
            string[] wall_rows = reader.Get_Rows(Map_Section, "墙");
            if (size_x <= 0 || size_y <= 0 || cell <= 0 || height_rows.Length != size_y + 1 || wall_rows.Length != size_y)
            {
                return;
            }
            long[][] heights = new long[size_y + 1][];
            for (int row = 0; row < heights.Length; row = row + 1)
            {
                string[] fields = height_rows[row].Split('|');
                if (fields.Length != size_x + 1)
                {
                    return;
                }
                heights[row] = new long[size_x + 1];
                for (int col = 0; col < fields.Length; col = col + 1)
                {
                    long value = 0;
                    if (Try_Parse_Long(fields[col], out value) == false)
                    {
                        return;
                    }
                    heights[row][col] = value;
                }
            }
            string[][] walls = new string[size_y][];
            for (int row = 0; row < walls.Length; row = row + 1)
            {
                string[] fields = wall_rows[row].Split('|');
                if (fields.Length != size_x)
                {
                    return;
                }
                walls[row] = fields;
            }
            _map_mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles, Get_Map_Material());
            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    bool wall = walls[gy][gx] == "1";
                    long h00 = heights[gy][gx];
                    long h10 = heights[gy][gx + 1];
                    long h01 = heights[gy + 1][gx];
                    long h11 = heights[gy + 1][gx + 1];
                    Vector3 p00 = To_Engine((long)gx * cell, (long)gy * cell, h00);
                    Vector3 p10 = To_Engine((long)(gx + 1) * cell, (long)gy * cell, h10);
                    Vector3 p01 = To_Engine((long)gx * cell, (long)(gy + 1) * cell, h01);
                    Vector3 p11 = To_Engine((long)(gx + 1) * cell, (long)(gy + 1) * cell, h11);
                    Add_Map_Vertex(wall, p00, h00);
                    Add_Map_Vertex(wall, p10, h10);
                    Add_Map_Vertex(wall, p01, h01);
                    Add_Map_Vertex(wall, p10, h10);
                    Add_Map_Vertex(wall, p11, h11);
                    Add_Map_Vertex(wall, p01, h01);
                }
            }
            _map_mesh.SurfaceEnd();
        }

        /// <summary>
        /// 追一个地面网格顶点——先设顶点色（墙格另色 · 否则按高度在低高两色间插值）再落坐标。
        /// </summary>
        /// <param name="wall">是否墙格。</param>
        /// <param name="position">引擎坐标。</param>
        /// <param name="height">顶点高度（千分位定点）。</param>
        private void Add_Map_Vertex(bool wall, Vector3 position, long height)
        {
            Color color;
            if (wall == true)
            {
                color = Map_Wall_Color;
            }
            else
            {
                float t = Mathf.Clamp((float)height / Map_Height_Full, 0.0f, 1.0f);
                color = Map_Ground_Color.Lerp(Map_Hill_Color, t);
            }
            _map_mesh.SurfaceSetColor(color);
            _map_mesh.SurfaceAddVertex(position);
        }

        /// <summary>
        /// 地面材质——顶点色直出（不受光 · 双面）；首次用到时建，缓存复用。
        /// </summary>
        /// <returns>材质。</returns>
        private StandardMaterial3D Get_Map_Material()
        {
            if (_map_material != null)
            {
                return _map_material;
            }
            StandardMaterial3D material = new StandardMaterial3D();
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            material.VertexColorUseAsAlbedo = true;
            _map_material = material;
            return material;
        }

        /// <summary>
        /// 按角色位置与 yaw / pitch 摆越肩机位——相机绕肩胸焦点做球面轨道，看向焦点。
        /// </summary>
        /// <param name="hero_position">角色世界位置（引擎坐标 · 米）。</param>
        private void Update_Camera(Vector3 hero_position)
        {
            Vector3 focus = new Vector3(hero_position.X, hero_position.Y + Camera_Target_Height, hero_position.Z);
            float orbit_horizontal = Mathf.Cos(_camera_pitch) * Camera_Distance;
            float orbit_vertical = -Mathf.Sin(_camera_pitch) * Camera_Distance;
            Vector3 base_offset = new Vector3(-orbit_horizontal, orbit_vertical, Camera_Shoulder_Offset);
            _camera.Position = focus + base_offset.Rotated(Vector3.Up, _camera_yaw);
            _camera.LookAt(focus, Vector3.Up);
        }
        /// <summary>
        /// 读画面帧里的角色位置——#dogs.hero 段的 位置X / 位置Y / 位置Z（千分位定点）。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        /// <returns>角色世界位置（引擎坐标 · 米）。</returns>
        private static Vector3 Read_Hero_Position(TG_View_Frame_Reader reader)
        {
            if (reader.Has_Section("dogs.hero") == false)
            {
                return Vector3.Zero;
            }
            long x = reader.Get_Int("dogs.hero", "位置X");
            long y = reader.Get_Int("dogs.hero", "位置Y");
            long z = reader.Get_Int("dogs.hero", "位置Z");
            return To_Engine(x, y, z);
        }

        /// <summary>
        /// 解析「球」行——按组槽号归组。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        /// <returns>组槽号 → 球表。</returns>
        private static Dictionary<int, List<Act_Ball>> Parse_Balls(TG_View_Frame_Reader reader)
        {
            Dictionary<int, List<Act_Ball>> table = new Dictionary<int, List<Act_Ball>>();
            string[] rows = reader.Get_Rows("collision.group", "球");
            for (int i = 0; i < rows.Length; i = i + 1)
            {
                string[] fields = rows[i].Split('|');
                if (fields.Length < 6)
                {
                    continue;
                }
                int slot = 0;
                int index = 0;
                long x = 0;
                long y = 0;
                long z = 0;
                long radius = 0;
                if (Try_Parse_Int(fields[0], out slot) == false)
                {
                    continue;
                }
                if (Try_Parse_Int(fields[1], out index) == false)
                {
                    continue;
                }
                if (Try_Parse_Long(fields[2], out x) == false)
                {
                    continue;
                }
                if (Try_Parse_Long(fields[3], out y) == false)
                {
                    continue;
                }
                if (Try_Parse_Long(fields[4], out z) == false)
                {
                    continue;
                }
                if (Try_Parse_Long(fields[5], out radius) == false)
                {
                    continue;
                }
                Act_Ball ball = new Act_Ball();
                ball.Index = index;
                ball.Center = To_Engine(x, y, z);
                ball.Radius = radius / Fixed_Per_Unit;
                List<Act_Ball>? list;
                if (table.TryGetValue(slot, out list) == false || list == null)
                {
                    list = new List<Act_Ball>();
                    table[slot] = list;
                }
                list.Add(ball);
            }
            return table;
        }

        /// <summary>
        /// 解析「胶囊」行——按组槽号归组。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        /// <returns>组槽号 → 胶囊关系表。</returns>
        private static Dictionary<int, List<Act_Capsule>> Parse_Capsules(TG_View_Frame_Reader reader)
        {
            Dictionary<int, List<Act_Capsule>> table = new Dictionary<int, List<Act_Capsule>>();
            string[] rows = reader.Get_Rows("collision.group", "胶囊");
            for (int i = 0; i < rows.Length; i = i + 1)
            {
                string[] fields = rows[i].Split('|');
                if (fields.Length < 3)
                {
                    continue;
                }
                int slot = 0;
                int ball_a = 0;
                int ball_b = 0;
                if (Try_Parse_Int(fields[0], out slot) == false)
                {
                    continue;
                }
                if (Try_Parse_Int(fields[1], out ball_a) == false)
                {
                    continue;
                }
                if (Try_Parse_Int(fields[2], out ball_b) == false)
                {
                    continue;
                }
                Act_Capsule capsule = new Act_Capsule();
                capsule.Ball_A = ball_a;
                capsule.Ball_B = ball_b;
                List<Act_Capsule>? list;
                if (table.TryGetValue(slot, out list) == false || list == null)
                {
                    list = new List<Act_Capsule>();
                    table[slot] = list;
                }
                list.Add(capsule);
            }
            return table;
        }

        /// <summary>
        /// 按球号在组内球表里找球。
        /// </summary>
        /// <param name="balls">组内球表。</param>
        /// <param name="index">球号。</param>
        /// <param name="ball">找到的球。</param>
        /// <returns>找到返回 true。</returns>
        private static bool Try_Find_Ball(List<Act_Ball> balls, int index, out Act_Ball ball)
        {
            for (int i = 0; i < balls.Count; i = i + 1)
            {
                if (balls[i].Index == index)
                {
                    ball = balls[i];
                    return true;
                }
            }
            ball = new Act_Ball();
            return false;
        }

        /// <summary>
        /// 追加一个球的线框——三个正交圆（XY / XZ / YZ 平面）。
        /// </summary>
        /// <param name="center">球心（引擎坐标 · 米）。</param>
        /// <param name="radius">半径（米）。</param>
        private void Append_Ball(Vector3 center, float radius)
        {
            for (int i = 0; i < Wire_Circle_Segments; i = i + 1)
            {
                float angle_0 = Mathf.Tau * i / Wire_Circle_Segments;
                float angle_1 = Mathf.Tau * (i + 1) / Wire_Circle_Segments;
                Vector3 xy_0 = new Vector3(Mathf.Cos(angle_0), Mathf.Sin(angle_0), 0.0f);
                Vector3 xy_1 = new Vector3(Mathf.Cos(angle_1), Mathf.Sin(angle_1), 0.0f);
                Append_Segment(center + xy_0 * radius, center + xy_1 * radius);
                Vector3 xz_0 = new Vector3(Mathf.Cos(angle_0), 0.0f, Mathf.Sin(angle_0));
                Vector3 xz_1 = new Vector3(Mathf.Cos(angle_1), 0.0f, Mathf.Sin(angle_1));
                Append_Segment(center + xz_0 * radius, center + xz_1 * radius);
                Vector3 yz_0 = new Vector3(0.0f, Mathf.Cos(angle_0), Mathf.Sin(angle_0));
                Vector3 yz_1 = new Vector3(0.0f, Mathf.Cos(angle_1), Mathf.Sin(angle_1));
                Append_Segment(center + yz_0 * radius, center + yz_1 * radius);
            }
        }

        /// <summary>
        /// 追加胶囊的母线——两球球心连线的法平面上一圈方向各一条（球本体的线框由球行单独画）。
        /// </summary>
        /// <param name="center_a">球 A 球心。</param>
        /// <param name="radius_a">球 A 半径。</param>
        /// <param name="center_b">球 B 球心。</param>
        /// <param name="radius_b">球 B 半径。</param>
        private void Append_Capsule(Vector3 center_a, float radius_a, Vector3 center_b, float radius_b)
        {
            Vector3 axis = center_b - center_a;
            if (axis.LengthSquared() <= 0.000001f)
            {
                return;
            }
            Vector3 w = axis.Normalized();
            Vector3 helper = new Vector3(1.0f, 0.0f, 0.0f);
            if (Mathf.Abs(w.X) > 0.9f)
            {
                helper = new Vector3(0.0f, 1.0f, 0.0f);
            }
            Vector3 u = w.Cross(helper).Normalized();
            Vector3 v = w.Cross(u).Normalized();
            for (int i = 0; i < Wire_Meridian_Count; i = i + 1)
            {
                float angle = Mathf.Tau * i / Wire_Meridian_Count;
                Vector3 direction = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                Append_Segment(center_a + direction * radius_a, center_b + direction * radius_b);
            }
        }

        /// <summary>
        /// 追加一条线段——两点按 PrimitiveType.Lines 成对写入并计数。
        /// </summary>
        /// <param name="from">起点。</param>
        /// <param name="to">终点。</param>
        private void Append_Segment(Vector3 from, Vector3 to)
        {
            _mesh.SurfaceAddVertex(from);
            _mesh.SurfaceAddVertex(to);
            _wire_segment_count = _wire_segment_count + 1;
        }

        /// <summary>
        /// 取组键对应的线框材质——未登记组键出声并回落默认色。
        /// </summary>
        /// <param name="group_key">组键。</param>
        /// <returns>材质。</returns>
        private Material Get_Material(string group_key)
        {
            StandardMaterial3D? material;
            if (_materials.TryGetValue(group_key, out material) == true && material != null)
            {
                return material;
            }
            Color color;
            if (Group_Colors.TryGetValue(group_key, out color) == false)
            {
                color = Default_Color;
                GD.PushWarning("[TG][act] 未登记组键 ｜ " + group_key);
            }
            material = new StandardMaterial3D();
            material.AlbedoColor = color;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            _materials[group_key] = material;
            return material;
        }

        /// <summary>
        /// 定点世界坐标 → 引擎坐标——千分位 ÷1000 折成米；Keel(x,y,z) → Godot(x,z,y)（Keel Z 轴竖直，Godot Y 轴竖直）。
        /// </summary>
        /// <param name="x">Keel 世界 X（千分位定点）。</param>
        /// <param name="y">Keel 世界 Y（千分位定点）。</param>
        /// <param name="z">Keel 世界 Z（千分位定点）。</param>
        /// <returns>引擎坐标（米）。</returns>
        private static Vector3 To_Engine(long x, long y, long z)
        {
            return new Vector3(x / Fixed_Per_Unit, z / Fixed_Per_Unit, y / Fixed_Per_Unit);
        }

        /// <summary>
        /// 解析整数（不变文化）。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="value">解析结果。</param>
        /// <returns>成功返回 true。</returns>
        private static bool Try_Parse_Int(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// 解析长整数（不变文化）。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="value">解析结果。</param>
        /// <returns>成功返回 true。</returns>
        private static bool Try_Parse_Long(string text, out long value)
        {
            return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }
}
