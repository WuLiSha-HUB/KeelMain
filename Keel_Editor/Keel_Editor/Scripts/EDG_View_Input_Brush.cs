using System;
using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 左键处理器·地形刷——左键单击成一笔（落盘形状由当前笔刷类型决定 · K128）· 拖拽不成笔（K128 莎裁：不做拖拽连续）· 松手不补写；
    /// 鼠标移动时 hover 高亮当前笔刷类型的采样集（K127）。一笔 = 一次提交（订阅回调一次）。
    /// 三层采样点：pass 子格 · terrain 格 · height 顶点（口径 → docs/editor.md §14.2）。
    /// 口径 → docs/editor-ui.md §六 地形刷模式。
    /// </summary>
    public sealed class EDG_View_Input_Brush : EDG_View_Input_Handler
    {
        /// <summary>
        /// 视口——格拾取与地图契约经它取。
        /// </summary>
        private readonly EDG_World _world;

        /// <summary>
        /// 笔刷预览浮层——hover 高亮当前层采样集。
        /// </summary>
        private readonly EDG_View_Brush_Overlay _overlay;

        /// <summary>
        /// 一笔提交回调——参数为当前层的采样中心（按层解释：子格 / 格 / 顶点）；一笔触发一次。
        /// </summary>
        private readonly Action<int, int>? _stroke_committed;

        /// <summary>
        /// 属性状态——当前属性层与笔刷类型（hover 预览与落笔中心都读它 · K127）。
        /// </summary>
        private ED_Map_Prop? _prop;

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
        /// 绑定属性状态——hover 预览与落笔中心按当前层取采样中心、按笔刷类型求采样集（K127）。
        /// </summary>
        /// <param name="prop">属性状态。</param>
        public void Bind_Prop(ED_Map_Prop prop)
        {
            _prop = prop;
        }

        /// <summary>
        /// 左键按下——按下点所在层的采样中心即一笔（形状 = 当前笔刷类型 · K128）；图外落点出声且不成笔。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Left_Press(Vector2 screen, ulong now_msec)
        {
            ED_Map_Layer layer = Get_Current_Layer();
            int sample_x = 0;
            int sample_y = 0;
            if (_world.Pick_Sample_At(screen, layer, out sample_x, out sample_y) == false)
            {
                GD.PushWarning("地形刷 ｜ 图外落点已拒绝（按下）");
                Update_Hover(screen);
                return;
            }
            Commit_Stroke(sample_x, sample_y);
            Update_Hover(screen);
        }

        /// <summary>
        /// 左键抬起——只刷新 hover（松手不补写）。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Left_Release(Vector2 screen, ulong now_msec)
        {
            Update_Hover(screen);
        }

        /// <summary>
        /// 鼠标移动——只刷新 hover 预览；拖拽不成笔（K128 莎裁：不做拖拽连续）。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        public override void On_Mouse_Move(Vector2 screen)
        {
            Update_Hover(screen);
        }

        /// <summary>
        /// 帧推进——地形刷无计时门禁（无长按转框选），空实现。
        /// </summary>
        /// <param name="now_msec">当前时刻（毫秒，未用）。</param>
        public override void On_Tick(ulong now_msec)
        {
        }

        /// <summary>
        /// 失活——撤 hover 高亮。
        /// </summary>
        public override void On_Deactivate()
        {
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
        /// 提交一笔——计数 + 回调（中心按当前层解释，由回调方落盘）。
        /// </summary>
        /// <param name="sample_x">采样中心 X（按层解释）。</param>
        /// <param name="sample_y">采样中心 Y（按层解释）。</param>
        private void Commit_Stroke(int sample_x, int sample_y)
        {
            _stroke_count = _stroke_count + 1;
            Action<int, int>? handler = _stroke_committed;
            if (handler != null)
            {
                handler(sample_x, sample_y);
            }
        }

        /// <summary>
        /// 当前属性层——未绑定属性状态时按地形层兜底。
        /// </summary>
        /// <returns>当前属性层。</returns>
        private ED_Map_Layer Get_Current_Layer()
        {
            ED_Map_Prop? prop = _prop;
            if (prop == null)
            {
                return ED_Map_Layer.Terrain;
            }
            return prop.Get_Layer();
        }

        /// <summary>
        /// 刷新 hover——鼠标所在层的采样中心按当前笔刷类型求采样集；图外即清空。
        /// </summary>
        /// <param name="screen">屏幕坐标（像素）。</param>
        private void Update_Hover(Vector2 screen)
        {
            ED_Map_Layer layer = Get_Current_Layer();
            int sample_x = 0;
            int sample_y = 0;
            if (_world.Pick_Sample_At(screen, layer, out sample_x, out sample_y) == false)
            {
                _overlay.Clear_Cells();
                return;
            }
            Set_Hover_Sample(layer, sample_x, sample_y);
        }

        /// <summary>
        /// 高亮预览——按当前层与笔刷类型求形状采样集（`ED_Map_Brush.Get_Points` · 与采样同一求值 · K127）送浮层；
        /// 地图未就绪即清空。
        /// </summary>
        /// <param name="layer">属性层（决定采样点阵）。</param>
        /// <param name="sample_x">采样中心 X（按层解释）。</param>
        /// <param name="sample_y">采样中心 Y（按层解释）。</param>
        private void Set_Hover_Sample(ED_Map_Layer layer, int sample_x, int sample_y)
        {
            I_Map? map = _world.Map;
            if (map == null)
            {
                _overlay.Clear_Cells();
                return;
            }
            ED_Map_Brush_Type brush_type = ED_Map_Brush_Type.Point;
            ED_Map_Prop? prop = _prop;
            if (prop != null)
            {
                brush_type = prop.Get_Brush_Type();
            }
            int[] points = ED_Map_Brush.Get_Points(layer, brush_type, sample_x, sample_y, map.Size_X, map.Size_Y);
            _overlay.Set_Samples(layer, points);
        }
    }
}
