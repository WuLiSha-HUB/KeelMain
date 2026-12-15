using System;
using System.Collections.Generic;
using Godot;
using Keel_Editor_Core;
using Keel_Godot;
using Keel_Main;
using Type_Row = Keel_Editor_Core.ED_Edit_Model.Type_Row;
using Asset_Row = Keel_Editor_Core.ED_Edit_Model.Asset_Row;
using Instance_Row = Keel_Editor_Core.ED_Edit_Model.Instance_Row;

namespace Keel_Editor
{
    /// <summary>
    /// 编辑器视口——3D 世界容器：相机 + 地形网格（K60），装饰物与 debug 层后续挂此处。
    /// 节点树由 Main.tscn 声明；本脚本只配资源（Mesh / Material / Texture）与静态摆放，
    /// 运行时零建树、不改节点名。地形数据一律经 <see cref="ED_Workspace"/> 的 <see cref="I_Map"/>
    /// 单点取值，不自行解析文件格式（格式归 Runtime，见 docs/editor.md §四）。
    /// </summary>
    public partial class EDG_World : Node3D
    {
        /// <summary>
        /// 世界单位到引擎单位的换算——100 世界单位 = 1 米，故 100000 千分位定点 = 1 引擎单位（与 TG 侧同口径）。
        /// </summary>
        public const float Fixed_Per_Unit = 100000.0f;

        /// <summary>
        /// 高度的可视放大系数——把地形起伏放大 2 倍便于肉眼验收（格距 1 米 · 峰高 2 米 → 可视 4 米）。
        /// 只影响呈现，不参与任何判定。
        /// </summary>
        public const float Height_Visual_Scale = 2.0f;

        /// <summary>
        /// 地面网格的显示分辨率（长边格数）——地形色与高度按显示格聚合，不为每逻辑格建面片（与 TG 侧同口径）。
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
        /// 视口相机。
        /// </summary>
        private Camera3D _camera = null!;

        /// <summary>
        /// 地形网格节点。
        /// </summary>
        private MeshInstance3D _ground = null!;
        /// <summary>
        /// 装饰物实例网格节点——一个 MultiMesh 承载全部占位柱，靠 transform 表达位置、朝向与尺寸。
        /// </summary>
        private MultiMeshInstance3D _decos = null!;
        /// <summary>
        /// 已提交给节点的装饰物网格——高亮改动直接写它的实例颜色。
        /// </summary>
        private MultiMesh? _deco_mesh;
        /// <summary>
        /// 阻挡格对照层节点——MultiMesh 承载全部阻挡格薄片。
        /// </summary>
        private MultiMeshInstance3D _blocks = null!;
        /// <summary>
        /// 半径圆柱对照层节点。
        /// </summary>
        private MultiMeshInstance3D _radii = null!;
        /// <summary>
        /// 高度线框对照层节点。
        /// </summary>
        private MultiMeshInstance3D _heights = null!;
        /// <summary>
        /// 点击盒方柱线框层节点——形状为方柱（`pick_shape=false`）的实例。
        /// </summary>
        private MultiMeshInstance3D _picks_box = null!;
        /// <summary>
        /// 点击盒圆柱线框层节点——形状为圆柱（`pick_shape=true`）的实例。
        /// </summary>
        private MultiMeshInstance3D _picks_cylinder = null!;
        /// <summary>
        /// 阻挡格已提交实例数——冒烟据此区分「层关」与「层开但零实例」。
        /// </summary>
        private int _block_placed;
        /// <summary>
        /// 半径圆盘已提交实例数。
        /// </summary>
        private int _radius_placed;
        /// <summary>
        /// 高度立柱已提交实例数。
        /// </summary>
        private int _height_placed;
        /// <summary>
        /// 点击盒方柱线框已提交实例数。
        /// </summary>
        private int _pick_box_placed;
        /// <summary>
        /// 点击盒圆柱线框已提交实例数。
        /// </summary>
        private int _pick_cylinder_placed;
        /// <summary>
        /// 阻挡层当前可见态。
        /// </summary>
        private bool _blocks_on;
        /// <summary>
        /// 半径层当前可见态。
        /// </summary>
        private bool _radii_on;
        /// <summary>
        /// 高度层当前可见态。
        /// </summary>
        private bool _heights_on;
        /// <summary>
        /// 点击盒层当前可见态（方柱与圆柱两节点同开同关）。
        /// </summary>
        private bool _picks_on;
        /// <summary>
        /// 每个实例槽位的类型号——高亮按类型号筛选。
        /// </summary>
        private int[] _deco_type_ids = Array.Empty<int>();
        /// <summary>
        /// 每个实例槽位的原始颜色——取消高亮时复原。
        /// </summary>
        private Color[] _deco_colors = Array.Empty<Color>();
        /// <summary>
        /// 实际渲染的实例数——高亮遍历上界。
        /// </summary>
        private int _deco_placed;
        /// <summary>
        /// 当前高亮类型号（0 = 无高亮）。
        /// </summary>
        private int _highlight_type;
        /// <summary>
        /// 每个渲染槽对应的模型实例序号——渲染会跳过尺寸非法的实例，槽序与实例序号因此必须分开记账。
        /// </summary>
        private int[] _slot_instance = Array.Empty<int>();
        /// <summary>
        /// 实例点击盒表——与 debug 点击盒线框同源同参（`pick_shape` / `pick_radius` / `pick_height`）；
        /// `Unit_Id` 段装「模型实例序号 + 1」，0 留给未命中（与 `KGV_Pick_Query` 的哨兵一致）。
        /// </summary>
        private KGV_Pick_Box[] _pick_boxes = Array.Empty<KGV_Pick_Box>();
        /// <summary>
        /// 实例点击盒有效条数——`_pick_boxes` 的遍历上界。
        /// </summary>
        private int _pick_box_count;
        /// <summary>
        /// 模型实例序号 → 是否圆柱形状（true = 圆柱网格，false = 方柱网格）——预选黄框选形用。
        /// </summary>
        private bool[] _pick_cylinder_of_instance = Array.Empty<bool>();
        /// <summary>
        /// 模型实例序号 → 该实例点击盒的实例变换——预选黄框覆盖层按它摆位。
        /// </summary>
        private Transform3D[] _pick_transform_of_instance = Array.Empty<Transform3D>();
        /// <summary>
        /// 预选（hover）黄框覆盖节点——悬停实例的点击盒线框叠画一层，材质色插值即红→黄→红渐变。
        /// </summary>
        private MeshInstance3D _pick_hover = null!;
        /// <summary>
        /// 预选黄框的方柱线框网格（黄色材质）。
        /// </summary>
        private ArrayMesh _hover_box_mesh = null!;
        /// <summary>
        /// 预选黄框的圆柱线框网格（黄色材质）。
        /// </summary>
        private ArrayMesh _hover_cylinder_mesh = null!;
        /// <summary>
        /// 当前预选（hover）实例的模型序号（-1 = 无）。
        /// </summary>
        private int _hover_instance = -1;
        /// <summary>
        /// hover 渐变计时——累计秒数，跑满一个循环（红→黄→红）归零。
        /// </summary>
        private double _hover_blink_time;
        /// <summary>
        /// hover 黄框覆盖层的材质——红↔黄渐变即改它的反照率色。
        /// </summary>
        private StandardMaterial3D? _hover_material;
        /// <summary>
        /// hover 渐变半周期（秒）——红→黄 0.25 s，一个循环 0.5 s。
        /// </summary>
        public const double Hover_Blink_Period = 0.25;
        /// <summary>
        /// 当前选中实例的模型序号（-1 = 无选中）——选中色优先于类型高亮。
        /// </summary>
        private int _selected_instance = -1;
        /// <summary>
        /// 左键是否按下中——松手时按位移量区分点击与拖拽。
        /// </summary>
        private bool _left_down;
        /// <summary>
        /// 左键按下时的屏幕位置——点击的格取按下点，拖拽的格取松手点。
        /// </summary>
        private Vector2 _left_down_position;
        /// <summary>
        /// 点击与拖拽的分界（像素）——位移小于它即点击。
        /// </summary>
        public float Left_Drag_Threshold = 4.0f;
        /// <summary>
        /// 格点击事件——参数为格坐标；有选中实例时控制器据此决定放置还是选中。
        /// </summary>
        public event Action<int, int>? Cell_Clicked;
        /// <summary>
        /// 格拖拽结束事件——参数为松手处的格坐标。
        /// </summary>
        public event Action<int, int>? Cell_Drag_End;
        /// <summary>
        /// 实例点击事件——左键点击命中点击盒时发出，参数为模型实例序号（命中即不再发 <see cref="Cell_Clicked"/>）。
        /// </summary>
        public event Action<int>? Instance_Clicked;
        /// <summary>
        /// 地图契约——拾取读数与高度采样都从这里取，不缓存副本。
        /// </summary>
        private I_Map? _map;

        /// <summary>
        /// 进入场景树：取节点引用，不建树、不配数据（数据要等工作区装载）。
        /// </summary>
        public override void _Ready()
        {
            _camera = GetNode<Camera3D>("EDG_World_Camera");
            _ground = GetNode<MeshInstance3D>("EDG_World_Ground");
            _decos = GetNode<MultiMeshInstance3D>("EDG_World_Decos");
            _blocks = GetNode<MultiMeshInstance3D>("EDG_World_Blocks");
            _radii = GetNode<MultiMeshInstance3D>("EDG_World_Radii");
            _heights = GetNode<MultiMeshInstance3D>("EDG_World_Heights");
            _picks_box = GetNode<MultiMeshInstance3D>("EDG_World_Picks_Box");
            _picks_cylinder = GetNode<MultiMeshInstance3D>("EDG_World_Picks_Cylinder");
            _pick_hover = GetNode<MeshInstance3D>("EDG_World_Pick_Hover");
        }

        /// <summary>
        /// 按已装载的地图配置世界——在工作区装载之后调用；地图为空时出声并保持空视口。
        /// </summary>
        /// <param name="workspace">编辑器工作区。</param>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        public void Configure(ED_Workspace workspace, ED_Edit_Model model)
        {
            if (workspace == null)
            {
                GD.PushWarning("视口未配置 ｜ 工作区为空");
                return;
            }
            if (model == null)
            {
                GD.PushWarning("视口未配置 ｜ 编辑模型为空");
                return;
            }
            I_Map map = workspace.Runtime.Map;
            if (map.Size_X <= 0 || map.Size_Y <= 0)
            {
                GD.PushWarning("视口未配置 ｜ 地图为空 ｜ " + workspace.Last_Error);
                return;
            }
            _map = map;
            _world_x = (float)map.Size_X * (float)map.Cell_Size / Fixed_Per_Unit;
            _world_y = (float)map.Size_Y * (float)map.Cell_Size / Fixed_Per_Unit;
            _half_x = _world_x * 0.5f;
            _half_y = _world_y * 0.5f;
            Build_Camera();
            Build_Ground(map);
            Build_Decos(model);
            Build_Debug(model);
            GD.Print("视口已配置 ｜ 格 " + map.Size_X + "×" + map.Size_Y
                + " ｜ 世界 " + _world_x.ToString("0.###") + "×" + _world_y.ToString("0.###"));
            Print_Height_Range(map);
        }
        /// <summary>
        /// 打印顶点高度极值与其可视高差——视口自证：证明高度位移有数据来源，并把幅度按同口径量化。
        /// </summary>
        /// <param name="map">地图契约。</param>
        private static void Print_Height_Range(I_Map map)
        {
            int min = int.MaxValue;
            int max = int.MinValue;
            for (int vy = 0; vy <= map.Size_Y; vy = vy + 1)
            {
                for (int vx = 0; vx <= map.Size_X; vx = vx + 1)
                {
                    int value = map.Get_Vertex_Height(vx, vy);
                    if (value < min)
                    {
                        min = value;
                    }
                    if (value > max)
                    {
                        max = value;
                    }
                }
            }
            if (min > max)
            {
                GD.Print("视口地形 ｜ 无顶点数据");
                return;
            }
            float shown = (float)(max - min) / Fixed_Per_Unit * Height_Visual_Scale;
            GD.Print("视口地形 ｜ 顶点高度 " + min + ".." + max + " ｜ 可视高差 " + shown.ToString("0.####") + " 引擎单位");
        }
        /// <summary>
        /// 是否处于中键拖拽中。
        /// </summary>
        private bool _dragging;
        /// <summary>
        /// 键盘平移速度——每秒移动的世界长边比例。
        /// </summary>
        public const float Pan_Speed = 0.4f;
        /// <summary>
        /// 滚轮单格缩放步长——世界长边比例。
        /// </summary>
        public const float Zoom_Step = 0.06f;
        /// <summary>
        /// 每帧推进键盘平移（WASD 直判物理键码，不走 action：未定义的 action 静默恒 false，headless 验不到）
        /// 与 hover 预选闪烁计时。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            bool left = Input.IsPhysicalKeyPressed(Key.A);
            bool right = Input.IsPhysicalKeyPressed(Key.D);
            bool forward = Input.IsPhysicalKeyPressed(Key.W);
            bool backward = Input.IsPhysicalKeyPressed(Key.S);
            Pan_By_Keys(left, right, forward, backward, (float)delta);
            Update_Hover_Blink(delta);
        }
        /// <summary>
        /// 按四个方向键的按下态施加平移——WASD 的位移规则单点，真机（读实体键态）与冒烟（直接给态）走同一条出口。
        /// </summary>
        /// <param name="left">左键按下。</param>
        /// <param name="right">右键按下。</param>
        /// <param name="forward">前进键按下。</param>
        /// <param name="backward">后退键按下。</param>
        /// <param name="delta">帧间隔（秒）。</param>
        public void Pan_By_Keys(bool left, bool right, bool forward, bool backward, float delta)
        {
            float step = Get_Pan_Step() * delta;
            float horizontal = 0.0f;
            float vertical = 0.0f;
            if (right == true)
            {
                horizontal = horizontal + step;
            }
            if (left == true)
            {
                horizontal = horizontal - step;
            }
            if (forward == true)
            {
                vertical = vertical + step;
            }
            if (backward == true)
            {
                vertical = vertical - step;
            }
            if (horizontal == 0.0f && vertical == 0.0f)
            {
                return;
            }
            Pan(horizontal, vertical);
        }
        /// <summary>
        /// 视口输入——中键按下 / 松开切拖拽态，拖拽中按相对位移平移，滚轮推拉相机。
        /// 面板等 Control 在自身矩形内先吃事件，因此在面板上拖拽不会误移镜头。
        /// </summary>
        /// <param name="event">输入事件。</param>
        public override void _UnhandledInput(InputEvent @event)
        {
            InputEventMouseButton? button = @event as InputEventMouseButton;
            if (button != null)
            {
                if (button.ButtonIndex == MouseButton.Middle)
                {
                    if (button.Pressed == true)
                    {
                        Begin_Drag();
                        return;
                    }
                    End_Drag();
                    return;
                }
                if (button.ButtonIndex == MouseButton.Left)
                {
                    Handle_Left_Button(button);
                    return;
                }
                if (button.Pressed == false)
                {
                    return;
                }
                if (button.ButtonIndex == MouseButton.WheelUp)
                {
                    Zoom(Get_Zoom_Step());
                    return;
                }
                if (button.ButtonIndex == MouseButton.WheelDown)
                {
                    Zoom(-Get_Zoom_Step());
                }
                return;
            }
            InputEventMouseMotion? motion = @event as InputEventMouseMotion;
            if (motion == null)
            {
                return;
            }
            if (_dragging == true)
            {
                Drag(motion.Relative);
                return;
            }
            Set_Hover_Instance(Pick_Instance_At(motion.Position));
        }
        /// <summary>
        /// 平移镜头——沿相机本地轴：right 为正右、up 为正屏幕上，与俯角无关。
        /// </summary>
        /// <param name="right">本地 X 方向位移（引擎单位）。</param>
        /// <param name="up">本地 Y 方向位移（引擎单位）。</param>
        public void Pan(float right, float up)
        {
            Basis basis = _camera.GlobalTransform.Basis;
            Vector3 delta = basis.X * right + basis.Y * up;
            _camera.Position = _camera.Position + delta;
        }
        /// <summary>
        /// 推拉镜头——沿相机前向移动；正数朝视线方向拉近，负数拉远；高度受限不出界。
        /// </summary>
        /// <param name="amount">位移（引擎单位）。</param>
        public void Zoom(float amount)
        {
            Vector3 forward = -_camera.GlobalTransform.Basis.Z;
            _camera.Position = _camera.Position + forward * amount;
            Clamp_Camera();
        }
        /// <summary>
        /// 进入中键拖拽态。
        /// </summary>
        public void Begin_Drag()
        {
            _dragging = true;
        }
        /// <summary>
        /// 退出中键拖拽态。
        /// </summary>
        public void End_Drag()
        {
            _dragging = false;
        }
        /// <summary>
        /// 拖拽平移——按鼠标相对位移平移，换算系数随相机高度变化（高处拖一格走得更远）。
        /// </summary>
        /// <param name="relative">鼠标相对位移（像素）。</param>
        public void Drag(Vector2 relative)
        {
            float scale = _camera.Position.Y / 500.0f;
            Pan(-relative.X * scale, relative.Y * scale);
        }
        /// <summary>
        /// 相机当前世界位置——冒烟断言与后续拾取射线用（判据要能读数）。
        /// </summary>
        /// <returns>相机位置。</returns>
        public Vector3 Get_Camera_Position()
        {
            return _camera.Position;
        }
        /// <summary>
        /// 键盘平移的每秒步长——世界长边乘 <see cref="Pan_Speed"/>。
        /// </summary>
        /// <returns>步长（引擎单位）。</returns>
        public float Get_Pan_Step()
        {
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            return longest * Pan_Speed;
        }
        /// <summary>
        /// 滚轮单格缩放步长——世界长边乘 <see cref="Zoom_Step"/>。
        /// </summary>
        /// <returns>步长（引擎单位）。</returns>
        public float Get_Zoom_Step()
        {
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            return longest * Zoom_Step;
        }
        /// <summary>
        /// 相机高度钳制——缩放到极致时不出垂直范围，避免穿地或飞到天外。
        /// </summary>
        private void Clamp_Camera()
        {
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            float min_height = longest * 0.05f;
            float max_height = longest * 1.5f;
            Vector3 position = _camera.Position;
            if (position.Y < min_height)
            {
                position.Y = min_height;
            }
            if (position.Y > max_height)
            {
                position.Y = max_height;
            }
            _camera.Position = position;
        }
        /// <summary>
        /// 屏幕点拾取——相机射线与地形高度场求交，返回格坐标与 `I_Map` 直读的四项读数。
        /// 求交走粗步进 + 八次二分：粗步进保证不漏地形，二分把命中点收敛到亚格精度。
        /// </summary>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <returns>拾取读数；未命中返回 <see cref="EDG_Pick_Result.Miss"/>。</returns>
        public EDG_Pick_Result Pick_From_Screen(Vector2 screen_position)
        {
            if (_map == null)
            {
                return EDG_Pick_Result.Miss;
            }
            Vector3 origin = _camera.ProjectRayOrigin(screen_position);
            Vector3 direction = _camera.ProjectRayNormal(screen_position);
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
            float max_distance = longest * 4.0f;
            int steps = 512;
            float step = max_distance / (float)steps;
            float previous = 0.0f;
            for (int i = 0; i < steps; i = i + 1)
            {
                float distance = step * (float)i;
                Vector3 point = origin + direction * distance;
                if (point.Y <= Get_Visual_Height(point.X, point.Z))
                {
                    return Refine_Pick(previous, distance, origin, direction);
                }
                previous = distance;
            }
            return EDG_Pick_Result.Miss;
        }
        /// <summary>
        /// 把命中区间二分收紧后组装读数——四项读数一律 `I_Map` 直读，不做推测。
        /// </summary>
        /// <param name="low">已知在地面之上的距离。</param>
        /// <param name="high">已知在地面之下的距离。</param>
        /// <param name="origin">射线起点。</param>
        /// <param name="direction">射线方向（单位向量）。</param>
        /// <returns>拾取读数。</returns>
        private EDG_Pick_Result Refine_Pick(float low, float high, Vector3 origin, Vector3 direction)
        {
            float left = low;
            float right = high;
            for (int i = 0; i < 8; i = i + 1)
            {
                float middle = (left + right) * 0.5f;
                Vector3 point = origin + direction * middle;
                if (point.Y <= Get_Visual_Height(point.X, point.Z))
                {
                    right = middle;
                    continue;
                }
                left = middle;
            }
            Vector3 hit = origin + direction * right;
            if (_map == null)
            {
                return EDG_Pick_Result.Miss;
            }
            float cell = (float)_map.Cell_Size / Fixed_Per_Unit;
            int gx = Floor_To_Int((hit.X + _half_x) / cell);
            int gy = Floor_To_Int((hit.Z + _half_y) / cell);
            if (_map.Is_In_Grid(gx, gy) == false)
            {
                return EDG_Pick_Result.Miss;
            }
            return new EDG_Pick_Result(gx, gy, _map.Get_Terrain(gx, gy), _map.Is_Solid(gx, gy), _map.Get_Vertex_Height(gx, gy), hit);
        }
        /// <summary>
        /// 世界坐标处的地面可视高度——格点高度双线性插值后乘可视放大系数（与地形网格同一口径）。
        /// </summary>
        /// <param name="world_position_x">世界 X（引擎单位）。</param>
        /// <param name="world_position_z">世界 Z（引擎单位）。</param>
        /// <returns>地面高度（引擎单位）。</returns>
        public float Get_Visual_Height(float world_position_x, float world_position_z)
        {
            if (_map == null)
            {
                return 0.0f;
            }
            float cell = (float)_map.Cell_Size / Fixed_Per_Unit;
            float fx = (world_position_x + _half_x) / cell;
            float fy = (world_position_z + _half_y) / cell;
            int x0 = Floor_To_Int(fx);
            int y0 = Floor_To_Int(fy);
            float tx = fx - (float)x0;
            float ty = fy - (float)y0;
            int sample_x0 = Clamp_Vertex(x0, _map.Size_X);
            int sample_y0 = Clamp_Vertex(y0, _map.Size_Y);
            int sample_x1 = Clamp_Vertex(x0 + 1, _map.Size_X);
            int sample_y1 = Clamp_Vertex(y0 + 1, _map.Size_Y);
            float h00 = (float)_map.Get_Vertex_Height(sample_x0, sample_y0);
            float h10 = (float)_map.Get_Vertex_Height(sample_x1, sample_y0);
            float h01 = (float)_map.Get_Vertex_Height(sample_x0, sample_y1);
            float h11 = (float)_map.Get_Vertex_Height(sample_x1, sample_y1);
            float top = h00 + (h10 - h00) * tx;
            float bottom = h01 + (h11 - h01) * tx;
            float height = top + (bottom - top) * ty;
            return height / Fixed_Per_Unit * Height_Visual_Scale;
        }
        /// <summary>
        /// 格中心的世界坐标——拾取往返断言与后续拾取联动共用。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>世界坐标（引擎单位，Y 取该格点可视高度）。</returns>
        public Vector3 Get_World_Of_Cell(int grid_x, int grid_y)
        {
            if (_map == null)
            {
                return Vector3.Zero;
            }
            float cell = (float)_map.Cell_Size / Fixed_Per_Unit;
            float world_x = ((float)grid_x + 0.5f) * cell - _half_x;
            float world_z = ((float)grid_y + 0.5f) * cell - _half_y;
            float world_y = Get_Visual_Height(world_x, world_z);
            return new Vector3(world_x, world_y, world_z);
        }
        /// <summary>
        /// 世界坐标投到屏幕——冒烟用来构造「点这个格子」的输入。
        /// </summary>
        /// <param name="world_position">世界坐标。</param>
        /// <returns>屏幕坐标（像素）。</returns>
        public Vector2 Get_Screen_Position(Vector3 world_position)
        {
            return _camera.UnprojectPosition(world_position);
        }
        /// <summary>
        /// 向下取整——负坐标也按数轴方向取整（拾取落在地图外时坐标可为负）。
        /// </summary>
        /// <param name="value">数值。</param>
        /// <returns>取整结果。</returns>
        private static int Floor_To_Int(float value)
        {
            return (int)Math.Floor(value);
        }
        /// <summary>
        /// 顶点下标钳制——采样越界时贴边取值，避免把地图外当成平地。
        /// </summary>
        /// <param name="value">下标。</param>
        /// <param name="max">上界（含）。</param>
        /// <returns>钳制后的下标。</returns>
        private static int Clamp_Vertex(int value, int max)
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
        /// 摆摄像机——RTS 斜视角，位置与朝向按世界长边取固定比例（节点已入树，可用 LookAt）。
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
        /// <param name="map">地图契约。</param>
        private void Build_Ground(I_Map map)
        {
            int size_x = map.Size_X;
            int size_y = map.Size_Y;
            int display_x = Ground_Display_Size;
            int display_y = Ground_Display_Size * size_y / size_x;
            if (display_y < 1)
            {
                display_y = 1;
            }
            ArrayMesh mesh = Build_Ground_Mesh(map, size_x, size_y, display_x, display_y);
            ImageTexture texture = Build_Ground_Texture(map, size_x, size_y, display_x, display_y);
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoTexture = texture;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            _ground.Mesh = mesh;
            _ground.MaterialOverride = material;
            _ground.Position = new Vector3(0.0f, 0.0f, 0.0f);
        }
        /// <summary>
        /// 配装饰物实例网格——一个 MultiMesh 承载全部占位柱（口径 → docs/asset-spec.md §五 deco 行：圆柱 · 半透明 · tint 配色）。
        /// 资产路径非空即「有资产意图」——本期无真实资产，走占位并按键汇总出声；空路径是无资产常态，不出声。
        /// 判据：渲染数 == 实例数，缺失键逐条出声——只判数量会让「全是占位」被当成正常通过。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Decos(ED_Edit_Model model)
        {
            int count = model.Instance_Count;
            Dictionary<string, int> missing_counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, string> missing_paths = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                string asset_key = Get_Asset_Key_Of(model, probe.Type_Id);
                string asset_path = Get_Asset_Path_Of(model, probe.Type_Id);
                if (asset_key.Length == 0 || asset_path.Length == 0)
                {
                    continue;
                }
                if (missing_paths.ContainsKey(asset_key) == true)
                {
                    missing_counts[asset_key] = missing_counts[asset_key] + 1;
                    continue;
                }
                missing_paths[asset_key] = asset_path;
                missing_counts[asset_key] = 1;
            }
            MultiMesh mesh = new MultiMesh();
            mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            mesh.UseColors = true;
            mesh.InstanceCount = count;
            mesh.Mesh = EDG_Placeholder.Build_Deco_Mesh();
            mesh.CustomAabb = Build_Bounds();
            _deco_type_ids = new int[count];
            _deco_colors = new Color[count];
            _slot_instance = new int[count];
            int placed = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                long radius = Get_Type_Long(model, probe.Type_Id, "radius");
                long height = Get_Type_Long(model, probe.Type_Id, "height");
                int tint = (int)Get_Type_Long(model, probe.Type_Id, "tint");
                float engine_radius = (float)radius / Fixed_Per_Unit;
                float engine_height = (float)height / Fixed_Per_Unit;
                if (engine_radius <= 0.0f || engine_height <= 0.0f)
                {
                    GD.PushWarning("装饰物尺寸非法 ｜ 实例 " + i + " ｜ 类型号 " + probe.Type_Id
                        + " ｜ radius=" + radius + " ｜ height=" + height);
                    continue;
                }
                float scale = (float)probe.Scale / 1000.0f;
                float center_x = (float)probe.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)probe.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)probe.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity;
                basis = basis.Rotated(Vector3.Up, (float)probe.Yaw / 1000.0f);
                basis = basis.Scaled(new Vector3(engine_radius * scale, engine_height * scale, engine_radius * scale));
                Vector3 origin = new Vector3(center_x, ground_y + engine_height * scale * 0.5f, center_z);
                Color color = EDG_Placeholder.Deco_Color(tint);
                mesh.SetInstanceTransform(placed, new Transform3D(basis, origin));
                mesh.SetInstanceColor(placed, color);
                _deco_type_ids[placed] = probe.Type_Id;
                _deco_colors[placed] = color;
                _slot_instance[placed] = i;
                placed = placed + 1;
            }
            mesh.VisibleInstanceCount = placed;
            _deco_mesh = mesh;
            _deco_placed = placed;
            _decos.Multimesh = mesh;
            Apply_Deco_Colors();
            GD.Print("装饰物渲染 ｜ 实例 " + placed + "/" + count + " ｜ 全占位 ｜ 缺失键 " + missing_counts.Count);
            foreach (KeyValuePair<string, int> pair in missing_counts)
            {
                GD.PushWarning("缺失资产 ｜ " + pair.Key + " ｜ " + missing_paths[pair.Key] + " ｜ 实例 " + pair.Value);
                EDG_Log.Add(EDG_Log.Level_Warn, "缺失资产 ｜ " + pair.Key + " ｜ " + missing_paths[pair.Key] + " ｜ 实例 " + pair.Value);
            }
        }
        /// <summary>
        /// 构建三层 debug 对照几何——按地图碰撞位图与类型参数装配，默认全部隐藏。
        /// 事实来源口径 → docs/asset-spec.md §八；E1 的半径取类型参数（声明对照，非碰撞验证）。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Debug(ED_Edit_Model model)
        {
            Build_Blocks();
            Build_Radius_Layer(model);
            Build_Height_Layer(model);
            Build_Pick_Layer(model);
            _blocks_on = false;
            _radii_on = false;
            _heights_on = false;
            _picks_on = false;
            _blocks.Visible = false;
            _radii.Visible = false;
            _heights.Visible = false;
            _picks_box.Visible = false;
            _picks_cylinder.Visible = false;
            GD.Print("debug 对照层 ｜ 阻挡 " + _block_placed + " ｜ 半径 " + _radius_placed + " ｜ 高度 " + _height_placed
                + " ｜ 点击盒 方柱 " + _pick_box_placed + " 圆柱 " + _pick_cylinder_placed
                + " ｜ 默认隐藏 ｜ 半径取类型参数（声明对照，非碰撞验证）");
        }
        /// <summary>
        /// 阻挡格层——事实来源 = 地图碰撞位图；每格一张贴地薄片，格宽按 <see cref="I_Map.Cell_Size"/> 换算。
        /// </summary>
        private void Build_Blocks()
        {
            MultiMesh mesh = new MultiMesh();
            mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            mesh.Mesh = EDG_Debug_Shapes.Build_Block_Mesh();
            mesh.CustomAabb = Build_Bounds();
            I_Map? map = _map;
            if (map == null)
            {
                mesh.InstanceCount = 0;
                _blocks.Multimesh = mesh;
                _block_placed = 0;
                return;
            }
            int total = 0;
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (map.Is_Solid(gx, gy) == true)
                    {
                        total = total + 1;
                    }
                }
            }
            mesh.InstanceCount = total;
            float cell = (float)map.Cell_Size / Fixed_Per_Unit;
            int placed = 0;
            for (int gy = 0; gy < map.Size_Y; gy = gy + 1)
            {
                for (int gx = 0; gx < map.Size_X; gx = gx + 1)
                {
                    if (map.Is_Solid(gx, gy) == false)
                    {
                        continue;
                    }
                    Vector3 center = Get_World_Of_Cell(gx, gy);
                    Basis basis = Basis.Identity.Scaled(new Vector3(cell, 1.0f, cell));
                    Vector3 origin = new Vector3(center.X, center.Y + EDG_Debug_Shapes.Block_Lift, center.Z);
                    mesh.SetInstanceTransform(placed, new Transform3D(basis, origin));
                    placed = placed + 1;
                }
            }
            mesh.VisibleInstanceCount = placed;
            _blocks.Multimesh = mesh;
            _block_placed = placed;
        }
        /// <summary>
        /// 半径圆柱层——E1 取类型参数 radius（声明对照）；位置 / 缩放与装饰物占位同口径。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Radius_Layer(ED_Edit_Model model)
        {
            MultiMesh mesh = new MultiMesh();
            mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            mesh.Mesh = EDG_Debug_Shapes.Build_Radius_Mesh();
            mesh.CustomAabb = Build_Bounds();
            int count = model.Instance_Count;
            int total = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                if (Get_Type_Long(model, probe.Type_Id, "radius") > 0)
                {
                    total = total + 1;
                }
            }
            mesh.InstanceCount = total;
            int placed = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                long radius = Get_Type_Long(model, probe.Type_Id, "radius");
                if (radius <= 0)
                {
                    continue;
                }
                float engine_radius = (float)radius / Fixed_Per_Unit;
                float scale = (float)probe.Scale / 1000.0f;
                float center_x = (float)probe.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)probe.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)probe.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity.Scaled(new Vector3(engine_radius * scale, 1.0f, engine_radius * scale));
                Vector3 origin = new Vector3(center_x, ground_y + EDG_Debug_Shapes.Radius_Lift, center_z);
                mesh.SetInstanceTransform(placed, new Transform3D(basis, origin));
                placed = placed + 1;
            }
            mesh.VisibleInstanceCount = placed;
            _radii.Multimesh = mesh;
            _radius_placed = placed;
        }
        /// <summary>
        /// 高度线框层——取类型参数 height（软对照：逻辑侧从不消费）；细立柱自地面到总高。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Height_Layer(ED_Edit_Model model)
        {
            MultiMesh mesh = new MultiMesh();
            mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            mesh.Mesh = EDG_Debug_Shapes.Build_Height_Mesh();
            mesh.CustomAabb = Build_Bounds();
            int count = model.Instance_Count;
            int total = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                if (Get_Type_Long(model, probe.Type_Id, "height") > 0)
                {
                    total = total + 1;
                }
            }
            mesh.InstanceCount = total;
            int placed = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                long height = Get_Type_Long(model, probe.Type_Id, "height");
                if (height <= 0)
                {
                    continue;
                }
                float engine_height = (float)height / Fixed_Per_Unit;
                float scale = (float)probe.Scale / 1000.0f;
                float center_x = (float)probe.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)probe.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)probe.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity.Scaled(new Vector3(EDG_Debug_Shapes.Pole_Radius, engine_height * scale, EDG_Debug_Shapes.Pole_Radius));
                Vector3 origin = new Vector3(center_x, ground_y + engine_height * scale * 0.5f, center_z);
                mesh.SetInstanceTransform(placed, new Transform3D(basis, origin));
                placed = placed + 1;
            }
            mesh.VisibleInstanceCount = placed;
            _heights.Multimesh = mesh;
            _height_placed = placed;
        }
        /// <summary>
        /// 点击盒线框层——按类型三参（pick_shape / pick_radius / pick_height）建红框：
        /// 方柱 12 条边与圆柱上下两圆 + 四根高度线各占一个节点，形状决定落哪一个。
        /// 同轮建实例点击盒表（与线框同源同参）——点选判定与线框对得上号靠这一份。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Pick_Layer(ED_Edit_Model model)
        {
            MultiMesh box_mesh = new MultiMesh();
            box_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            box_mesh.Mesh = EDG_Debug_Shapes.Build_Pick_Box_Mesh();
            box_mesh.CustomAabb = Build_Bounds();
            MultiMesh cylinder_mesh = new MultiMesh();
            cylinder_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            cylinder_mesh.Mesh = EDG_Debug_Shapes.Build_Pick_Cylinder_Mesh();
            cylinder_mesh.CustomAabb = Build_Bounds();
            int count = model.Instance_Count;
            _pick_boxes = new KGV_Pick_Box[count];
            _pick_box_count = 0;
            _pick_cylinder_of_instance = new bool[count];
            _pick_transform_of_instance = new Transform3D[count];
            int box_total = 0;
            int cylinder_total = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                if (Get_Type_Long(model, probe.Type_Id, "pick_radius") <= 0)
                {
                    continue;
                }
                if (Get_Type_Long(model, probe.Type_Id, "pick_height") <= 0)
                {
                    continue;
                }
                if (Get_Type_Bool(model, probe.Type_Id, "pick_shape") == true)
                {
                    cylinder_total = cylinder_total + 1;
                }
                else
                {
                    box_total = box_total + 1;
                }
            }
            box_mesh.InstanceCount = box_total;
            cylinder_mesh.InstanceCount = cylinder_total;
            int box_placed = 0;
            int cylinder_placed = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                long pick_radius = Get_Type_Long(model, probe.Type_Id, "pick_radius");
                long pick_height = Get_Type_Long(model, probe.Type_Id, "pick_height");
                if (pick_radius <= 0 || pick_height <= 0)
                {
                    continue;
                }
                float engine_radius = (float)pick_radius / Fixed_Per_Unit;
                float engine_height = (float)pick_height / Fixed_Per_Unit;
                float scale = (float)probe.Scale / 1000.0f;
                float center_x = (float)probe.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)probe.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)probe.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity.Scaled(new Vector3(engine_radius * scale, engine_height * scale, engine_radius * scale));
                Vector3 origin = new Vector3(center_x, ground_y, center_z);
                Transform3D transform = new Transform3D(basis, origin);
                bool is_cylinder = Get_Type_Bool(model, probe.Type_Id, "pick_shape");
                KGV_Pick_Shape shape = KGV_Pick_Shape.Box;
                _pick_cylinder_of_instance[i] = is_cylinder;
                _pick_transform_of_instance[i] = transform;
                if (is_cylinder == true)
                {
                    shape = KGV_Pick_Shape.Cylinder;
                    cylinder_mesh.SetInstanceTransform(cylinder_placed, transform);
                    cylinder_placed = cylinder_placed + 1;
                }
                else
                {
                    box_mesh.SetInstanceTransform(box_placed, transform);
                    box_placed = box_placed + 1;
                }
                _pick_boxes[_pick_box_count] = new KGV_Pick_Box(i + 1, shape, origin, engine_radius * scale, engine_height * scale);
                _pick_box_count = _pick_box_count + 1;
            }
            box_mesh.VisibleInstanceCount = box_placed;
            cylinder_mesh.VisibleInstanceCount = cylinder_placed;
            _picks_box.Multimesh = box_mesh;
            _picks_cylinder.Multimesh = cylinder_mesh;
            _pick_box_placed = box_placed;
            _pick_cylinder_placed = cylinder_placed;
            _hover_material = EDG_Debug_Shapes.Build_Pick_Hover_Material();
            _hover_box_mesh = EDG_Debug_Shapes.Build_Pick_Box_Mesh();
            _hover_box_mesh.SurfaceSetMaterial(0, _hover_material);
            _hover_cylinder_mesh = EDG_Debug_Shapes.Build_Pick_Cylinder_Mesh();
            _hover_cylinder_mesh.SurfaceSetMaterial(0, _hover_material);
            _pick_hover.Mesh = null;
            _pick_hover.Visible = false;
            _hover_instance = -1;
            _hover_blink_time = 0.0;
        }
        /// <summary>
        /// 点击选实例——屏幕点投射线，对全部实例的点击盒求交，取最近命中的模型实例序号。
        /// 与 debug 点击盒线框同源同参（`KGV_Pick_Query`）。
        /// </summary>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <returns>模型实例序号；未命中返回 -1。</returns>
        public int Pick_Instance_At(Vector2 screen_position)
        {
            if (_camera == null || _pick_box_count <= 0)
            {
                return -1;
            }
            ReadOnlySpan<KGV_Pick_Box> boxes = new ReadOnlySpan<KGV_Pick_Box>(_pick_boxes, 0, _pick_box_count);
            int hit = KGV_Pick_Query.Pick_Unit(_camera, screen_position, boxes);
            if (hit <= 0)
            {
                return -1;
            }
            return hit - 1;
        }
        /// <summary>
        /// 预选（hover）实例——-1 清预选；否则该实例的线框在红黄之间交替闪烁。
        /// </summary>
        /// <param name="instance_index">模型实例序号（-1 = 无预选）。</param>
        public void Set_Hover_Instance(int instance_index)
        {
            if (instance_index < 0 || instance_index >= _pick_transform_of_instance.Length)
            {
                instance_index = -1;
            }
            if (instance_index == _hover_instance)
            {
                return;
            }
            _hover_instance = instance_index;
            _hover_blink_time = 0.0;
            Apply_Hover_Overlay();
        }
        /// <summary>
        /// 当前预选（hover）实例的模型序号（-1 = 无）。
        /// </summary>
        /// <returns>模型实例序号。</returns>
        public int Get_Hover_Instance()
        {
            return _hover_instance;
        }
        /// <summary>
        /// hover 渐变——每帧推进计时并按三角波插值覆盖层材质色（红 → 黄 → 红，一圈 2 × Hover_Blink_Period）。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        private void Update_Hover_Blink(double delta)
        {
            if (_hover_instance < 0)
            {
                return;
            }
            double cycle = Hover_Blink_Period * 2.0;
            _hover_blink_time = _hover_blink_time + delta;
            if (_hover_blink_time >= cycle)
            {
                _hover_blink_time = _hover_blink_time - cycle;
            }
            Apply_Hover_Color();
        }
        /// <summary>
        /// 按当前预选态刷新黄框覆盖层——未预选或点击盒层关时隐藏；可见时套用当前插值色。
        /// </summary>
        private void Apply_Hover_Overlay()
        {
            if (_hover_instance < 0 || _picks_on == false)
            {
                _pick_hover.Visible = false;
                return;
            }
            if (_pick_cylinder_of_instance[_hover_instance] == true)
            {
                _pick_hover.Mesh = _hover_cylinder_mesh;
            }
            else
            {
                _pick_hover.Mesh = _hover_box_mesh;
            }
            _pick_hover.Transform = _pick_transform_of_instance[_hover_instance];
            _pick_hover.Visible = true;
            Apply_Hover_Color();
        }
        /// <summary>
        /// 按计时给覆盖层材质上插值色——三角波：0 处红、半圈黄、一圈回红（与底框红同色，接缝无跳变）。
        /// </summary>
        private void Apply_Hover_Color()
        {
            if (_hover_material == null)
            {
                return;
            }
            double cycle = Hover_Blink_Period * 2.0;
            double phase = _hover_blink_time;
            if (phase < 0.0)
            {
                phase = 0.0;
            }
            if (phase >= cycle)
            {
                phase = phase - cycle;
            }
            float weight = (float)(1.0 - System.Math.Abs(2.0 * phase / cycle - 1.0));
            _hover_material.AlbedoColor = EDG_Colors.Debug_Pick.Lerp(EDG_Colors.Debug_Pick_Hover, weight);
        }
        /// <summary>
        /// 实例底面中心横向偏移点的屏幕投影——盒判冒烟判别用（盒内 / 盒外各取一点）。
        /// </summary>
        /// <param name="instance_index">模型实例序号。</param>
        /// <param name="offset_x">世界 X 偏移（引擎单位）。</param>
        /// <returns>屏幕点；无该实例的点击盒时返回零向量。</returns>
        public Vector2 Screen_Point_Of_Instance(int instance_index, float offset_x)
        {
            if (_camera == null || instance_index < 0)
            {
                return Vector2.Zero;
            }
            for (int i = 0; i < _pick_box_count; i = i + 1)
            {
                if (_pick_boxes[i].Unit_Id != instance_index + 1)
                {
                    continue;
                }
                Vector3 point = _pick_boxes[i].Bottom + new Vector3(offset_x, 0.0f, 0.0f);
                return _camera.UnprojectPosition(point);
            }
            return Vector2.Zero;
        }
        /// <summary>
        /// 设置四层可见态——命令行初态与界面勾选走同一出口，逐层独立可关。
        /// </summary>
        /// <param name="blocks">阻挡格层。</param>
        /// <param name="radii">半径圆柱层。</param>
        /// <param name="heights">高度线框层。</param>
        /// <param name="picks">点击盒线框层（方柱与圆柱两节点同开同关）。</param>
        public void Set_Debug_Layers(bool blocks, bool radii, bool heights, bool picks)
        {
            _blocks_on = blocks;
            _radii_on = radii;
            _heights_on = heights;
            _picks_on = picks;
            _blocks.Visible = blocks;
            _radii.Visible = radii;
            _heights.Visible = heights;
            _picks_box.Visible = picks;
            _picks_cylinder.Visible = picks;
            Apply_Hover_Overlay();
        }
        /// <summary>
        /// 四层当前可见态——冒烟断言读它，与节点 Visible 双面核对。
        /// </summary>
        /// <returns>四层可见态。</returns>
        public (bool Blocks, bool Radii, bool Heights, bool Picks) Get_Debug_Visible()
        {
            return (_blocks_on, _radii_on, _heights_on, _picks_on);
        }
        /// <summary>
        /// 已提交实例数——区分「层关」与「层开但零实例」；点击盒按形状分两项。
        /// </summary>
        /// <returns>阻挡 / 半径 / 高度 / 点击盒方柱 / 点击盒圆柱 实例数。</returns>
        public (int Blocks, int Radii, int Heights, int Pick_Box, int Pick_Cylinder) Get_Debug_Counts()
        {
            return (_block_placed, _radius_placed, _height_placed, _pick_box_placed, _pick_cylinder_placed);
        }
        /// <summary>
        /// 高亮某类型的全部摆放实例——其余实例恢复原色；返回命中的实例数（0 即该类型无摆放实例）。
        /// 判据落在这里：返回值须等于面板统计的该类型实例数，二者独立计算。
        /// </summary>
        /// <param name="type_id">类型号（0 = 清除高亮）。</param>
        /// <returns>高亮的实例数。</returns>
        public int Set_Highlight_Type(int type_id)
        {
            _highlight_type = type_id;
            Apply_Deco_Colors();
            int count = 0;
            for (int i = 0; i < _deco_placed; i = i + 1)
            {
                if (type_id != 0 && _deco_type_ids[i] == type_id)
                {
                    count = count + 1;
                }
            }
            return count;
        }
        /// <summary>
        /// 清除类型高亮——全部实例恢复原始 tint 色。
        /// </summary>
        public void Clear_Highlight()
        {
            _highlight_type = 0;
            Apply_Deco_Colors();
        }
        /// <summary>
        /// 按当前高亮类型重刷实例颜色——高亮色取 <see cref="EDG_Colors.Highlight"/>，其余取原色。
        /// </summary>
        private void Apply_Deco_Colors()
        {
            MultiMesh? mesh = _deco_mesh;
            if (mesh == null)
            {
                return;
            }
            for (int i = 0; i < _deco_placed; i = i + 1)
            {
                if (_slot_instance.Length > i && _slot_instance[i] == _selected_instance)
                {
                    mesh.SetInstanceColor(i, EDG_Colors.Selected);
                    continue;
                }
                if (_highlight_type != 0 && _deco_type_ids[i] == _highlight_type)
                {
                    mesh.SetInstanceColor(i, EDG_Colors.Highlight);
                    continue;
                }
                mesh.SetInstanceColor(i, _deco_colors[i]);
            }
        }
        /// <summary>
        /// 世界包围盒——MultiMesh 剔除用，按世界尺寸加高度余量。
        /// 垂直余量按最高可视装饰物取：600000 定点 × Height_Visual_Scale = 48 单位，留到 64。
        /// </summary>
        /// <returns>包围盒。</returns>
        private Aabb Build_Bounds()
        {
            float top = 64.0f;
            return new Aabb(new Vector3(-_half_x, -top, -_half_y), new Vector3(_world_x, top * 2.0f, _world_y));
        }

        /// <summary>
        /// 建地面网格——顶点数 (display_x + 1) × (display_y + 1)，高度按格点阵列采样。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="size_x">逻辑横向格数。</param>
        /// <param name="size_y">逻辑纵向格数。</param>
        /// <param name="display_x">显示横向格数。</param>
        /// <param name="display_y">显示纵向格数。</param>
        /// <returns>地面网格。</returns>
        private ArrayMesh Build_Ground_Mesh(I_Map map, int size_x, int size_y, int display_x, int display_y)
        {
            int vertex_x = display_x + 1;
            int vertex_y = display_y + 1;
            Vector3[] vertices = new Vector3[vertex_x * vertex_y];
            Vector3[] normals = new Vector3[vertex_x * vertex_y];
            Vector2[] uvs = new Vector2[vertex_x * vertex_y];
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
                    float ground_y = (float)map.Get_Vertex_Height(gx, gy) / Fixed_Per_Unit * Height_Visual_Scale;
                    vertices[index] = new Vector3(u * _world_x - _half_x, ground_y, v * _world_y - _half_y);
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
        /// 地形纹理——一个显示格取覆盖区左上角逻辑格的地形编号，映射成颜色。
        /// </summary>
        /// <param name="map">地图契约。</param>
        /// <param name="size_x">逻辑横向格数。</param>
        /// <param name="size_y">逻辑纵向格数。</param>
        /// <param name="display_x">显示横向格数。</param>
        /// <param name="display_y">显示纵向格数。</param>
        /// <returns>纹理。</returns>
        private static ImageTexture Build_Ground_Texture(I_Map map, int size_x, int size_y, int display_x, int display_y)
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
                    image.SetPixel(dx, display_y - 1 - dy, Terrain_Color(map.Get_Terrain(gx, gy)));
                }
            }
            return ImageTexture.CreateFromImage(image);
        }

        /// <summary>
        /// 地形编号到占位色——真实贴图接入前的地形区分方式，取值与 TG 侧同口径。
        /// 这是地形数据色，不属编辑器界面主题（主题色只在 EDG_Theme.tres 出现，见 docs/editor-ui.md §五）。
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
        /// 左键处理——松手时按位移量分流：小位移算点击（取按下点的格），大位移算拖拽（取松手点的格）。
        /// 视口只报格坐标，选谁 / 放什么 / 移去哪一律由控制器决定（视口不持编辑模型）。
        /// </summary>
        /// <param name="button">左键事件。</param>
        private void Handle_Left_Button(InputEventMouseButton button)
        {
            if (button.Pressed == true)
            {
                _left_down = true;
                _left_down_position = button.Position;
                return;
            }
            bool pressed_before = _left_down;
            _left_down = false;
            if (pressed_before == false)
            {
                return;
            }
            bool dragged = false;
            if (_left_down_position.DistanceTo(button.Position) > Left_Drag_Threshold)
            {
                dragged = true;
            }
            Vector2 point = _left_down_position;
            if (dragged == true)
            {
                point = button.Position;
            }
            if (dragged == false)
            {
                int hit_instance = Pick_Instance_At(point);
                if (hit_instance >= 0)
                {
                    Action<int>? instance_handler = Instance_Clicked;
                    if (instance_handler != null)
                    {
                        instance_handler(hit_instance);
                    }
                    return;
                }
            }
            int grid_x = 0;
            int grid_y = 0;
            if (Pick_Cell_At(point, out grid_x, out grid_y) == false)
            {
                return;
            }
            if (dragged == true)
            {
                Action<int, int>? drag_handler = Cell_Drag_End;
                if (drag_handler != null)
                {
                    drag_handler(grid_x, grid_y);
                }
                return;
            }
            Action<int, int>? click_handler = Cell_Clicked;
            if (click_handler != null)
            {
                click_handler(grid_x, grid_y);
            }
        }
        /// <summary>
        /// 屏幕点取格坐标——命中地形才算数，未命中不出声（点在空处是常态）。
        /// </summary>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <param name="grid_x">输出——格 X。</param>
        /// <param name="grid_y">输出——格 Y。</param>
        /// <returns>命中返回 true。</returns>
        public bool Pick_Cell_At(Vector2 screen_position, out int grid_x, out int grid_y)
        {
            grid_x = 0;
            grid_y = 0;
            EDG_Pick_Result result = Pick_From_Screen(screen_position);
            if (result.Hit == false)
            {
                return false;
            }
            grid_x = result.Grid_X;
            grid_y = result.Grid_Y;
            return true;
        }
        /// <summary>
        /// 一格的落点高度——四顶点平均，与 `TG_Deco_Gen.Cell_Height` 同一口径（既有实例都由它生成）。
        /// 落点吸附地面靠这一处：编辑器只读地图顶点，运行期不再推算（口径 → docs/map-file.md §三）。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        /// <returns>高度（千分位定点）。</returns>
        public int Get_Cell_Height(int grid_x, int grid_y)
        {
            I_Map? map = _map;
            if (map == null)
            {
                return 0;
            }
            int x0 = Clamp_Vertex(grid_x, map.Size_X);
            int y0 = Clamp_Vertex(grid_y, map.Size_Y);
            int x1 = Clamp_Vertex(grid_x + 1, map.Size_X);
            int y1 = Clamp_Vertex(grid_y + 1, map.Size_Y);
            long sum = (long)map.Get_Vertex_Height(x0, y0);
            sum = sum + map.Get_Vertex_Height(x1, y0);
            sum = sum + map.Get_Vertex_Height(x0, y1);
            sum = sum + map.Get_Vertex_Height(x1, y1);
            return (int)(sum / 4);
        }
        /// <summary>
        /// 按编辑模型重建装饰物与两层声明对照——编辑一次重建一次（5345 实例量级，几毫秒）。
        /// 重建后重放当前选中态与 debug 可见态，不把界面上已有的开关状态冲掉。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        public void Refresh_Decos(ED_Edit_Model model)
        {
            if (model == null)
            {
                GD.PushWarning("装饰物刷新 ｜ 编辑模型为空");
                return;
            }
            Build_Decos(model);
            Build_Radius_Layer(model);
            Build_Height_Layer(model);
            Build_Pick_Layer(model);
            Set_Debug_Layers(_blocks_on, _radii_on, _heights_on, _picks_on);
        }
        /// <summary>
        /// 选中某个实例——选中色优先于类型高亮；返回该实例是否真的渲染出来了（尺寸非法被跳过时为 false）。
        /// </summary>
        /// <param name="instance_index">模型实例序号（-1 = 清选中）。</param>
        /// <returns>渲染面可见返回 true。</returns>
        public bool Set_Selected_Instance(int instance_index)
        {
            _selected_instance = instance_index;
            Apply_Deco_Colors();
            for (int i = 0; i < _deco_placed; i = i + 1)
            {
                if (_slot_instance[i] == instance_index)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 清除选中实例——全部实例回到类型高亮或原色。
        /// </summary>
        public void Clear_Selected_Instance()
        {
            _selected_instance = -1;
            Apply_Deco_Colors();
        }
        /// <summary>
        /// 当前选中实例序号——冒烟断言与控制器状态判据读它。
        /// </summary>
        /// <returns>模型实例序号（-1 = 无选中）。</returns>
        public int Get_Selected_Instance()
        {
            return _selected_instance;
        }
        /// <summary>
        /// 取类型参数的文本值——模型里参数按原文本存，这里只找键不解释语义。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <returns>值文本；未登记返回空串。</returns>
        private static string Get_Type_Param_Text(ED_Edit_Model model, int type_id, string key)
        {
            Type_Row? type = model.Get_Type(type_id);
            if (type == null)
            {
                return string.Empty;
            }
            for (int i = 0; i < type.Params.Count; i = i + 1)
            {
                if (string.Equals(type.Params[i].Key, key, StringComparison.Ordinal) == true)
                {
                    return type.Params[i].Value_Text;
                }
            }
            return string.Empty;
        }
        /// <summary>
        /// 取类型参数的整数值——缺失或不可解析一律返回 0（渲染侧把 0 当「不渲染该层」）。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <returns>值；不可解析返回 0。</returns>
        private static long Get_Type_Long(ED_Edit_Model model, int type_id, string key)
        {
            string text = Get_Type_Param_Text(model, type_id, key);
            long value = 0;
            if (long.TryParse(text, out value) == false)
            {
                return 0;
            }
            return value;
        }
        /// <summary>
        /// 取类型参数的布尔值——只有字面 `true` 为真，缺失或不可解析返回 false。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <returns>布尔值。</returns>
        private static bool Get_Type_Bool(ED_Edit_Model model, int type_id, string key)
        {
            string text = Get_Type_Param_Text(model, type_id, key);
            return string.Equals(text, "true", StringComparison.Ordinal);
        }
        /// <summary>
        /// 取类型指向的资产键——类型无资产或资产未登记返回空串。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <returns>资产键；缺失为空串。</returns>
        private static string Get_Asset_Key_Of(ED_Edit_Model model, int type_id)
        {
            Type_Row? type = model.Get_Type(type_id);
            if (type == null || type.Asset_Id == 0)
            {
                return string.Empty;
            }
            Asset_Row? asset = model.Get_Asset(type.Asset_Id);
            if (asset == null)
            {
                return string.Empty;
            }
            return asset.Asset_Key;
        }
        /// <summary>
        /// 取类型指向的资产路径——空串表示无资产意图（走占位且不出声）。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="type_id">类型号。</param>
        /// <returns>资源路径；缺失为空串。</returns>
        private static string Get_Asset_Path_Of(ED_Edit_Model model, int type_id)
        {
            Type_Row? type = model.Get_Type(type_id);
            if (type == null || type.Asset_Id == 0)
            {
                return string.Empty;
            }
            Asset_Row? asset = model.Get_Asset(type.Asset_Id);
            if (asset == null)
            {
                return string.Empty;
            }
            return asset.Asset_Path;
        }
        /// <summary>
        /// 当前实际渲染的装饰物实例数——冒烟据此判「模型改了、渲染跟上了」。
        /// </summary>
        /// <returns>渲染槽位数。</returns>
        public int Get_Instance_Count()
        {
            return _deco_placed;
        }
    }
}
