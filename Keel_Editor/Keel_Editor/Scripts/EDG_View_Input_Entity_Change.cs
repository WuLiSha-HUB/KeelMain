using System;
using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 左键处理器·实体编辑——点选实例 / 点格 / 拖拽移动 / 长按框选 + hover 预选（K108 行为原样）。
    /// 一个模式一个实例；切模式即换处理器（口径 → docs/editor-ui.md §六）。
    /// </summary>
    public sealed class EDG_View_Input_Entity_Change : EDG_View_Input_Handler
    {
        /// <summary>
        /// 视口——拾取 / 悬停 / 选中判定经它取。
        /// </summary>
        private readonly EDG_World _world;

        /// <summary>
        /// 拉框覆盖层——拉框态画矩形。
        /// </summary>
        private readonly EDG_View_Box_Overlay _overlay;

        /// <summary>
        /// 框选结束回调——由路由器转发给 EDG_Main。
        /// </summary>
        private readonly Action<int[]>? _box_selected;

        /// <summary>
        /// 格点击回调。
        /// </summary>
        private readonly Action<int, int>? _cell_clicked;

        /// <summary>
        /// 格拖拽结束回调。
        /// </summary>
        private readonly Action<int, int>? _cell_drag_end;

        /// <summary>
        /// 实例点击回调。
        /// </summary>
        private readonly Action<int>? _instance_clicked;

        /// <summary>
        /// 点击与拖拽的分界（像素）——位移小于它即点击。
        /// </summary>
        public const float Left_Drag_Threshold = 4.0f;

        /// <summary>
        /// 左键按住转框选的时长阈值（秒）。
        /// </summary>
        public const double Left_Box_Hold_Threshold = 0.25;

        /// <summary>
        /// 左键是否按下中。
        /// </summary>
        private bool _left_down;

        /// <summary>
        /// 左键按下时的屏幕位置——点击的格取按下点，拖拽的格取松手点。
        /// </summary>
        private Vector2 _left_down_position;

        /// <summary>
        /// 左键按下的时刻（毫秒）——长按转框选的计时起点。
        /// </summary>
        private ulong _left_down_msec;

        /// <summary>
        /// 是否处于拉框态——按下超阈值后为 true，松手即框选。
        /// </summary>
        private bool _box_dragging;

        /// <summary>
        /// 鼠标当前屏幕位置——拉框矩形随它更新。
        /// </summary>
        private Vector2 _mouse_position;

        /// <summary>
        /// 按下点落在已选中点击盒上——长按门禁（按下时判一次），成立则长按不转拉框。
        /// </summary>
        private bool _box_blocked;

        /// <summary>
        /// 框选输出缓冲——实例序号，按需增长，复用不重分配。
        /// </summary>
        private int[] _box_select_buffer = Array.Empty<int>();

        /// <summary>
        /// 构造实体编辑左键处理器。
        /// </summary>
        /// <param name="world">视口。</param>
        /// <param name="overlay">拉框覆盖层。</param>
        /// <param name="box_selected">框选结束回调。</param>
        /// <param name="cell_clicked">格点击回调。</param>
        /// <param name="cell_drag_end">格拖拽结束回调。</param>
        /// <param name="instance_clicked">实例点击回调。</param>
        public EDG_View_Input_Entity_Change(EDG_World world, EDG_View_Box_Overlay overlay,
            Action<int[]>? box_selected, Action<int, int>? cell_clicked,
            Action<int, int>? cell_drag_end, Action<int>? instance_clicked)
        {
            _world = world;
            _overlay = overlay;
            _box_selected = box_selected;
            _cell_clicked = cell_clicked;
            _cell_drag_end = cell_drag_end;
            _instance_clicked = instance_clicked;
        }

        /// <summary>
        /// 左键按下——记按下点与时刻，并做门禁判定（按下点是否落在已选中点击盒上）。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public override void On_Left_Press(Vector2 screen, ulong now_msec)
        {
            _left_down = true;
            _left_down_position = screen;
            _mouse_position = screen;
            _left_down_msec = now_msec;
            _box_dragging = false;
            int hit = _world.Pick_Instance_At(screen);
            _box_blocked = hit >= 0 && _world.Contains_Selected(hit) == true;
        }

        /// <summary>
        /// 左键抬起——拉框态即收框选 · 门禁成立且超时或超阈即收拖拽 · 超阈即收拖拽 · 其余走点击（实例 → 格）。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public override void On_Left_Release(Vector2 screen, ulong now_msec)
        {
            if (_left_down == false)
            {
                return;
            }
            _left_down = false;
            if (_box_dragging == true)
            {
                Finish_Box_Select(screen);
                return;
            }
            bool dragged = _left_down_position.DistanceTo(screen) > Left_Drag_Threshold;
            bool held = now_msec >= _left_down_msec && now_msec - _left_down_msec >= (ulong)(Left_Box_Hold_Threshold * 1000.0);
            if (_box_blocked == true)
            {
                if (dragged == true || held == true)
                {
                    Finish_Drag_Move(screen);
                    return;
                }
            }
            else if (dragged == true)
            {
                Finish_Drag_Move(screen);
                return;
            }
            int hit_instance = _world.Pick_Instance_At(_left_down_position);
            if (hit_instance >= 0)
            {
                Action<int>? instance_handler = _instance_clicked;
                if (instance_handler != null)
                {
                    instance_handler(hit_instance);
                }
                return;
            }
            int grid_x = 0;
            int grid_y = 0;
            if (_world.Pick_Cell_At(_left_down_position, out grid_x, out grid_y) == false)
            {
                return;
            }
            Action<int, int>? click_handler = _cell_clicked;
            if (click_handler != null)
            {
                click_handler(grid_x, grid_y);
            }
        }

        /// <summary>
        /// 鼠标移动——拉框态随动更新矩形与框内预选；否则悬停预选光标下的实例。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        public override void On_Mouse_Move(Vector2 screen)
        {
            _mouse_position = screen;
            if (_box_dragging == true)
            {
                Rect2 drag_box = new Rect2(_left_down_position, screen - _left_down_position).Abs();
                _overlay.Set_Box(drag_box);
                Apply_Box_Hover(drag_box);
                return;
            }
            _world.Set_Hover_Instance(_world.Pick_Instance_At(screen));
        }

        /// <summary>
        /// 帧推进——按下未转拉框、且按下点不落在已选中点击盒上，按住达阈值即入拉框。
        /// </summary>
        /// <param name="now_msec">当前时刻（毫秒）。</param>
        public override void On_Tick(ulong now_msec)
        {
            if (_left_down == false || _box_dragging == true || _box_blocked == true)
            {
                return;
            }
            if (now_msec < _left_down_msec)
            {
                return;
            }
            if (now_msec - _left_down_msec < (ulong)(Left_Box_Hold_Threshold * 1000.0))
            {
                return;
            }
            _box_dragging = true;
            Rect2 hold_box = new Rect2(_left_down_position, _mouse_position - _left_down_position).Abs();
            _overlay.Set_Box(hold_box);
            Apply_Box_Hover(hold_box);
        }

        /// <summary>
        /// 失活——清按下 / 拉框 / 门禁中间态并撤拉框覆盖层。
        /// </summary>
        public override void On_Deactivate()
        {
            _left_down = false;
            _box_dragging = false;
            _box_blocked = false;
            _overlay.Clear_Box();
        }

        /// <summary>
        /// 是否处于拉框态——冒烟读它。
        /// </summary>
        /// <returns>拉框中返回 true。</returns>
        public override bool Get_Box_Dragging()
        {
            return _box_dragging;
        }

        /// <summary>
        /// 按下点是否落在已选中点击盒上——长按门禁态，冒烟读它。
        /// </summary>
        /// <returns>门禁成立返回 true。</returns>
        public override bool Get_Box_Blocked()
        {
            return _box_blocked;
        }

        /// <summary>
        /// 收框选——拉框矩形与点击盒底面屏幕包围矩形相交的实例序号发框选回调；未命中同样发空数组。
        /// </summary>
        /// <param name="screen">松手点屏幕坐标（像素）。</param>
        private void Finish_Box_Select(Vector2 screen)
        {
            _box_dragging = false;
            _overlay.Clear_Box();
            Rect2 rect = new Rect2(_left_down_position, screen - _left_down_position).Abs();
            int count = Box_Select(rect);
            int[] selected = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                selected[i] = _box_select_buffer[i];
            }
            Action<int[]>? handler = _box_selected;
            if (handler != null)
            {
                handler(selected);
            }
            _world.Set_Hover_Instance(_world.Pick_Instance_At(screen));
        }

        /// <summary>
        /// 收拖拽——松手处取格坐标并发格拖拽结束回调。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        private void Finish_Drag_Move(Vector2 screen)
        {
            int grid_x = 0;
            int grid_y = 0;
            if (_world.Pick_Cell_At(screen, out grid_x, out grid_y) == false)
            {
                return;
            }
            Action<int, int>? drag_handler = _cell_drag_end;
            if (drag_handler != null)
            {
                drag_handler(grid_x, grid_y);
            }
        }

        /// <summary>
        /// 拉框预选——把框内命中的点击盒设为当前预选集（黄框渐变同 hover 效果）。
        /// </summary>
        /// <param name="box">屏幕矩形（已规整）。</param>
        private void Apply_Box_Hover(Rect2 box)
        {
            int count = Box_Select(box);
            int[] hover = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                hover[i] = _box_select_buffer[i];
            }
            _world.Set_Hover_Instances(hover);
        }

        /// <summary>
        /// 框选查询——缓冲按需增长：写满即翻倍重查，调用方读到的数量即全量。
        /// </summary>
        /// <param name="box">屏幕矩形（已规整）。</param>
        /// <returns>命中数量；结果在 <see cref="_box_select_buffer"/> 前 count 项。</returns>
        private int Box_Select(Rect2 box)
        {
            if (_box_select_buffer.Length == 0)
            {
                _box_select_buffer = new int[16];
            }
            int count = _world.Box_Select_At(box, _box_select_buffer);
            while (count >= _box_select_buffer.Length)
            {
                _box_select_buffer = new int[_box_select_buffer.Length * 2];
                count = _world.Box_Select_At(box, _box_select_buffer);
            }
            return count;
        }
    }
}
