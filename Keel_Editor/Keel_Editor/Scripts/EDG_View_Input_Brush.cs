using System;
using Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 左键处理器·地形刷——左键按下即一笔 · 拖拽每进新格一笔 · 松手不补写；鼠标移动时 hover 高亮一格（K114）。
    /// 一笔 = 一次提交（订阅回调一次）——落盘在阶段 2 接入，本阶段回调消费方是冒烟计数。
    /// 口径 → docs/editor-ui.md §六 地形刷模式。
    /// </summary>
    public sealed class EDG_View_Input_Brush : EDG_View_Input_Handler
    {
        /// <summary>
        /// 视口——格拾取与地图契约经它取。
        /// </summary>
        private readonly EDG_World _world;

        /// <summary>
        /// 笔刷预览浮层——hover 高亮一格。
        /// </summary>
        private readonly EDG_View_Brush_Overlay _overlay;

        /// <summary>
        /// 一笔提交回调——参数为格坐标（gx, gy）；一笔触发一次。
        /// </summary>
        private readonly Action<int, int>? _stroke_committed;

        /// <summary>
        /// 左键是否按下中。
        /// </summary>
        private bool _left_down;

        /// <summary>
        /// 上一笔的格 X——拖拽去重用。
        /// </summary>
        private int _last_grid_x;

        /// <summary>
        /// 上一笔的格 Y——拖拽去重用。
        /// </summary>
        private int _last_grid_y;

        /// <summary>
        /// 是否已有上一笔——首笔不去重。
        /// </summary>
        private bool _has_last_cell;

        /// <summary>
        /// 已提交笔数——冒烟读它，与回调次数对账（落盘次数 == 笔数）。
        /// </summary>
        private int _stroke_count;

        /// <summary>
        /// 构造地形刷左键处理器。
        /// </summary>
        /// <param name="world">视口。</param>
        /// <param name="overlay">笔刷预览浮层。</param>
        /// <param name="stroke_committed">一笔提交回调。</param>
        public EDG_View_Input_Brush(EDG_World world, EDG_View_Brush_Overlay overlay, Action<int, int>? stroke_committed)
        {
            _world = world;
            _overlay = overlay;
            _stroke_committed = stroke_committed;
        }

        /// <summary>
        /// 左键按下——按下点所在的格即一笔（形状默认 point）；图外落点出声且不成笔。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Left_Press(Vector2 screen, ulong now_msec)
        {
            _left_down = true;
            int grid_x = 0;
            int grid_y = 0;
            if (_world.Pick_Cell_At(screen, out grid_x, out grid_y) == false)
            {
                GD.PushWarning("地形刷 ｜ 图外落点已拒绝（按下）");
                Update_Hover(screen);
                return;
            }
            Commit_Stroke(grid_x, grid_y);
            Update_Hover(screen);
        }

        /// <summary>
        /// 左键抬起——只清按下态（松手不补写），并刷新 hover。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Left_Release(Vector2 screen, ulong now_msec)
        {
            _left_down = false;
            _has_last_cell = false;
            Update_Hover(screen);
        }

        /// <summary>
        /// 鼠标移动——刷新 hover 一格高亮；按下中且落进新格即成一笔（同格不重复）。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        public override void On_Mouse_Move(Vector2 screen)
        {
            Update_Hover(screen);
            if (_left_down == false)
            {
                return;
            }
            int grid_x = 0;
            int grid_y = 0;
            if (_world.Pick_Cell_At(screen, out grid_x, out grid_y) == false)
            {
                return;
            }
            if (_has_last_cell == true && grid_x == _last_grid_x && grid_y == _last_grid_y)
            {
                return;
            }
            Commit_Stroke(grid_x, grid_y);
        }

        /// <summary>
        /// 帧推进——地形刷无计时门禁（无长按转框选），空实现。
        /// </summary>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Tick(ulong now_msec)
        {
        }

        /// <summary>
        /// 失活——清按下态与上一笔并撤 hover 高亮。
        /// </summary>
        public override void On_Deactivate()
        {
            _left_down = false;
            _has_last_cell = false;
            _overlay.Clear_Cells();
        }

        /// <summary>
        /// 是否处于拉框态——地形刷无拉框，恒 false。
        /// </summary>
        /// <returns>恒 false。</returns>
        public override bool Get_Box_Dragging()
        {
            return false;
        }

        /// <summary>
        /// 按下点是否落在已选中点击盒上——地形刷无此门禁，恒 false。
        /// </summary>
        /// <returns>恒 false。</returns>
        public override bool Get_Box_Blocked()
        {
            return false;
        }

        /// <summary>
        /// 已提交笔数——冒烟判据「落盘次数 == 笔数」读它。
        /// </summary>
        /// <returns>笔数。</returns>
        public int Get_Stroke_Count()
        {
            return _stroke_count;
        }

        /// <summary>
        /// 提交一笔——计数 + 去重登记 + 回调 + hover 高亮该格。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        private void Commit_Stroke(int grid_x, int grid_y)
        {
            _stroke_count = _stroke_count + 1;
            _has_last_cell = true;
            _last_grid_x = grid_x;
            _last_grid_y = grid_y;
            Action<int, int>? handler = _stroke_committed;
            if (handler != null)
            {
                handler(grid_x, grid_y);
            }
            Set_Hover_Cell(grid_x, grid_y);
        }

        /// <summary>
        /// 刷新 hover——鼠标所在格一格高亮；图外即清空。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        private void Update_Hover(Vector2 screen)
        {
            int grid_x = 0;
            int grid_y = 0;
            if (_world.Pick_Cell_At(screen, out grid_x, out grid_y) == false)
            {
                _overlay.Clear_Cells();
                return;
            }
            Set_Hover_Cell(grid_x, grid_y);
        }

        /// <summary>
        /// 高亮一格——行主序扁平格索引（gy × Size_X + gx）；地图未就绪即不动。
        /// </summary>
        /// <param name="grid_x">格 X。</param>
        /// <param name="grid_y">格 Y。</param>
        private void Set_Hover_Cell(int grid_x, int grid_y)
        {
            I_Map? map = _world.Map;
            if (map == null)
            {
                return;
            }
            _overlay.Set_Cells(new int[] { grid_y * map.Size_X + grid_x });
        }
    }
}
