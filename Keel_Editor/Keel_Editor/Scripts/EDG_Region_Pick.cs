using Godot;
using Keel_Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 拾取读数区（K64）——鼠标所指格的四项读数：格坐标 / 地形号 / 通行 / 顶点高度。
    /// 每帧只比鼠标位置，位置变了才重算；读数一律来自 <see cref="EDG_World.Pick_From_Screen"/>
    /// （即 `I_Map` 直读），本区不做任何插值与推测。未命中显示「[无]」，不假装有读数。
    /// </summary>
    public partial class EDG_Region_Pick : EDG_Region
    {
        /// <summary>
        /// 视口——拾取射线与高度场都在那里。
        /// </summary>
        private EDG_World? _world;

        /// <summary>
        /// 读数文本节点（tscn 预置）。
        /// </summary>
        private Label _text = null!;

        /// <summary>
        /// 上次拾取时的鼠标位置——相同则跳过重算。
        /// </summary>
        private Vector2 _last_mouse = new Vector2(-1.0f, -1.0f);

        /// <summary>
        /// 进入场景树：取读数文本节点，初始显示为空。
        /// </summary>
        public override void _Ready()
        {
            _text = GetNode<Label>("EDG_Pick_Text");
            _text.Text = "拾取：[无]";
        }

        /// <summary>
        /// 绑定视口——由根节点在视口配置完成后注入。
        /// </summary>
        /// <param name="world">编辑器视口。</param>
        public void Bind_World(EDG_World world)
        {
            _world = world;
        }

        /// <summary>
        /// 每帧检查鼠标位置——变了才重算拾取（不动就不算，避免每帧 512 步射线）。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            if (_world == null)
            {
                return;
            }
            Vector2 mouse = GetViewport().GetMousePosition();
            if (mouse == _last_mouse)
            {
                return;
            }
            _last_mouse = mouse;
            Refresh_Pick(mouse);
        }

        /// <summary>
        /// 按屏幕点刷新读数——鼠标与冒烟共用同一条出口。
        /// </summary>
        /// <param name="screen_position">屏幕坐标（像素）。</param>
        /// <returns>本次拾取结果。</returns>
        public KGV_Grid_Pick_Result Refresh_Pick(Vector2 screen_position)
        {
            if (_world == null)
            {
                return KGV_Grid_Pick_Result.Miss;
            }
            KGV_Grid_Pick_Result result = _world.Pick_From_Screen(screen_position);
            if (result.Hit == false)
            {
                _text.Text = "拾取：[无]";
                return result;
            }
            string passing = "自由";
            if (result.Pass == (int)Pass_Level.Block_Walk)
            {
                passing = "不可步行";
            }
            if (result.Pass == (int)Pass_Level.Block_Fly)
            {
                passing = "不可飞行";
            }
            if (result.Pass == (int)Pass_Level.Block_Exist)
            {
                passing = "不可存在";
            }
            _text.Text = "格(" + result.Grid_X + "," + result.Grid_Y + ") 子格(" + result.Sub_X + "," + result.Sub_Y
                + ") · 地形 " + result.Terrain_Id
                + " · " + passing + " · 高度 " + result.Vertex_Height;
            return result;
        }
    }
}
