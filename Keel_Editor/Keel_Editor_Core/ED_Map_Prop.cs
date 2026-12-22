namespace Keel_Editor_Core
{
    /// <summary>
    /// 地形刷属性层——三面（通行 / 地形 / 高度）；采样点口径 → docs/editor.md §14.2。
    /// </summary>
    public enum ED_Map_Layer
    {
        /// <summary>
        /// 通行等级（子格，2 bit 位图）。
        /// </summary>
        Pass = 0,

        /// <summary>
        /// 地形编号（格，半字节）。
        /// </summary>
        Terrain = 1,

        /// <summary>
        /// 顶点高度（格点，千分位定点）。
        /// </summary>
        Height = 2
    }

    /// <summary>
    /// 地形刷属性状态——当前属性层 + 三层各自保留的一个目标值（切层不丢；默认层 = 地形）。
    /// 值域：通行 0..3 · 地形 0..Terrain_Count · 高度 任意 int（口径 → docs/editor.md §14.3 · K123）。
    /// 只承载选择状态，不碰地图数据——写面在 `ED_Map_Edit_Model`。
    /// </summary>
    public sealed class ED_Map_Prop
    {
        /// <summary>
        /// 地形种类数——地形编号值域的上界（1..Terrain_Count）。
        /// </summary>
        private readonly int _terrain_count;

        /// <summary>
        /// 三层各自的目标值——下标为 ED_Map_Layer 的整型值。
        /// </summary>
        private readonly int[] _values;

        /// <summary>
        /// 当前属性层——默认地形。
        /// </summary>
        private ED_Map_Layer _layer;

        /// <summary>
        /// 当前笔刷类型——默认单点（K127）。
        /// </summary>
        private ED_Map_Brush_Type _brush_type;

        /// <summary>
        /// 构造属性状态——三层值从 0 起，当前层为地形，笔刷类型为单点。
        /// </summary>
        /// <param name="terrain_count">地形种类数。</param>
        public ED_Map_Prop(int terrain_count)
        {
            _terrain_count = terrain_count;
            _values = new int[3];
            _layer = ED_Map_Layer.Terrain;
            _brush_type = ED_Map_Brush_Type.Point;
        }

        /// <summary>
        /// 读当前属性层。
        /// </summary>
        /// <returns>当前属性层。</returns>
        public ED_Map_Layer Get_Layer()
        {
            return _layer;
        }

        /// <summary>
        /// 切属性层——枚举值域外拒绝且不改当前层。
        /// </summary>
        /// <param name="layer">目标属性层。</param>
        /// <returns>切换成功返回 true。</returns>
        public bool Set_Layer(ED_Map_Layer layer)
        {
            if (Is_Known_Layer(layer) == false)
            {
                return false;
            }
            _layer = layer;
            return true;
        }

        /// <summary>
        /// 读当前笔刷类型。
        /// </summary>
        /// <returns>当前笔刷类型（默认单点）。</returns>
        public ED_Map_Brush_Type Get_Brush_Type()
        {
            return _brush_type;
        }

        /// <summary>
        /// 切笔刷类型——枚举值域外拒绝且不改当前类型（点 + 8 圆 + 7 矩形 = 16 值）。
        /// </summary>
        /// <param name="type">目标笔刷类型。</param>
        /// <returns>切换成功返回 true。</returns>
        public bool Set_Brush_Type(ED_Map_Brush_Type type)
        {
            int code = (int)type;
            if (code < 0 || code > 15)
            {
                return false;
            }
            _brush_type = type;
            return true;
        }

        /// <summary>
        /// 读当前属性层的目标值。
        /// </summary>
        /// <returns>目标值。</returns>
        public int Get_Value()
        {
            return _values[(int)_layer];
        }

        /// <summary>
        /// 写当前属性层的目标值——值域外拒绝且不改原值。
        /// </summary>
        /// <param name="value">目标值。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Value(int value)
        {
            ED_Map_Layer layer = _layer;
            if (Is_Valid_Value(layer, value) == false)
            {
                return false;
            }
            _values[(int)layer] = value;
            return true;
        }

        /// <summary>
        /// 读指定属性层保留的目标值——未知层返回 0。
        /// </summary>
        /// <param name="layer">属性层。</param>
        /// <returns>该层保留的目标值。</returns>
        public int Get_Layer_Value(ED_Map_Layer layer)
        {
            if (Is_Known_Layer(layer) == false)
            {
                return 0;
            }
            return _values[(int)layer];
        }

        /// <summary>
        /// 值域判据——通行 0..3 · 地形 0..Terrain_Count · 高度 任意 int；未知层一律非法。
        /// </summary>
        /// <param name="layer">属性层。</param>
        /// <param name="value">待判值。</param>
        /// <returns>在值域内返回 true。</returns>
        public bool Is_Valid_Value(ED_Map_Layer layer, int value)
        {
            if (layer == ED_Map_Layer.Pass)
            {
                return value >= 0 && value <= 3;
            }
            if (layer == ED_Map_Layer.Terrain)
            {
                return value >= 0 && value <= _terrain_count;
            }
            if (layer == ED_Map_Layer.Height)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 属性层键——稳定字符串（`pass` / `terrain` / `height`）；未知层返回空串。
        /// </summary>
        /// <param name="layer">属性层。</param>
        /// <returns>属性层键。</returns>
        public string Get_Layer_Key(ED_Map_Layer layer)
        {
            if (layer == ED_Map_Layer.Pass)
            {
                return "pass";
            }
            if (layer == ED_Map_Layer.Terrain)
            {
                return "terrain";
            }
            if (layer == ED_Map_Layer.Height)
            {
                return "height";
            }
            return string.Empty;
        }

        /// <summary>
        /// 枚举值是否在三层之内——整数强转出来的越界值判 false。
        /// </summary>
        /// <param name="layer">属性层。</param>
        /// <returns>在三层之内返回 true。</returns>
        private static bool Is_Known_Layer(ED_Map_Layer layer)
        {
            int code = (int)layer;
            return code >= 0 && code <= 2;
        }
    }
}
