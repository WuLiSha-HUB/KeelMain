using System;
using Godot;
using Keel_Editor_Core;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 笔刷预览浮层——地形刷模式下「将被改动的采样点」的贴地高亮面（半透明淡绿填充 + 亮绿边框）。
    /// 节点树由 Main.tscn 声明（EDG_World 子节点）；本类只按层采样集重建网格，不读鼠标、不落盘。
    /// 三层同形：pass 子格面 · terrain 整格面 · height 顶点小面（口径 → docs/editor.md §14.2）。
    /// </summary>
    public partial class EDG_View_Brush_Overlay : MeshInstance3D
    {
        /// <summary>
        /// 视口——地图契约与几何常量从它取（父节点）。
        /// </summary>
        private EDG_World? _world;

        /// <summary>
        /// 当前高亮层——决定采样点索引口径。
        /// </summary>
        private ED_Map_Layer _layer;

        /// <summary>
        /// 顶点标记材质——顶点层圆形标记的动态材质，按帧在红↔黄之间插值（与点击盒预选同频同色）。
        /// </summary>
        private StandardMaterial3D? _vertex_material;

        /// <summary>
        /// 顶点标记闪烁计时——累计秒数，跑满一循环（2 × Hover_Blink_Period）归零。
        /// </summary>
        private double _blink_time;

        /// <summary>
        /// 当前高亮采样点集合——行主序扁平采样点索引（按层：pass 子格 · terrain 格 · height 顶点），越界条目已剔除、重复条目已去重。
        /// </summary>
        private int[] _samples = Array.Empty<int>();

        /// <summary>
        /// 进入场景树——取父节点（视口）。
        /// </summary>
        public override void _Ready()
        {
            _world = GetNode<EDG_World>("..") as EDG_World;
        }

        /// <summary>
        /// 设高亮采样点集合——按层的行主序扁平索引；越界条目跳过并出声，重复条目去重。
        /// </summary>
        /// <param name="layer">属性层（决定索引口径与采样面大小）。</param>
        /// <param name="samples">采样点索引数组（pass sy×Size_X×4+sx · terrain gy×Size_X+gx · height vy×(Size_X+1)+vx）。</param>
        public void Set_Samples(ED_Map_Layer layer, int[] samples)
        {
            EDG_World? world = _world;
            if (world == null || world.Map == null)
            {
                GD.PushWarning("笔刷浮层 ｜ 视口或地图未就绪");
                _layer = layer;
                _samples = Array.Empty<int>();
                Mesh = null;
                return;
            }
            I_Map map = world.Map;
            int grid_w;
            int grid_h;
            if (layer == ED_Map_Layer.Pass)
            {
                grid_w = map.Size_X * I_Map.Sub_Per_Cell;
                grid_h = map.Size_Y * I_Map.Sub_Per_Cell;
            }
            else if (layer == ED_Map_Layer.Height)
            {
                grid_w = map.Size_X + 1;
                grid_h = map.Size_Y + 1;
            }
            else
            {
                grid_w = map.Size_X;
                grid_h = map.Size_Y;
            }
            int total = grid_w * grid_h;
            int[] valid = new int[samples.Length];
            int count = 0;
            int rejected = 0;
            for (int i = 0; i < samples.Length; i = i + 1)
            {
                int index = samples[i];
                if (index < 0 || index >= total)
                {
                    rejected = rejected + 1;
                    continue;
                }
                bool exists = false;
                for (int j = 0; j < count; j = j + 1)
                {
                    if (valid[j] == index)
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists == true)
                {
                    continue;
                }
                valid[count] = index;
                count = count + 1;
            }
            if (rejected > 0)
            {
                GD.PushWarning("笔刷浮层 ｜ 图外采样点 " + rejected + " 个已跳过");
            }
            int[] kept = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                kept[i] = valid[i];
            }
            _layer = layer;
            _samples = kept;
            if (count == 0)
            {
                Mesh = null;
                return;
            }
            Mesh = EDG_Debug_Shapes.Build_Brush_Samples_Mesh(map, layer, _samples, EDG_World.Fixed_Per_Unit, EDG_World.Height_Visual_Scale);
            if (layer == ED_Map_Layer.Height && Mesh != null)
            {
                _vertex_material = Mesh.SurfaceGetMaterial(0) as StandardMaterial3D;
                _blink_time = 0.0;
            }
            else
            {
                _vertex_material = null;
            }
        }

        /// <summary>
        /// 清空高亮——撤网格（无采样点时浮层不可见）。
        /// </summary>
        public void Clear_Cells()
        {
            _samples = Array.Empty<int>();
            _vertex_material = null;
            Mesh = null;
        }

        /// <summary>
        /// 每帧推进——顶点层圆形标记按三角波在红↔黄之间插值（与点击盒预选同频同色：半周期 0.25 s，一圈 0.5 s）。
        /// 非顶点层或无高亮时不动作。
        /// </summary>
        /// <param name="delta">帧间隔（秒）。</param>
        public override void _Process(double delta)
        {
            StandardMaterial3D? material = _vertex_material;
            if (material == null)
            {
                return;
            }
            double cycle = EDG_World.Hover_Blink_Period * 2.0;
            _blink_time = _blink_time + delta;
            if (_blink_time >= cycle)
            {
                _blink_time = _blink_time - cycle;
            }
            float weight = (float)(1.0 - Math.Abs(2.0 * _blink_time / cycle - 1.0));
            material.AlbedoColor = EDG_Colors.Debug_Pick.Lerp(EDG_Colors.Debug_Pick_Hover, weight);
        }

        /// <summary>
        /// 当前高亮采样点数——冒烟判据「高亮集 == 采样集」读它。
        /// </summary>
        /// <returns>高亮采样点数。</returns>
        public int Get_Sample_Count()
        {
            return _samples.Length;
        }

        /// <summary>
        /// 当前高亮采样点集合——副本（冒烟做集合级比对：预览集 == 采样集 · K127）。
        /// </summary>
        /// <returns>行主序扁平采样点索引数组副本。</returns>
        public int[] Get_Samples()
        {
            int[] copy = new int[_samples.Length];
            Array.Copy(_samples, copy, _samples.Length);
            return copy;
        }

        /// <summary>
        /// 当前高亮层——冒烟据此断言预览所在的采样点阵。
        /// </summary>
        /// <returns>属性层。</returns>
        public ED_Map_Layer Get_Layer()
        {
            return _layer;
        }
    }
}
