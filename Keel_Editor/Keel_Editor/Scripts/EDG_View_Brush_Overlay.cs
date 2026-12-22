using System;
using Godot;
using Keel_Main;

namespace Keel_Editor
{
    /// <summary>
    /// 笔刷预览浮层——地形刷模式下「将被改动的格」的贴地高亮面（半透明淡绿填充 + 亮绿边框）。
    /// 节点树由 Main.tscn 声明（EDG_World 子节点）；本类只按格集合重建网格，不读鼠标、不落盘。
    /// 本期只接格单位（terrain 层）；通行子格 / 高度顶点同形入口留给后续接线。
    /// </summary>
    public partial class EDG_View_Brush_Overlay : MeshInstance3D
    {
        /// <summary>
        /// 视口——地图契约与几何常量从它取（父节点）。
        /// </summary>
        private EDG_World? _world;

        /// <summary>
        /// 当前高亮格集合——行主序扁平格索引（gy × Size_X + gx），越界条目已剔除、重复条目已去重。
        /// </summary>
        private int[] _cells = Array.Empty<int>();

        /// <summary>
        /// 进入场景树——取父节点（视口）。
        /// </summary>
        public override void _Ready()
        {
            _world = GetNode<EDG_World>("..") as EDG_World;
        }

        /// <summary>
        /// 设高亮格集合——行主序扁平格索引；越界条目跳过并出声，重复条目去重。
        /// </summary>
        /// <param name="cells">格索引数组（gy × Size_X + gx）。</param>
        public void Set_Cells(int[] cells)
        {
            EDG_World? world = _world;
            if (world == null || world.Map == null)
            {
                GD.PushWarning("笔刷浮层 ｜ 视口或地图未就绪");
                _cells = Array.Empty<int>();
                Mesh = null;
                return;
            }
            I_Map map = world.Map;
            int size_x = map.Size_X;
            int total = size_x * map.Size_Y;
            int[] valid = new int[cells.Length];
            int count = 0;
            int rejected = 0;
            for (int i = 0; i < cells.Length; i = i + 1)
            {
                int index = cells[i];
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
                GD.PushWarning("笔刷浮层 ｜ 图外格索引 " + rejected + " 个已跳过");
            }
            int[] kept = new int[count];
            for (int i = 0; i < count; i = i + 1)
            {
                kept[i] = valid[i];
            }
            _cells = kept;
            if (count == 0)
            {
                Mesh = null;
                return;
            }
            Mesh = EDG_Debug_Shapes.Build_Brush_Cells_Mesh(map, _cells, EDG_World.Fixed_Per_Unit, EDG_World.Height_Visual_Scale);
        }

        /// <summary>
        /// 清空高亮——撤网格（无格时浮层不可见）。
        /// </summary>
        public void Clear_Cells()
        {
            _cells = Array.Empty<int>();
            Mesh = null;
        }

        /// <summary>
        /// 当前高亮格数——冒烟判据「高亮集 == 采样集」读它。
        /// </summary>
        /// <returns>高亮格数。</returns>
        public int Get_Cell_Count()
        {
            return _cells.Length;
        }

        /// <summary>
        /// 当前高亮格集合——副本（冒烟做集合级比对：预览集 == 采样集 · K127）。
        /// </summary>
        /// <returns>行主序扁平格索引数组副本。</returns>
        public int[] Get_Cells()
        {
            int[] copy = new int[_cells.Length];
            Array.Copy(_cells, copy, _cells.Length);
            return copy;
        }
    }
}
