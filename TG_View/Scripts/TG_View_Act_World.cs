using System.Collections.Generic;
using System.Globalization;
using Godot;
using Keel_Godot;

namespace TG_View
{
    /// <summary>
    /// 3D ACT 画面——把画面帧 #collision.group 段的世界几何画成 ImmediateMesh 线框（零资产）；
    /// 地形按 #act.map 段经 `KGV_Terrain_Surface` 画（角形图集贴图面）；越肩镜头按 #dogs.hero 位置每帧跟随（`KGV_Camera_Follow_*`）。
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
        /// 地图画面段的段名。
        /// </summary>
        private const string Map_Section = "act.map";

        /// <summary>
        /// 主光俯仰角（度）——与编辑器 K162 同值（固定方向光）。
        /// </summary>
        private const float Light_Pitch = -50.0f;

        /// <summary>
        /// 主光偏航角（度）。
        /// </summary>
        private const float Light_Yaw = -30.0f;

        /// <summary>
        /// 主光能量。
        /// </summary>
        private const float Light_Energy = 1.0f;

        /// <summary>
        /// 阴影最大距离下限（米）——小地图不因长边过短而截断阴影。
        /// </summary>
        private const float Shadow_Min_Distance = 50.0f;

        /// <summary>
        /// 阴影最大距离系数——地图长边 × 1.5。
        /// </summary>
        private const float Shadow_Distance_Factor = 1.5f;

        /// <summary>
        /// 环境光能量——贴图为匀光 albedo，环境光给中低强度。
        /// </summary>
        private const float Ambient_Energy = 0.45f;

        /// <summary>
        /// 主光色——暖白。
        /// </summary>
        private static readonly Color Light_Color = new Color(1.0f, 0.97f, 0.92f);

        /// <summary>
        /// 环境光色。
        /// </summary>
        private static readonly Color Ambient_Color = new Color(0.62f, 0.66f, 0.74f);

        /// <summary>
        /// 背景色——深蓝黑（同 Main.tscn 的 Environment 子资源）。
        /// </summary>
        private static readonly Color Background_Color = new Color(0.031373f, 0.031373f, 0.062745f);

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
        /// 地形网格节点——按 #act.map 段经 `KGV_Terrain_Surface` 重建（角形图集贴图面 · 网格以原点居中，节点偏移半图回角落原点）。
        /// </summary>
        private MeshInstance3D _map_node = null!;

        /// <summary>
        /// 主光节点——DirectionalLight3D（场景里 ActLight）。
        /// </summary>
        private DirectionalLight3D _light = null!;

        /// <summary>
        /// 环境节点——背景色 + 环境光 + tonemap（场景里 ActEnvironment）。
        /// </summary>
        private WorldEnvironment _environment = null!;

        /// <summary>
        /// 组键 → 线框材质（按需建，缓存复用）。
        /// </summary>
        private readonly Dictionary<string, StandardMaterial3D> _materials = new Dictionary<string, StandardMaterial3D>(System.StringComparer.Ordinal);

        /// <summary>
        /// 本次刷新建出的线段数——冒烟断言读它。
        /// </summary>
        private int _wire_segment_count;

        /// <summary>
        /// 越肩相机状态（偏航 / 俯仰 / 焦点高 / 距离 / 肩偏移）——进 3D 画面时复位为初值。
        /// </summary>
        private KGV_Camera_Follow_State _camera_state = KGV_Camera_Follow_State.Create_Default();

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
            _light = GetNode<DirectionalLight3D>("ActLight");
            _environment = GetNode<WorldEnvironment>("ActEnvironment");
            Build_Lighting(0.0f);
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
                _camera_state = KGV_Camera_Follow_State.Create_Default();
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
            int forward_x;
            int forward_z;
            int right_x;
            int right_z;
            KGV_Camera_Follow_Math.Get_Ground_Axis(_camera_state, out forward_x, out forward_z, out right_x, out right_z);
            forward = new Vector3(forward_x / 1000.0f, 0.0f, forward_z / 1000.0f);
            right = new Vector3(right_x / 1000.0f, 0.0f, right_z / 1000.0f);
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
                    KGV_Camera_Follow_Math.Rotate(ref _camera_state, (int)motion.Relative.X, (int)motion.Relative.Y);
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
        /// 按画面帧 #act.map 段重建地形——经 `KGV_Terrain_Surface`（角形图集贴图面 · 网格以原点居中，节点偏移半图回角落原点）。
        /// 缺段即清空（非 3D ACT 态）；数据不合形即留空（不猜）。
        /// </summary>
        /// <param name="reader">画面帧解析器。</param>
        private void Rebuild_Map_Mesh(TG_View_Frame_Reader reader)
        {
            TG_Map_View? map_view = TG_Map_View.Parse(reader, Map_Section);
            if (map_view == null)
            {
                _map_node.Mesh = null;
                return;
            }
            int quad_count = 0;
            _map_node.Mesh = KGV_Terrain_Surface.Build_Mesh(map_view, Fixed_Per_Unit, 1.0f, out quad_count);
            float cell = (float)map_view.Cell_Size / Fixed_Per_Unit;
            _map_node.Position = new Vector3(map_view.Size_X * cell * 0.5f, 0.0f, map_view.Size_Y * cell * 0.5f);
            float longest = Mathf.Max(map_view.Size_X, map_view.Size_Y) * cell;
            Build_Lighting(longest);
        }

        /// <summary>
        /// 配全局光照——主光（固定方向 · 开阴影）与环境（背景色 + 环境光 + tonemap）——同编辑器 K162 口径；
        /// 阴影最大距离 = max(地图长边 × 1.5, 50 米)。地形材质受光（`KGV_Terrain_Surface` 逐像素），无光即黑。
        /// </summary>
        /// <param name="longest">地图长边（米）——0 即未装载地图（按阴影下限）。</param>
        private void Build_Lighting(float longest)
        {
            _light.RotationDegrees = new Vector3(Light_Pitch, Light_Yaw, 0.0f);
            _light.LightColor = Light_Color;
            _light.LightEnergy = Light_Energy;
            _light.ShadowEnabled = true;
            float shadow_distance = longest * Shadow_Distance_Factor;
            if (shadow_distance < Shadow_Min_Distance)
            {
                shadow_distance = Shadow_Min_Distance;
            }
            _light.DirectionalShadowMaxDistance = shadow_distance;
            Godot.Environment environment = new Godot.Environment();
            environment.BackgroundMode = Godot.Environment.BGMode.Color;
            environment.BackgroundColor = Background_Color;
            environment.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            environment.AmbientLightColor = Ambient_Color;
            environment.AmbientLightEnergy = Ambient_Energy;
            environment.TonemapMode = Godot.Environment.ToneMapper.Filmic;
            _environment.Environment = environment;
        }

        /// <summary>
        /// 按角色位置摆越肩机位——经 `KGV_Camera_Follow_View.Apply_Pose`（状态 + 目标 Keel 坐标 → Camera3D）。
        /// </summary>
        /// <param name="hero_position">角色世界位置（引擎坐标 · 米）。</param>
        private void Update_Camera(Vector3 hero_position)
        {
            int target_x = Mathf.RoundToInt(hero_position.X * 1000.0f);
            int target_y = Mathf.RoundToInt(hero_position.Z * 1000.0f);
            int target_z = Mathf.RoundToInt(hero_position.Y * 1000.0f);
            KGV_Camera_Follow_View.Apply_Pose(_camera, _camera_state, target_x, target_y, target_z);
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
