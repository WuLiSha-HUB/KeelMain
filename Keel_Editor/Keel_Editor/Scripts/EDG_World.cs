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
        /// 色号表资源路径——`res://Assets/palette.txt`（落点 → docs/art-asset-spec.md §五 · K153 / K154）。
        /// </summary>
        public const string Palette_Path = "res://Assets/palette.txt";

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
        /// 地形网格线节点——逻辑格顶点正交连线（第五层 debug 对照）。
        /// </summary>
        private MeshInstance3D _terrain_grid = null!;

        /// <summary>
        /// 地形贴图面节点——按角形图集铺的地形贴图（K106）。
        /// </summary>
        private MeshInstance3D _terrain_surface = null!;

        /// <summary>
        /// 主光节点——固定方向的方向光，阴影最大距离按地图长边配置（K162）。
        /// </summary>
        private DirectionalLight3D _light = null!;

        /// <summary>
        /// 环境节点——背景色 + 环境光 + tonemap（K162）。
        /// </summary>
        private WorldEnvironment _environment = null!;

        /// <summary>
        /// 主光俯仰角（度）——K162 初值。
        /// </summary>
        public const float Light_Pitch = -50.0f;

        /// <summary>
        /// 主光偏航角（度）——K162 初值。
        /// </summary>
        public const float Light_Yaw = -30.0f;

        /// <summary>
        /// 主光能量——K162 初值。
        /// </summary>
        public const float Light_Energy = 1.0f;

        /// <summary>
        /// 阴影最大距离下限（引擎单位 = 米）——小地图不因长边过短而截断阴影。
        /// </summary>
        public const float Shadow_Min_Distance = 50.0f;

        /// <summary>
        /// 阴影最大距离系数——地图长边 × 1.5。
        /// </summary>
        public const float Shadow_Distance_Factor = 1.5f;

        /// <summary>
        /// 环境光能量——K162 初值（贴图为匀光 albedo，环境光给中低强度）。
        /// </summary>
        public const float Ambient_Energy = 0.45f;

        /// <summary>
        /// 主光色——暖白（K162 初值）。
        /// </summary>
        public static readonly Color Light_Color = new Color(1.0f, 0.97f, 0.92f);

        /// <summary>
        /// 背景色——深灰（K162 初值）。
        /// </summary>
        public static readonly Color Background_Color = new Color(0.10f, 0.11f, 0.13f);

        /// <summary>
        /// 环境光色（K162 初值）。
        /// </summary>
        public static readonly Color Ambient_Color = new Color(0.62f, 0.66f, 0.74f);

        /// <summary>
        /// 装饰物实例网格节点——承载占位柱；已加载资产的 MultiMesh 节点挂在它下面（同开同关）。
        /// </summary>
        private MultiMeshInstance3D _decos = null!;
        /// <summary>
        /// 阻挡格对照层节点——Mesh 承载全部阻挡格面（逻辑格逐格贴四角高度）。
        /// </summary>
        private MeshInstance3D _blocks = null!;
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
        /// 地形网格线层当前可见态。
        /// </summary>
        private bool _terrain_grid_on;
        /// <summary>
        /// 装饰物实例可见态——非地形总开关同开同关（K137）。
        /// </summary>
        private bool _decos_on;
        /// <summary>
        /// 地形网格线段数——冒烟据此断言网格层有内容。
        /// </summary>
        private int _terrain_grid_segments;

        /// <summary>
        /// 地形贴图面面片总数（底 + 叠）——冒烟据此断言贴图面有内容。
        /// </summary>
        private int _terrain_quad_count;

        /// <summary>
        /// 地形贴图面 surface 数（底层不透明 + 叠层透明各占一 · 每层最多两个）——冒烟断言读。
        /// </summary>
        private int _terrain_surface_count;

        /// <summary>
        /// 缺贴图的地形层数——缺层跳过且出声，冒烟据此断言贴图齐备。
        /// </summary>
        private int _terrain_texture_absent_count;
        /// <summary>
        /// 分块节点表——被镜头距离裁切驱动的全部块节点（地形贴图面 / 地形网格线 / 阻挡格 / 装饰物）（K150）。
        /// </summary>
        private readonly List<GeometryInstance3D> _chunk_nodes = new List<GeometryInstance3D>();
        /// <summary>
        /// 当前施加到块节点的可见距离（引擎单位 · 米）——与 VisibilityRangeEnd 同值；0 = 未施加。
        /// </summary>
        private float _chunk_visible_range;
        /// <summary>
        /// 上次施加可见距离时的镜头裁剪距离（千分位定点）——-1 = 尚未施加；未变不重算。
        /// </summary>
        private int _chunk_visible_range_view_distance = -1;
        /// <summary>
        /// 每个实例槽位的类型号——高亮按类型号筛选。
        /// </summary>
        private int[] _deco_type_ids = Array.Empty<int>();
        /// <summary>
        /// 实际渲染的实例数——高亮遍历上界。
        /// </summary>
        private int _deco_placed;
        /// <summary>
        /// 渲染绑定表——每条绑定是一个 MultiMesh 实例槽位（占位 1 条 / 模型按槽各 1 条）：所属 MultiMesh 下标。
        /// </summary>
        private int[] _deco_bind_mesh = Array.Empty<int>();
        /// <summary>
        /// 渲染绑定表——绑定在该 MultiMesh 内的实例下标。
        /// </summary>
        private int[] _deco_bind_local = Array.Empty<int>();
        /// <summary>
        /// 渲染绑定表——绑定对应的渲染槽序号（查类型号与选中集）。
        /// </summary>
        private int[] _deco_bind_placed = Array.Empty<int>();
        /// <summary>
        /// 渲染绑定表——绑定的槽基色（占位按 tint / 模型按色号表槽默认色号）。
        /// </summary>
        private Color[] _deco_bind_color = Array.Empty<Color>();
        /// <summary>
        /// 渲染绑定条数——绑定表的遍历上界。
        /// </summary>
        private int _deco_bind_count;
        /// <summary>
        /// 当前高亮类型号（0 = 无高亮）。
        /// </summary>
        private int _highlight_type;
        /// <summary>
        /// 每个渲染槽对应的模型实例序号——渲染会跳过尺寸非法的实例，槽序与实例序号因此必须分开记账。
        /// </summary>
        private int[] _slot_instance = Array.Empty<int>();
        /// <summary>
        /// 装饰物已提交的 MultiMesh 列表——第 0 个是占位柱，其后每个已加载资产的每个槽各一个（K154）。
        /// </summary>
        private readonly List<MultiMesh> _deco_meshes = new List<MultiMesh>();
        /// <summary>
        /// 资产槽网格缓存——资源路径 → 槽名 → 单 surface 网格（跨重建复用；加载失败的路径不缓存）。
        /// </summary>
        private readonly Dictionary<string, Dictionary<string, ArrayMesh>> _deco_asset_slot_cache = new Dictionary<string, Dictionary<string, ArrayMesh>>(StringComparer.Ordinal);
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
        /// 预选（hover）黄框覆盖节点·方柱——预选实例的点击盒线框叠画一层，材质色插值即红→黄→红渐变。
        /// </summary>
        private MultiMeshInstance3D _pick_hover_box = null!;
        /// <summary>
        /// 预选（hover）黄框覆盖节点·圆柱。
        /// </summary>
        private MultiMeshInstance3D _pick_hover_cylinder = null!;
        /// <summary>
        /// 预选黄框的方柱线框网格（黄色材质）。
        /// </summary>
        private ArrayMesh _hover_box_mesh = null!;
        /// <summary>
        /// 预选黄框的圆柱线框网格（黄色材质）。
        /// </summary>
        private ArrayMesh _hover_cylinder_mesh = null!;
        /// <summary>
        /// 当前预选（hover）实例的模型序号集合（空 = 无预选）——框选拉框时为框内命中集。
        /// </summary>
        private int[] _hover_instances = Array.Empty<int>();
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
        /// 当前选中实例的模型序号集合（空 = 无选中）——选中色优先于类型高亮。
        /// </summary>
        private int[] _selected_instances = Array.Empty<int>();
        /// <summary>
        /// 地图契约——拾取读数与高度采样都从这里取，不缓存副本。
        /// </summary>
        private I_Map? _map;

        /// <summary>
        /// 色号表——`Configure` 期按 <see cref="Palette_Path"/> 载入一次；未载入时槽色回中性灰（K154）。
        /// </summary>
        private KGV_Palette? _palette;

        /// <summary>
        /// 地图契约——笔刷浮层按格索引建网格与解码读它（未装载为 null）。
        /// </summary>
        public I_Map? Map
        {
            get { return _map; }
        }

        /// <summary>
        /// 笔刷预览浮层——视口重配时清空高亮（地图换了旧格集作废）。
        /// </summary>
        private EDG_View_Brush_Overlay _brush_overlay = null!;

        /// <summary>
        /// 进入场景树：取节点引用，不建树、不配数据（数据要等工作区装载）。
        /// </summary>
        public override void _Ready()
        {
            _camera = GetNode<Camera3D>("EDG_World_Camera");
            _terrain_grid = GetNode<MeshInstance3D>("EDG_World_Terrain_Grid");
            _terrain_surface = GetNode<MeshInstance3D>("EDG_World_Terrain_Surface");
            _light = GetNode<DirectionalLight3D>("EDG_World_Light");
            _environment = GetNode<WorldEnvironment>("EDG_World_Environment");
            _decos = GetNode<MultiMeshInstance3D>("EDG_World_Decos");
            _blocks = GetNode<MeshInstance3D>("EDG_World_Blocks");
            _radii = GetNode<MultiMeshInstance3D>("EDG_World_Radii");
            _heights = GetNode<MultiMeshInstance3D>("EDG_World_Heights");
            _picks_box = GetNode<MultiMeshInstance3D>("EDG_World_Picks_Box");
            _picks_cylinder = GetNode<MultiMeshInstance3D>("EDG_World_Picks_Cylinder");
            _pick_hover_box = GetNode<MultiMeshInstance3D>("EDG_World_Pick_Hover_Box");
            _pick_hover_cylinder = GetNode<MultiMeshInstance3D>("EDG_World_Pick_Hover_Cylinder");
            _brush_overlay = GetNode<EDG_View_Brush_Overlay>("EDG_World_Brush_Overlay");
            Disable_Shadow(_terrain_grid);
            Disable_Shadow(_blocks);
            Disable_Shadow(_radii);
            Disable_Shadow(_heights);
            Disable_Shadow(_picks_box);
            Disable_Shadow(_picks_cylinder);
            Disable_Shadow(_pick_hover_box);
            Disable_Shadow(_pick_hover_cylinder);
            Disable_Shadow(_brush_overlay);
        }

        /// <summary>
        /// 关掉对照层的投影——debug 与光照无交互，不在地形 / 实体上留影（K162 修）。
        /// </summary>
        /// <param name="node">对照层节点。</param>
        private static void Disable_Shadow(GeometryInstance3D node)
        {
            node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }

        /// <summary>
        /// 按已装载的地图配置世界——在工作区装载之后调用；地图为空时出声并保持空视口。
        /// 重入即全量重建（重载数据集走这里）：地形 / 装饰物 / debug 层全部重配，选中 / 高亮 / 预选态一并复位。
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
            _highlight_type = 0;
            _selected_instances = Array.Empty<int>();
            _hover_instances = Array.Empty<int>();
            _brush_overlay.Clear_Cells();
            string palette_error = string.Empty;
            _palette = KGV_Palette.Load(Palette_Path, out palette_error);
            Build_Lighting();
            Build_Terrain_Grid(map);
            Build_Terrain_Surface(map);
            Build_Decos(model);
            Build_Debug(model);
            GD.Print("视口已配置 ｜ 格 " + map.Size_X + "×" + map.Size_Y
                + " ｜ 世界 " + _world_x.ToString("0.###") + "×" + _world_y.ToString("0.###"));
            Print_Height_Range(map);
        }
        /// <summary>
        /// 只重建地图面——按改动层重建对应几何，数据取新装入的地图契约（K124 笔刷落盘后的视图回显）：
        /// 地形层重建贴图面 · 通行层重建阻挡格 · 高度层重建地形网格 + 地形贴图面（贴图面顶点由顶点高度派生）。
        /// 只重放被重建层的可见态；不清选中 / 高亮 / 预选。
        /// </summary>
        /// <param name="map">新装入的地图契约。</param>
        /// <param name="layer">本次改动落在哪一层。</param>
        public void Rebuild_Map(I_Map map, ED_Map_Layer layer)
        {
            if (map == null)
            {
                GD.PushWarning("视口地图重建 ｜ 地图为空");
                return;
            }
            _map = map;
            if (layer == ED_Map_Layer.Pass)
            {
                Build_Blocks();
                _blocks.Visible = _blocks_on;
            }
            else if (layer == ED_Map_Layer.Height)
            {
                Build_Terrain_Grid(map);
                _terrain_grid.Visible = _terrain_grid_on;
                Build_Terrain_Surface(map);
            }
            else if (layer == ED_Map_Layer.Terrain)
            {
                Build_Terrain_Surface(map);
            }
            GD.Print("视口地图重建 ｜ 层 " + layer + " ｜ 格 " + map.Size_X + "×" + map.Size_Y);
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
        /// <summary>每帧推进 hover 预选闪烁计时——相机手势归 EDG_Camera_Orbit，左键推进归 EDG_View_Input_Router。</summary>
        /// <param name="delta">帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            Update_Hover_Blink(delta);
            Update_Chunk_Visibility_Range();
        }
        /// <summary>
        /// 镜头裁剪距离变更时重算块可见距离并施加到全部块节点——块可见距离 = <see cref="ED_Camera_State.View_Distance"/>（绝对距离 · K150）。
        /// 未变不重算（块可见距离与相机距离 / 焦点 / 角度无关）。
        /// </summary>
        private void Update_Chunk_Visibility_Range()
        {
            EDG_Camera_Orbit? orbit = _camera as EDG_Camera_Orbit;
            if (orbit == null)
            {
                return;
            }
            ED_Camera_State state = orbit.Get_State();
            if (state.View_Distance == _chunk_visible_range_view_distance)
            {
                return;
            }
            _chunk_visible_range_view_distance = state.View_Distance;
            Apply_Visibility_Range((float)state.View_Distance / 1000.0f);
        }
        /// <summary>
        /// 把块可见距离施加到全部块节点（`GeometryInstance3D.VisibilityRangeEnd`）——0 = 关（range check 不生效）。
        /// 视锥剔除由 Godot 按块 AABB 自动做，本方法只管距离（K150）。
        /// </summary>
        /// <param name="end">可见距离（引擎单位 · 米）。</param>
        public void Apply_Visibility_Range(float end)
        {
            _chunk_visible_range = end;
            for (int i = 0; i < _chunk_nodes.Count; i = i + 1)
            {
                GeometryInstance3D node = _chunk_nodes[i];
                if (IsInstanceValid(node) == false)
                {
                    continue;
                }
                node.VisibilityRangeEnd = end;
            }
        }
        /// <summary>
        /// 当前施加的块可见距离（引擎单位 · 米）——冒烟断言读。
        /// </summary>
        /// <returns>可见距离。</returns>
        public float Get_Chunk_Visible_Range()
        {
            return _chunk_visible_range;
        }
        /// <summary>
        /// 块数——块网格的块格子总数（块边长 32 格 · 行主序）。
        /// </summary>
        /// <returns>块数；地图未配置返回 0。</returns>
        public int Get_Chunk_Count()
        {
            I_Map? map = _map;
            if (map == null)
            {
                return 0;
            }
            return EDG_Chunk_Grid.Get_Count_X(map.Size_X) * EDG_Chunk_Grid.Get_Count_Y(map.Size_Y);
        }
        /// <summary>
        /// 块的世界包围盒——冒烟断言读。
        /// </summary>
        /// <param name="chunk_index">块号（行主序）。</param>
        /// <returns>包围盒；地图未配置或块号越界返回空盒。</returns>
        public Aabb Get_Chunk_Box(int chunk_index)
        {
            I_Map? map = _map;
            if (map == null)
            {
                return new Aabb();
            }
            int count_x = EDG_Chunk_Grid.Get_Count_X(map.Size_X);
            int count_y = EDG_Chunk_Grid.Get_Count_Y(map.Size_Y);
            if (chunk_index < 0 || chunk_index >= count_x * count_y)
            {
                return new Aabb();
            }
            int cx = chunk_index % count_x;
            int cy = chunk_index / count_x;
            return EDG_Chunk_Grid.Get_Box(map, cx, cy, Fixed_Per_Unit, 64.0f);
        }
        /// <summary>
        /// 释放一个层容器下的全部块节点——从 <see cref="_chunk_nodes"/> 摘除后离树并释放。
        /// </summary>
        /// <param name="container">层容器节点。</param>
        private void Release_Chunk_Nodes(Node container)
        {
            for (int i = _chunk_nodes.Count - 1; i >= 0; i = i - 1)
            {
                GeometryInstance3D node = _chunk_nodes[i];
                if (IsInstanceValid(node) == false)
                {
                    _chunk_nodes.RemoveAt(i);
                    continue;
                }
                if (node.GetParent() != container)
                {
                    continue;
                }
                _chunk_nodes.RemoveAt(i);
                container.RemoveChild(node);
                node.QueueFree();
            }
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
            float local_x = (hit.X + _half_x) / cell;
            float local_y = (hit.Z + _half_y) / cell;
            int gx = Floor_To_Int(local_x);
            int gy = Floor_To_Int(local_y);
            if (_map.Is_In_Grid(gx, gy) == false)
            {
                return EDG_Pick_Result.Miss;
            }
            int sx = Floor_To_Int(local_x * I_Map.Sub_Per_Cell);
            int sy = Floor_To_Int(local_y * I_Map.Sub_Per_Cell);
            return new EDG_Pick_Result(gx, gy, sx, sy, _map.Get_Terrain(gx, gy), _map.Get_Pass_Level(sx, sy), _map.Get_Vertex_Height(gx, gy), hit);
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
        /// 配地形网格线——逻辑格顶点正交线段，顶点高度取地图顶点阵列（真实逻辑空间，不为显示格聚合）。
        /// </summary>
        /// <param name="map">地图契约。</param>
        private void Build_Terrain_Grid(I_Map map)
        {
            Release_Chunk_Nodes(_terrain_grid);
            _terrain_grid.Mesh = null;
            int[] segment_counts;
            ArrayMesh?[] meshes = EDG_Terrain_Grid.Build_Chunk_Meshes(map, Fixed_Per_Unit, Height_Visual_Scale, out segment_counts);
            _terrain_grid_segments = 0;
            ShaderMaterial? grid_material = null;
            for (int chunk_index = 0; chunk_index < meshes.Length; chunk_index = chunk_index + 1)
            {
                _terrain_grid_segments = _terrain_grid_segments + segment_counts[chunk_index];
                ArrayMesh? chunk_mesh = meshes[chunk_index];
                if (chunk_mesh == null)
                {
                    continue;
                }
                MeshInstance3D chunk_node = new MeshInstance3D();
                chunk_node.Name = "EDG_World_Terrain_Grid_Chunk_" + chunk_index;
                chunk_node.Mesh = chunk_mesh;
                Disable_Shadow(chunk_node);
                _terrain_grid.AddChild(chunk_node);
                _chunk_nodes.Add(chunk_node);
                if (grid_material == null)
                {
                    grid_material = chunk_mesh.SurfaceGetMaterial(0) as ShaderMaterial;
                }
            }
            if (grid_material != null)
            {
                grid_material.SetShaderParameter("viewport_size", GetViewport().GetVisibleRect().Size);
            }
            Apply_Visibility_Range(_chunk_visible_range);
            GD.Print("地形网格 ｜ 逻辑格 " + map.Size_X + "×" + map.Size_Y + " ｜ 线段 " + _terrain_grid_segments);
        }
        /// <summary>
        /// 配装饰物实例网格——按 (资产, 槽) 拆 MultiMesh（K154 · A 方案）：每槽一张单 surface MultiMesh · 实例色 = 色号表槽默认色；
        /// 占位柱一个 MultiMesh 承载（口径 → docs/asset-spec.md §五 deco 行：圆柱 · 半透明 · tint 配色）。
        /// 资产路径非空即「有资产意图」——加载失败记缺失并出声；空路径是无资产常态，不出声。
        /// 判据：逐槽组渲染数 == 该资产实例数，缺失键逐条出声——只判数量会让「全是占位」被当成正常通过。
        /// </summary>
        /// <param name="model">编辑模型——实例与类型参数的唯一读源。</param>
        private void Build_Decos(ED_Edit_Model model)
        {
            Release_Chunk_Nodes(_decos);
            int count = model.Instance_Count;
            I_Map? map = _map;
            if (map == null)
            {
                GD.PushWarning("装饰物未配 ｜ 地图为空");
                return;
            }
            int chunk_x = EDG_Chunk_Grid.Get_Count_X(map.Size_X);
            int chunk_y = EDG_Chunk_Grid.Get_Count_Y(map.Size_Y);
            int chunk_count = chunk_x * chunk_y;

            // [段1] 逐实例定走法与归属块——路径空走占位、加载失败记缺失、命中走模型
            string[] paths = new string[count];
            bool[] use_model = new bool[count];
            int[] chunk_of = new int[count];
            Dictionary<string, int> missing_counts = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, string> missing_paths = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, Dictionary<int, int>> model_counts = new Dictionary<string, Dictionary<int, int>>(StringComparer.Ordinal);
            int[] placeholder_counts = new int[chunk_count];
            int placeholder_count = 0;
            for (int i = 0; i < count; i = i + 1)
            {
                paths[i] = string.Empty;
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                chunk_of[i] = Get_Instance_Chunk_Index(probe, map, chunk_x, chunk_y);
                string asset_key = Get_Asset_Key_Of(model, probe.Type_Id);
                string asset_path = Get_Asset_Path_Of(model, probe.Type_Id);
                paths[i] = asset_path;
                if (asset_path.Length == 0)
                {
                    placeholder_count = placeholder_count + 1;
                    placeholder_counts[chunk_of[i]] = placeholder_counts[chunk_of[i]] + 1;
                    continue;
                }
                if (Load_Deco_Asset_Slot_Meshes(asset_path) == null)
                {
                    if (missing_counts.ContainsKey(asset_key) == false)
                    {
                        missing_paths[asset_key] = asset_path;
                        missing_counts[asset_key] = 0;
                    }
                    missing_counts[asset_key] = missing_counts[asset_key] + 1;
                    placeholder_count = placeholder_count + 1;
                    placeholder_counts[chunk_of[i]] = placeholder_counts[chunk_of[i]] + 1;
                    continue;
                }
                use_model[i] = true;
                Dictionary<int, int>? chunk_counts = null;
                if (model_counts.TryGetValue(asset_path, out chunk_counts) == false)
                {
                    chunk_counts = new Dictionary<int, int>();
                    model_counts[asset_path] = chunk_counts;
                }
                if (chunk_counts.ContainsKey(chunk_of[i]) == false)
                {
                    chunk_counts[chunk_of[i]] = 0;
                }
                chunk_counts[chunk_of[i]] = chunk_counts[chunk_of[i]] + 1;
            }

            // [段2] 逐块建网格——占位每块一个；每个资产的每个槽在每块各一个（节点挂在装饰物节点下 · K150）
            _deco_meshes.Clear();
            int[] placeholder_mesh_index_of_chunk = new int[chunk_count];
            for (int chunk_index = 0; chunk_index < chunk_count; chunk_index = chunk_index + 1)
            {
                placeholder_mesh_index_of_chunk[chunk_index] = -1;
                if (placeholder_counts[chunk_index] == 0)
                {
                    continue;
                }
                MultiMesh placeholder_mesh = Build_Deco_MultiMesh(placeholder_counts[chunk_index], EDG_Placeholder.Build_Deco_Mesh(), Get_Chunk_Box(chunk_index));
                placeholder_mesh_index_of_chunk[chunk_index] = _deco_meshes.Count;
                _deco_meshes.Add(placeholder_mesh);
                Add_Deco_Chunk_Node(placeholder_mesh, "EDG_World_Deco_Chunk_Placeholder_" + chunk_index);
            }
            Dictionary<string, int[]> mesh_indexes_of_group = new Dictionary<string, int[]>(StringComparer.Ordinal);
            Dictionary<string, Color[]> slot_colors_of_group = new Dictionary<string, Color[]>(StringComparer.Ordinal);
            int slot_group_count = 0;
            foreach (KeyValuePair<string, Dictionary<int, int>> pair in model_counts)
            {
                Dictionary<string, ArrayMesh>? slot_meshes = Load_Deco_Asset_Slot_Meshes(pair.Key);
                if (slot_meshes == null)
                {
                    continue;
                }
                foreach (KeyValuePair<int, int> chunk_pair in pair.Value)
                {
                    List<int> path_mesh_indexes = new List<int>();
                    List<Color> path_slot_colors = new List<Color>();
                    foreach (KeyValuePair<string, ArrayMesh> slot_pair in slot_meshes)
                    {
                        MultiMesh mesh = Build_Deco_MultiMesh(chunk_pair.Value, slot_pair.Value, Get_Chunk_Box(chunk_pair.Key));
                        int mesh_index = _deco_meshes.Count;
                        _deco_meshes.Add(mesh);
                        path_mesh_indexes.Add(mesh_index);
                        path_slot_colors.Add(Get_Deco_Slot_Color(slot_pair.Key));
                        Add_Deco_Chunk_Node(mesh, "EDG_World_Deco_Chunk_" + chunk_pair.Key + "_Asset_" + mesh_index);
                        slot_group_count = slot_group_count + 1;
                    }
                    string group_key = Make_Deco_Group_Key(pair.Key, chunk_pair.Key);
                    mesh_indexes_of_group[group_key] = path_mesh_indexes.ToArray();
                    slot_colors_of_group[group_key] = path_slot_colors.ToArray();
                }
            }

            // [段3] 摆实例——模型按脚底锚点落地并把每个槽各摆一份；占位柱按类型参数缩放并抬半高
            _deco_type_ids = new int[count];
            _slot_instance = new int[count];
            List<int> bind_mesh = new List<int>();
            List<int> bind_local = new List<int>();
            List<int> bind_placed = new List<int>();
            List<Color> bind_color = new List<Color>();
            int placed = 0;
            int placeholder_total = 0;
            int[] placeholder_placed = new int[chunk_count];
            Dictionary<string, int> next_slot_of_group = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < count; i = i + 1)
            {
                Instance_Row? probe = model.Get_Instance(i);
                if (probe == null)
                {
                    continue;
                }
                float scale = (float)probe.Scale / 1000.0f;
                float center_x = (float)probe.X / Fixed_Per_Unit - _half_x;
                float center_z = (float)probe.Y / Fixed_Per_Unit - _half_y;
                float ground_y = (float)probe.Z / Fixed_Per_Unit * Height_Visual_Scale;
                Basis basis = Basis.Identity;
                basis = basis.Rotated(Vector3.Up, (float)probe.Yaw / 1000.0f);
                string group_key = Make_Deco_Group_Key(paths[i], chunk_of[i]);
                bool model_render = use_model[i] == true && mesh_indexes_of_group.ContainsKey(group_key) == true;
                if (model_render == true)
                {
                    int[] path_mesh_indexes = mesh_indexes_of_group[group_key];
                    Color[] path_slot_colors = slot_colors_of_group[group_key];
                    int local_slot = 0;
                    if (next_slot_of_group.TryGetValue(group_key, out local_slot) == false)
                    {
                        local_slot = 0;
                    }
                    next_slot_of_group[group_key] = local_slot + 1;
                    basis = basis.Scaled(new Vector3(scale, scale, scale));
                    Transform3D world_transform = new Transform3D(basis, new Vector3(center_x, ground_y, center_z));
                    _deco_type_ids[placed] = probe.Type_Id;
                    _slot_instance[placed] = i;
                    for (int s = 0; s < path_mesh_indexes.Length; s = s + 1)
                    {
                        MultiMesh slot_mesh = _deco_meshes[path_mesh_indexes[s]];
                        slot_mesh.SetInstanceTransform(local_slot, world_transform);
                        slot_mesh.SetInstanceColor(local_slot, path_slot_colors[s]);
                        bind_mesh.Add(path_mesh_indexes[s]);
                        bind_local.Add(local_slot);
                        bind_placed.Add(placed);
                        bind_color.Add(path_slot_colors[s]);
                    }
                    placed = placed + 1;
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
                int placeholder_mesh_index = placeholder_mesh_index_of_chunk[chunk_of[i]];
                MultiMesh placeholder_mesh = _deco_meshes[placeholder_mesh_index];
                int placeholder_slot = placeholder_placed[chunk_of[i]];
                basis = basis.Scaled(new Vector3(engine_radius * scale, engine_height * scale, engine_radius * scale));
                Vector3 origin = new Vector3(center_x, ground_y + engine_height * scale * 0.5f, center_z);
                Color color = EDG_Placeholder.Deco_Color(tint);
                placeholder_mesh.SetInstanceTransform(placeholder_slot, new Transform3D(basis, origin));
                placeholder_mesh.SetInstanceColor(placeholder_slot, color);
                placeholder_placed[chunk_of[i]] = placeholder_slot + 1;
                _deco_type_ids[placed] = probe.Type_Id;
                _slot_instance[placed] = i;
                bind_mesh.Add(placeholder_mesh_index);
                bind_local.Add(placeholder_slot);
                bind_placed.Add(placed);
                bind_color.Add(color);
                placeholder_total = placeholder_total + 1;
                placed = placed + 1;
            }
            for (int chunk_index = 0; chunk_index < chunk_count; chunk_index = chunk_index + 1)
            {
                if (placeholder_mesh_index_of_chunk[chunk_index] < 0)
                {
                    continue;
                }
                _deco_meshes[placeholder_mesh_index_of_chunk[chunk_index]].VisibleInstanceCount = placeholder_placed[chunk_index];
            }
            _deco_placed = placed;
            _deco_bind_mesh = bind_mesh.ToArray();
            _deco_bind_local = bind_local.ToArray();
            _deco_bind_placed = bind_placed.ToArray();
            _deco_bind_color = bind_color.ToArray();
            _deco_bind_count = bind_mesh.Count;
            Apply_Deco_Colors();
            GD.Print("装饰物渲染 ｜ 实例 " + placed + "/" + count + " ｜ 模型 " + (placed - placeholder_total)
                + " ｜ 占位 " + placeholder_total + " ｜ 槽组 " + slot_group_count + " ｜ 缺失键 " + missing_counts.Count);
            foreach (KeyValuePair<string, int> pair in missing_counts)
            {
                GD.PushWarning("缺失资产 ｜ " + pair.Key + " ｜ " + missing_paths[pair.Key] + " ｜ 实例 " + pair.Value);
                EDG_Log.Add(EDG_Log.Level_Warn, "缺失资产 ｜ " + pair.Key + " ｜ " + missing_paths[pair.Key] + " ｜ 实例 " + pair.Value);
            }
        }
        /// <summary>
        /// 建一个装饰物 MultiMesh——Transform3D 格式 · 逐实例色 · 块包围盒剔除（K150 · 每块一份，AABB 按块不按全图）。
        /// </summary>
        /// <param name="count">实例数。</param>
        /// <param name="mesh">网格。</param>
        /// <param name="aabb">块包围盒（`CustomAabb`——引擎视锥剔除按它判）。</param>
        /// <returns>已配好格式的 MultiMesh。</returns>
        private MultiMesh Build_Deco_MultiMesh(int count, Mesh mesh, Aabb aabb)
        {
            MultiMesh result = new MultiMesh();
            result.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            result.UseColors = true;
            result.InstanceCount = count;
            result.VisibleInstanceCount = count;
            result.Mesh = mesh;
            result.CustomAabb = aabb;
            return result;
        }
        /// <summary>
        /// 挂一个装饰物块节点到 <see cref="_decos"/> 下并登进分块节点表——距离裁切与层开关同走这条链（K150）。
        /// </summary>
        /// <param name="mesh">该块的 MultiMesh。</param>
        /// <param name="node_name">节点名。</param>
        private void Add_Deco_Chunk_Node(MultiMesh mesh, string node_name)
        {
            MultiMeshInstance3D node = new MultiMeshInstance3D();
            node.Name = node_name;
            node.Multimesh = mesh;
            _decos.AddChild(node);
            _chunk_nodes.Add(node);
        }
        /// <summary>
        /// 实例归属的块号——按实例世界坐标除格宽得格号、再除块边长得块号（越界钳到边块）。
        /// </summary>
        /// <param name="probe">实例行（X / Y 为千分位定点 · 与 `Cell_Size` 同尺度）。</param>
        /// <param name="map">地图契约。</param>
        /// <param name="count_x">块列数。</param>
        /// <param name="count_y">块行数。</param>
        /// <returns>块号（行主序）。</returns>
        private static int Get_Instance_Chunk_Index(Instance_Row probe, I_Map map, int count_x, int count_y)
        {
            int gx = probe.X / map.Cell_Size;
            int gy = probe.Y / map.Cell_Size;
            int cx = gx / EDG_Chunk_Grid.Cells;
            int cy = gy / EDG_Chunk_Grid.Cells;
            if (cx < 0)
            {
                cx = 0;
            }
            if (cx >= count_x)
            {
                cx = count_x - 1;
            }
            if (cy < 0)
            {
                cy = 0;
            }
            if (cy >= count_y)
            {
                cy = count_y - 1;
            }
            return EDG_Chunk_Grid.Get_Index(cx, cy, count_x);
        }
        /// <summary>
        /// 装饰物分组键——（块号, 资产路径）压成一个串查表（同一块同资产共享同一组槽 MultiMesh）。
        /// </summary>
        /// <param name="path">资产路径。</param>
        /// <param name="chunk_index">块号。</param>
        /// <returns>分组键。</returns>
        private static string Make_Deco_Group_Key(string path, int chunk_index)
        {
            return chunk_index + "|" + path;
        }
        /// <summary>
        /// 取资产槽网格——读 PackedScene 实例化后把全部 MeshInstance3D 的 surface 按 material 名（槽名）分块，
        /// 每槽一张单 surface 网格（节点变换烘进顶点），失败返回 null（K154 · A 方案按槽拆 MultiMesh）。
        /// 结果按资源路径缓存，跨重建复用；材质开顶点色，逐实例色（槽基色 / 高亮 / 选中）才生效。
        /// </summary>
        /// <param name="path">资源路径（res://）；.glb 的资源路径即 .glb 本身。</param>
        /// <returns>槽名 → 单 surface 网格（Ordinal 升序）；不存在 / 加载失败 / 无网格返回 null。</returns>
        private Dictionary<string, ArrayMesh>? Load_Deco_Asset_Slot_Meshes(string path)
        {
            Dictionary<string, ArrayMesh>? cached = null;
            if (_deco_asset_slot_cache.TryGetValue(path, out cached) == true)
            {
                return cached;
            }
            if (ResourceLoader.Exists(path) == false)
            {
                return null;
            }
            PackedScene? scene = ResourceLoader.Load<PackedScene>(path);
            if (scene == null)
            {
                return null;
            }
            Node? root = scene.Instantiate();
            if (root == null)
            {
                return null;
            }
            SortedDictionary<string, SurfaceTool> tools = new SortedDictionary<string, SurfaceTool>(StringComparer.Ordinal);
            SortedDictionary<string, Material> materials = new SortedDictionary<string, Material>(StringComparer.Ordinal);
            Collect_Deco_Surfaces(root, Transform3D.Identity, tools, materials);
            root.Free();
            Dictionary<string, ArrayMesh> slot_meshes = new Dictionary<string, ArrayMesh>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, SurfaceTool> pair in tools)
            {
                ArrayMesh slot_mesh = new ArrayMesh();
                pair.Value.SetMaterial(materials[pair.Key]);
                pair.Value.Commit(slot_mesh);
                slot_meshes[pair.Key] = slot_mesh;
            }
            if (slot_meshes.Count == 0)
            {
                return null;
            }
            _deco_asset_slot_cache[path] = slot_meshes;
            return slot_meshes;
        }
        /// <summary>
        /// 槽名 → 槽基色——经色号表按默认色号查色；未登记槽名 / 色号表缺失出声并回中性灰（K154）。
        /// </summary>
        /// <param name="slot_name">槽名（GLB material 名）。</param>
        /// <returns>颜色；未登记或色号表缺失返回中性灰。</returns>
        private Color Get_Deco_Slot_Color(string slot_name)
        {
            if (_palette == null)
            {
                GD.PushWarning("色号表未载入 ｜ 槽名 " + slot_name + " ｜ 回中性灰");
                return KGV_Palette.Neutral_Color;
            }
            return _palette.Get_Slot_Color(slot_name);
        }
        /// <summary>
        /// 递归收集场景全部网格的 surface——按 material 名（槽名）分块，累乘节点变换；材质副本开顶点色。
        /// </summary>
        /// <param name="node">当前节点。</param>
        /// <param name="parent_transform">父级累乘变换。</param>
        /// <param name="tools">按槽名分块的 SurfaceTool 表（累积）。</param>
        /// <param name="materials">按槽名分块的材质表（累积）。</param>
        private static void Collect_Deco_Surfaces(Node node, Transform3D parent_transform,
            SortedDictionary<string, SurfaceTool> tools, SortedDictionary<string, Material> materials)
        {
            Transform3D local = parent_transform;
            Node3D? node3d = node as Node3D;
            if (node3d != null)
            {
                local = parent_transform * node3d.Transform;
            }
            MeshInstance3D? mesh_node = node as MeshInstance3D;
            if (mesh_node != null && mesh_node.Mesh != null)
            {
                Mesh mesh = mesh_node.Mesh;
                for (int surface = 0; surface < mesh.GetSurfaceCount(); surface = surface + 1)
                {
                    Material? material = mesh.SurfaceGetMaterial(surface);
                    string slot = string.Empty;
                    if (material != null)
                    {
                        slot = material.ResourceName;
                    }
                    SurfaceTool? tool = null;
                    if (tools.TryGetValue(slot, out tool) == false)
                    {
                        tool = new SurfaceTool();
                        tool.Begin(Mesh.PrimitiveType.Triangles);
                        tools.Add(slot, tool);
                        materials.Add(slot, Make_Deco_Material(material));
                    }
                    tool.AppendFrom(mesh, surface, local);
                }
            }
            foreach (Node child in node.GetChildren())
            {
                Collect_Deco_Surfaces(child, local, tools, materials);
            }
        }
        /// <summary>
        /// 资产材质副本——开顶点色作反照率，逐实例色（槽基色 / 高亮 / 选中）才生效；原材质为 null 时给默认材质。
        /// </summary>
        /// <param name="source">导入材质。</param>
        /// <returns>可施加实例色的材质。</returns>
        private static Material Make_Deco_Material(Material? source)
        {
            StandardMaterial3D? standard = source as StandardMaterial3D;
            StandardMaterial3D result;
            if (standard != null)
            {
                result = (StandardMaterial3D)standard.Duplicate();
            }
            else
            {
                result = new StandardMaterial3D();
            }
            result.VertexColorUseAsAlbedo = true;
            result.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
            return result;
        }
        /// <summary>
        /// 构建三层 debug 对照几何——按地图通行等级图与类型参数装配，默认全部隐藏。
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
            _terrain_grid_on = false;
            _blocks.Visible = false;
            _radii.Visible = false;
            _heights.Visible = false;
            _picks_box.Visible = false;
            _picks_cylinder.Visible = false;
            _terrain_grid.Visible = false;
            GD.Print("debug 对照层 ｜ 阻挡子格 " + _block_placed + " ｜ 地形网格 线段 " + _terrain_grid_segments
                + " ｜ 半径 " + _radius_placed + " ｜ 高度 " + _height_placed
                + " ｜ 点击盒 方柱 " + _pick_box_placed + " 圆柱 " + _pick_cylinder_placed
                + " ｜ 默认隐藏 ｜ 半径取类型参数（声明对照，非碰撞验证）");
        }
        /// <summary>
        /// 阻挡格层——事实来源 = 地图通行等级图；通行等级非自由的子格贴面（子格 4×4，双面半透明紫）。
        /// </summary>
        private void Build_Blocks()
        {
            Release_Chunk_Nodes(_blocks);
            _blocks.Mesh = null;
            I_Map? map = _map;
            if (map == null)
            {
                _block_placed = 0;
                return;
            }
            ArrayMesh?[] meshes = EDG_Debug_Shapes.Build_Block_Face_Chunk_Meshes(map, Fixed_Per_Unit, Height_Visual_Scale);
            for (int chunk_index = 0; chunk_index < meshes.Length; chunk_index = chunk_index + 1)
            {
                ArrayMesh? chunk_mesh = meshes[chunk_index];
                if (chunk_mesh == null)
                {
                    continue;
                }
                MeshInstance3D chunk_node = new MeshInstance3D();
                chunk_node.Name = "EDG_World_Blocks_Chunk_" + chunk_index;
                chunk_node.Mesh = chunk_mesh;
                Disable_Shadow(chunk_node);
                _blocks.AddChild(chunk_node);
                _chunk_nodes.Add(chunk_node);
            }
            Apply_Visibility_Range(_chunk_visible_range);
            int pass_x = map.Size_X * I_Map.Sub_Per_Cell;
            int pass_y = map.Size_Y * I_Map.Sub_Per_Cell;
            int total = 0;
            for (int sy = 0; sy < pass_y; sy = sy + 1)
            {
                for (int sx = 0; sx < pass_x; sx = sx + 1)
                {
                    if (map.Get_Pass_Level(sx, sy) != Pass_Level.Pass_Free)
                    {
                        total = total + 1;
                    }
                }
            }
            _block_placed = total;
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
                Vector3 origin = new Vector3(center_x, ground_y + EDG_Debug_Shapes.Debug_Lift + EDG_Debug_Shapes.Radius_Lift, center_z);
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
                Vector3 origin = new Vector3(center_x, ground_y + EDG_Debug_Shapes.Debug_Lift + engine_height * scale * 0.5f, center_z);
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
            MultiMesh hover_box_mesh = new MultiMesh();
            hover_box_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            hover_box_mesh.Mesh = _hover_box_mesh;
            hover_box_mesh.CustomAabb = Build_Bounds();
            hover_box_mesh.InstanceCount = count;
            _pick_hover_box.Multimesh = hover_box_mesh;
            _pick_hover_box.Visible = false;
            MultiMesh hover_cylinder_mesh = new MultiMesh();
            hover_cylinder_mesh.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            hover_cylinder_mesh.Mesh = _hover_cylinder_mesh;
            hover_cylinder_mesh.CustomAabb = Build_Bounds();
            hover_cylinder_mesh.InstanceCount = count;
            _pick_hover_cylinder.Multimesh = hover_cylinder_mesh;
            _pick_hover_cylinder.Visible = false;
            _hover_instances = Array.Empty<int>();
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
            if (instance_index < 0)
            {
                Set_Hover_Instances(Array.Empty<int>());
                return;
            }
            Set_Hover_Instances(new int[] { instance_index });
        }
        /// <summary>
        /// 预选（hover）实例集合——框选拉框时为框内命中集；空数组即清预选。
        /// </summary>
        /// <param name="instance_indices">模型实例序号数组（空数组 = 清预选）。</param>
        public void Set_Hover_Instances(int[] instance_indices)
        {
            int[] valid = new int[instance_indices.Length];
            int count = 0;
            for (int i = 0; i < instance_indices.Length; i = i + 1)
            {
                int instance = instance_indices[i];
                if (instance < 0 || instance >= _pick_transform_of_instance.Length)
                {
                    continue;
                }
                bool exists = false;
                for (int j = 0; j < count; j = j + 1)
                {
                    if (valid[j] == instance)
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists == true)
                {
                    continue;
                }
                valid[count] = instance;
                count = count + 1;
            }
            bool same = count == _hover_instances.Length;
            if (same == true)
            {
                for (int i = 0; i < count; i = i + 1)
                {
                    if (valid[i] != _hover_instances[i])
                    {
                        same = false;
                        break;
                    }
                }
            }
            if (same == true)
            {
                return;
            }
            int[] hover = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                hover[i] = valid[i];
            }
            _hover_instances = hover;
            _hover_blink_time = 0.0;
            Apply_Hover_Overlay();
        }
        /// <summary>
        /// 当前预选（hover）实例的模型序号——恰一个预选时返回它，多选或未选返回 -1。
        /// </summary>
        /// <returns>模型实例序号。</returns>
        public int Get_Hover_Instance()
        {
            if (_hover_instances.Length == 1)
            {
                return _hover_instances[0];
            }
            return -1;
        }
        /// <summary>
        /// hover 渐变——每帧推进计时并按三角波插值覆盖层材质色（红 → 黄 → 红，一圈 2 × Hover_Blink_Period）。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        private void Update_Hover_Blink(double delta)
        {
            if (_hover_instances.Length == 0)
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
            if (_hover_instances.Length == 0 || _picks_on == false)
            {
                _pick_hover_box.Visible = false;
                _pick_hover_cylinder.Visible = false;
                return;
            }
            MultiMesh? box_mesh = _pick_hover_box.Multimesh;
            MultiMesh? cylinder_mesh = _pick_hover_cylinder.Multimesh;
            if (box_mesh == null || cylinder_mesh == null)
            {
                return;
            }
            int box_placed = 0;
            int cylinder_placed = 0;
            for (int i = 0; i < _hover_instances.Length; i = i + 1)
            {
                int instance = _hover_instances[i];
                if (_pick_cylinder_of_instance[instance] == true)
                {
                    cylinder_mesh.SetInstanceTransform(cylinder_placed, _pick_transform_of_instance[instance]);
                    cylinder_placed = cylinder_placed + 1;
                }
                else
                {
                    box_mesh.SetInstanceTransform(box_placed, _pick_transform_of_instance[instance]);
                    box_placed = box_placed + 1;
                }
            }
            box_mesh.VisibleInstanceCount = box_placed;
            cylinder_mesh.VisibleInstanceCount = cylinder_placed;
            _pick_hover_box.Visible = box_placed > 0;
            _pick_hover_cylinder.Visible = cylinder_placed > 0;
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
        /// <summary>设置六层可见态——命令行初态与界面勾选走同一出口；界面侧按地形组（地形网格 / 阻挡格）与非地形总开关（装饰物实例 + 半径 + 高度 + 点击盒）驱动。</summary>
        /// <param name="blocks">阻挡格层。</param>
        /// <param name="radii">半径圆柱层。</param>
        /// <param name="heights">高度线框层。</param>
        /// <param name="picks">点击盒线框层（方柱与圆柱两节点同开同关）。</param>
        /// <param name="terrain">地形网格线层。</param>
        /// <param name="decos">装饰物实例可见态（非地形总开关同开同关）。</param>
        public void Set_Debug_Layers(bool blocks, bool radii, bool heights, bool picks, bool terrain, bool decos)
        {
            _blocks_on = blocks;
            _radii_on = radii;
            _heights_on = heights;
            _picks_on = picks;
            _terrain_grid_on = terrain;
            _decos_on = decos;
            _blocks.Visible = blocks;
            _radii.Visible = radii;
            _heights.Visible = heights;
            _picks_box.Visible = picks;
            _picks_cylinder.Visible = picks;
            _terrain_grid.Visible = terrain;
            _decos.Visible = decos;
            Apply_Hover_Overlay();
        }
        /// <summary>
        /// 六层当前可见态——冒烟断言读它，与节点 Visible 双面核对。
        /// </summary>
        /// <returns>六层可见态。</returns>
        public (bool Blocks, bool Radii, bool Heights, bool Picks, bool Terrain, bool Decos) Get_Debug_Visible()
        {
            return (_blocks_on, _radii_on, _heights_on, _picks_on, _terrain_grid_on, _decos_on);
        }
        /// <summary>
        /// 地形网格线段数——冒烟据此断言网格层有内容。
        /// </summary>
        /// <returns>线段总数。</returns>
        public int Get_Terrain_Grid_Segments()
        {
            return _terrain_grid_segments;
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
        /// 高亮某类型的全部摆放实例——其余实例恢复槽基色；返回命中的实例数（0 即该类型无摆放实例）。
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
        /// 清除类型高亮——全部实例恢复槽基色（占位柱回 tint 色）。
        /// </summary>
        public void Clear_Highlight()
        {
            _highlight_type = 0;
            Apply_Deco_Colors();
        }
        /// <summary>
        /// 按当前高亮 / 选中重刷实例颜色——选中取 <see cref="EDG_Colors.Selected"/>、高亮取 <see cref="EDG_Colors.Highlight"/>
        /// （整值替换，不乘槽基色），其余回该绑定的槽基色（K154 · 绑定表）。
        /// </summary>
        private void Apply_Deco_Colors()
        {
            for (int b = 0; b < _deco_bind_count; b = b + 1)
            {
                int placed = _deco_bind_placed[b];
                Color color = _deco_bind_color[b];
                if (_slot_instance.Length > placed && Contains_Selected(_slot_instance[placed]) == true)
                {
                    color = EDG_Colors.Selected;
                }
                else if (_highlight_type != 0 && _deco_type_ids[placed] == _highlight_type)
                {
                    color = EDG_Colors.Highlight;
                }
                int mesh_index = _deco_bind_mesh[b];
                if (mesh_index < 0 || mesh_index >= _deco_meshes.Count)
                {
                    continue;
                }
                _deco_meshes[mesh_index].SetInstanceColor(_deco_bind_local[b], color);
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
        /// 屏幕点取当前层的采样中心——Pass 回子格下标 · Terrain 回格下标 · Height 回最近顶点下标（采样点口径 → docs/editor.md §14.2）。
        /// 未命中不出声（点在空处是常态）。
        /// </summary>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <param name="layer">属性层（决定采样点阵单位：子格 / 格 / 顶点）。</param>
        /// <param name="sample_x">输出——采样点 X 下标（按层解释）。</param>
        /// <param name="sample_y">输出——采样点 Y 下标（按层解释）。</param>
        /// <returns>命中返回 true。</returns>
        public bool Pick_Sample_At(Vector2 screen_position, ED_Map_Layer layer, out int sample_x, out int sample_y)
        {
            sample_x = 0;
            sample_y = 0;
            EDG_Pick_Result result = Pick_From_Screen(screen_position);
            if (result.Hit == false)
            {
                return false;
            }
            if (layer == ED_Map_Layer.Pass)
            {
                sample_x = result.Sub_X;
                sample_y = result.Sub_Y;
                return true;
            }
            if (layer == ED_Map_Layer.Height)
            {
                I_Map? map = _map;
                if (map == null)
                {
                    return false;
                }
                float cell = (float)map.Cell_Size / Fixed_Per_Unit;
                float local_x = (result.World_Position.X + _half_x) / cell;
                float local_y = (result.World_Position.Z + _half_y) / cell;
                sample_x = Clamp_Vertex(Floor_To_Int(local_x + 0.5f), map.Size_X);
                sample_y = Clamp_Vertex(Floor_To_Int(local_y + 0.5f), map.Size_Y);
                return true;
            }
            sample_x = result.Grid_X;
            sample_y = result.Grid_Y;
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
            Set_Debug_Layers(_blocks_on, _radii_on, _heights_on, _picks_on, _terrain_grid_on, _decos_on);
        }
        /// <summary>
        /// 选中一组实例——选中色优先于类型高亮；返回渲染面可见的选中数。
        /// </summary>
        /// <param name="instance_indices">模型实例序号数组（空数组 = 清选中）。</param>
        /// <returns>渲染面可见的选中数。</returns>
        public int Set_Selected_Instances(int[] instance_indices)
        {
            int[] copy = new int[instance_indices.Length];
            for (int i = 0; i < instance_indices.Length; i = i + 1)
            {
                copy[i] = instance_indices[i];
            }
            _selected_instances = copy;
            Apply_Deco_Colors();
            int visible = 0;
            for (int i = 0; i < _deco_placed; i = i + 1)
            {
                if (Contains_Selected(_slot_instance[i]) == true)
                {
                    visible = visible + 1;
                }
            }
            return visible;
        }
        /// <summary>
        /// 清除选中实例——全部实例回到类型高亮或原色。
        /// </summary>
        public void Clear_Selected_Instances()
        {
            _selected_instances = Array.Empty<int>();
            Apply_Deco_Colors();
        }
        /// <summary>
        /// 当前选中实例序号数组的副本——冒烟与控制器读它。
        /// </summary>
        /// <returns>模型实例序号数组（空数组 = 无选中）。</returns>
        public int[] Get_Selected_Instances()
        {
            int[] copy = new int[_selected_instances.Length];
            for (int i = 0; i < _selected_instances.Length; i = i + 1)
            {
                copy[i] = _selected_instances[i];
            }
            return copy;
        }
        /// <summary>
        /// 某实例序号是否在选中集内。
        /// </summary>
        /// <param name="instance_index">模型实例序号。</param>
        /// <returns>在选中集内为 true。</returns>
        public bool Contains_Selected(int instance_index)
        {
            for (int i = 0; i < _selected_instances.Length; i = i + 1)
            {
                if (_selected_instances[i] == instance_index)
                {
                    return true;
                }
            }
            return false;
        }
        /// <summary>
        /// 选中单个实例——单选入口（-1 = 清选中）；多选用 Set_Selected_Instances。
        /// </summary>
        /// <param name="instance_index">模型实例序号（-1 = 清选中）。</param>
        /// <returns>渲染面可见返回 true。</returns>
        public bool Set_Selected_Instance(int instance_index)
        {
            if (instance_index < 0)
            {
                Clear_Selected_Instances();
                return false;
            }
            return Set_Selected_Instances(new int[] { instance_index }) > 0;
        }
        /// <summary>
        /// 清除选中实例——单选入口的清除。
        /// </summary>
        public void Clear_Selected_Instance()
        {
            Clear_Selected_Instances();
        }
        /// <summary>
        /// 当前单选实例序号——恰一个选中时返回它，多选或未选返回 -1。
        /// </summary>
        /// <returns>模型实例序号（-1 = 非单选态）。</returns>
        public int Get_Selected_Instance()
        {
            if (_selected_instances.Length == 1)
            {
                return _selected_instances[0];
            }
            return -1;
        }
        /// <summary>
        /// 框选查询——屏幕矩形与点击盒底面屏幕包围矩形相交的实例序号写入缓冲。
        /// 只读点击盒表（`_pick_boxes`），不读任何其他单位数据。
        /// </summary>
        /// <param name="screen">屏幕矩形（负宽高自动规整）。</param>
        /// <param name="instance_indices">输出缓冲——模型实例序号；长度即容量上限。</param>
        /// <returns>写入数量；容量不足即停。</returns>
        public int Box_Select_At(Rect2 screen, Span<int> instance_indices)
        {
            if (_camera == null || _pick_box_count <= 0 || instance_indices.Length == 0)
            {
                return 0;
            }
            ReadOnlySpan<KGV_Pick_Box> boxes = new ReadOnlySpan<KGV_Pick_Box>(_pick_boxes, 0, _pick_box_count);
            int count = KGV_Pick_Query.Box_Select(_camera, screen, boxes, instance_indices);
            for (int i = 0; i < count; i = i + 1)
            {
                instance_indices[i] = instance_indices[i] - 1;
            }
            return count;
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

        /// <summary>
        /// 配全局光照——主光（固定方向 · 开阴影）与环境（背景色 + 环境光 + tonemap）（K162）；
        /// 阴影最大距离按地图长边 × 1.5（下限 50 米）；昼夜对角度的影响后续再说。
        /// </summary>
        private void Build_Lighting()
        {
            _light.RotationDegrees = new Vector3(Light_Pitch, Light_Yaw, 0.0f);
            _light.LightColor = Light_Color;
            _light.LightEnergy = Light_Energy;
            _light.ShadowEnabled = true;
            float longest = _world_x;
            if (_world_y > longest)
            {
                longest = _world_y;
            }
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
            GD.Print("全局光照 ｜ 主光 " + Light_Pitch + "/" + Light_Yaw + " ｜ 能量 " + Light_Energy
                + " ｜ 阴影距离 " + shadow_distance.ToString("0.##") + " ｜ 环境光 " + Ambient_Energy);
        }

        /// <summary>
        /// 配地形贴图面——按 docs/art-asset-spec.md §八 的角形图集规则由地图地形层重建（K106）；
        /// 缺贴图的地形层跳过并逐条出声。
        /// </summary>
        /// <param name="map">地图契约。</param>
        private void Build_Terrain_Surface(I_Map map)
        {
            Release_Chunk_Nodes(_terrain_surface);
            _terrain_surface.Mesh = null;
            int[] quad_counts;
            ArrayMesh?[] meshes = EDG_Terrain_Surface.Build_Chunk_Meshes(map, Fixed_Per_Unit, Height_Visual_Scale, out quad_counts);
            _terrain_quad_count = 0;
            HashSet<string> surface_kinds = new HashSet<string>(StringComparer.Ordinal);
            for (int chunk_index = 0; chunk_index < meshes.Length; chunk_index = chunk_index + 1)
            {
                _terrain_quad_count = _terrain_quad_count + quad_counts[chunk_index];
                ArrayMesh? chunk_mesh = meshes[chunk_index];
                if (chunk_mesh == null)
                {
                    continue;
                }
                for (int surface = 0; surface < chunk_mesh.GetSurfaceCount(); surface = surface + 1)
                {
                    StandardMaterial3D? material = chunk_mesh.SurfaceGetMaterial(surface) as StandardMaterial3D;
                    if (material == null || material.AlbedoTexture == null)
                    {
                        continue;
                    }
                    string kind = material.AlbedoTexture.ResourcePath + "|"
                        + (material.Transparency == BaseMaterial3D.TransparencyEnum.Alpha ? "o" : "b");
                    surface_kinds.Add(kind);
                }
                MeshInstance3D chunk_node = new MeshInstance3D();
                chunk_node.Name = "EDG_World_Terrain_Surface_Chunk_" + chunk_index;
                chunk_node.Mesh = chunk_mesh;
                _terrain_surface.AddChild(chunk_node);
                _chunk_nodes.Add(chunk_node);
            }
            _terrain_surface_count = surface_kinds.Count;
            Apply_Visibility_Range(_chunk_visible_range);
            int absent = 0;
            for (int terrain_id = 1; terrain_id <= map.Terrain_Count; terrain_id = terrain_id + 1)
            {
                string terrain_key = map.Get_Terrain_Key(terrain_id);
                if (string.IsNullOrEmpty(terrain_key) == true)
                {
                    continue;
                }
                string path = EDG_Terrain_Surface.Get_Texture_Path(terrain_key);
                if (ResourceLoader.Exists(path) == false)
                {
                    absent = absent + 1;
                    GD.PushWarning("地形贴图缺失 ｜ " + terrain_key + " ｜ " + path);
                }
            }
            _terrain_texture_absent_count = absent;
            GD.Print("地形贴图 ｜ 层 " + _terrain_surface_count + " ｜ 面片 " + _terrain_quad_count + " ｜ 缺贴图 " + _terrain_texture_absent_count);
        }

        /// <summary>
        /// 地形贴图面面片总数（底 + 叠）——冒烟断言读。
        /// </summary>
        /// <returns>面片数。</returns>
        public int Get_Terrain_Quad_Count()
        {
            return _terrain_quad_count;
        }

        /// <summary>
        /// 地形贴图面 surface 数（底层不透明 + 叠层透明各占一 · 每层最多两个）——冒烟断言读。
        /// </summary>
        /// <returns>层数。</returns>
        public int Get_Terrain_Surface_Count()
        {
            return _terrain_surface_count;
        }

        /// <summary>
        /// 缺贴图的地形层数——冒烟断言读。
        /// </summary>
        /// <returns>缺贴图层数。</returns>
        public int Get_Terrain_Texture_Absent_Count()
        {
            return _terrain_texture_absent_count;
        }
    }
}
