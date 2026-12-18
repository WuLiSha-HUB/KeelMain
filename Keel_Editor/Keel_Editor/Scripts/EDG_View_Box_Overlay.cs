using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 拉框覆盖层——RTS 框选的屏幕空间矩形，只在拉框态可见（K86）。
    /// 节点树由 Main.tscn 声明；矩形由 EDG_World 以视口坐标给入，本类只负责换算与画。
    /// </summary>
    public partial class EDG_View_Box_Overlay : Control
    {
        /// <summary>
        /// 当前拉框矩形（本控件本地坐标）——_shown 为 false 时不画。
        /// </summary>
        private Rect2 _box;

        /// <summary>
        /// 是否处于拉框态。
        /// </summary>
        private bool _shown;

        /// <summary>
        /// 设置拉框矩形——视口坐标给入，减去本控件全局原点转本地并重绘。
        /// </summary>
        /// <param name="screen_rect">屏幕矩形（视口坐标，已规整）。</param>
        public void Set_Box(Rect2 screen_rect)
        {
            Vector2 origin = GetGlobalRect().Position;
            _box = new Rect2(screen_rect.Position - origin, screen_rect.Size);
            _shown = true;
            QueueRedraw();
        }

        /// <summary>
        /// 结束拉框——隐藏矩形并重绘。
        /// </summary>
        public void Clear_Box()
        {
            if (_shown == false)
            {
                return;
            }
            _shown = false;
            QueueRedraw();
        }

        /// <summary>
        /// 画拉框——边框取 EDG_Colors.Box_Select，内部同色半透明填充。
        /// </summary>
        public override void _Draw()
        {
            if (_shown == false)
            {
                return;
            }
            Color fill = EDG_Colors.Box_Select;
            fill.A = 0.15f;
            DrawRect(_box, fill, true);
            DrawRect(_box, EDG_Colors.Box_Select, false, 1.5f);
        }
    }
}
