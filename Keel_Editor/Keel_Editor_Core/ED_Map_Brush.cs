using System.Collections.Generic;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 笔刷形状——三型（点 / 圆 / 矩形）；图谱口径 → docs/editor.md §14.4（K126）。
    /// </summary>
    public enum ED_Map_Brush_Shape
    {
        /// <summary>
        /// 单点——只有中心一个采样点。
        /// </summary>
        Point = 0,

        /// <summary>
        /// 圆形——偏移满足 dx² + dy² ≤ 半径² 的采样点。
        /// </summary>
        Circle = 1,

        /// <summary>
        /// 矩形——偏移满足 |dx| ≤ 半宽 且 |dy| ≤ 半高 的采样点（宽高必为奇数）。
        /// </summary>
        Rect = 2
    }

    /// <summary>
    /// 笔刷类型——点 + 8 圆 + 7 矩形，共 16 个固定类型（K127 · docs/editor.md §14.4）。
    /// 类型即独立笔刷：矩形名先宽后高（`Rect_3_5` = 宽 3 × 高 5）。
    /// </summary>
    public enum ED_Map_Brush_Type
    {
        /// <summary>
        /// 单点。
        /// </summary>
        Point = 0,

        /// <summary>
        /// 圆 · 半径 1。
        /// </summary>
        Circle_1 = 1,

        /// <summary>
        /// 圆 · 半径 2。
        /// </summary>
        Circle_2 = 2,

        /// <summary>
        /// 圆 · 半径 3。
        /// </summary>
        Circle_3 = 3,

        /// <summary>
        /// 圆 · 半径 4。
        /// </summary>
        Circle_4 = 4,

        /// <summary>
        /// 圆 · 半径 5。
        /// </summary>
        Circle_5 = 5,

        /// <summary>
        /// 圆 · 半径 6。
        /// </summary>
        Circle_6 = 6,

        /// <summary>
        /// 圆 · 半径 7。
        /// </summary>
        Circle_7 = 7,

        /// <summary>
        /// 圆 · 半径 8。
        /// </summary>
        Circle_8 = 8,

        /// <summary>
        /// 矩形 · 宽 3 × 高 3。
        /// </summary>
        Rect_3_3 = 9,

        /// <summary>
        /// 矩形 · 宽 3 × 高 5。
        /// </summary>
        Rect_3_5 = 10,

        /// <summary>
        /// 矩形 · 宽 5 × 高 3。
        /// </summary>
        Rect_5_3 = 11,

        /// <summary>
        /// 矩形 · 宽 5 × 高 5。
        /// </summary>
        Rect_5_5 = 12,

        /// <summary>
        /// 矩形 · 宽 3 × 高 7。
        /// </summary>
        Rect_3_7 = 13,

        /// <summary>
        /// 矩形 · 宽 7 × 高 3。
        /// </summary>
        Rect_7_3 = 14,

        /// <summary>
        /// 矩形 · 宽 7 × 高 7。
        /// </summary>
        Rect_7_7 = 15
    }

    /// <summary>
    /// 笔刷求值——形状图谱（整数偏移表）套到该层采样点阵上，中心自动展开（K126 · docs/editor.md §14.4）。
    /// 中心 = 该层采样点下标（pass 子格 / terrain 格 / height 顶点）；只要求中心本身在图内，
    /// 展开后出图的采样点直接跳过（不计数不报错）；输出为行主序扁平下标。
    /// 尺寸白名单：圆半径 1..8 · 矩形 7 组（3×3 / 3×5 / 5×3 / 5×5 / 3×7 / 7×3 / 7×7）——名单外返回空数组。
    /// </summary>
    public static class ED_Map_Brush
    {
        /// <summary>
        /// 圆形半径下限（采样点个数）。
        /// </summary>
        private const int Circle_Radius_Min = 1;

        /// <summary>
        /// 圆形半径上限（采样点个数）。
        /// </summary>
        private const int Circle_Radius_Max = 8;

        /// <summary>
        /// 矩形半宽 / 半高的上界（3 → 边长 7）。
        /// </summary>
        private const int Rect_Half_Max = 3;

        /// <summary>
        /// 形状求值——按层采样点阵把形状图谱套到中心上，返回行主序扁平下标数组。
        /// 中心在图外 · 尺寸不在名单内 · 未知层或未知形状 → 返回空数组。
        /// </summary>
        /// <param name="layer">属性层（决定采样点阵：pass 子格 / terrain 格 / height 顶点）。</param>
        /// <param name="shape">形状。</param>
        /// <param name="center_x">中心 X 下标（该层采样点坐标）。</param>
        /// <param name="center_y">中心 Y 下标（该层采样点坐标）。</param>
        /// <param name="half_size_x">圆形作半径 · 矩形作半宽（采样点个数）。</param>
        /// <param name="half_size_y">矩形半高（圆形与点忽略）。</param>
        /// <param name="size_x">地图横向格数。</param>
        /// <param name="size_y">地图纵向格数。</param>
        /// <returns>行主序扁平下标数组；无有效点或参数非法时为空数组。</returns>
        public static int[] Get_Points(ED_Map_Layer layer, ED_Map_Brush_Shape shape, int center_x, int center_y, int half_size_x, int half_size_y, int size_x, int size_y)
        {
            if (size_x <= 0 || size_y <= 0)
            {
                return new int[0];
            }
            int grid_w;
            int grid_h;
            if (layer == ED_Map_Layer.Pass)
            {
                grid_w = size_x * I_Map.Sub_Per_Cell;
                grid_h = size_y * I_Map.Sub_Per_Cell;
            }
            else if (layer == ED_Map_Layer.Terrain)
            {
                grid_w = size_x;
                grid_h = size_y;
            }
            else if (layer == ED_Map_Layer.Height)
            {
                grid_w = size_x + 1;
                grid_h = size_y + 1;
            }
            else
            {
                return new int[0];
            }
            if (center_x < 0 || center_y < 0 || center_x >= grid_w || center_y >= grid_h)
            {
                return new int[0];
            }

            int reach_x;
            int reach_y;
            bool is_circle = false;
            if (shape == ED_Map_Brush_Shape.Point)
            {
                reach_x = 0;
                reach_y = 0;
            }
            else if (shape == ED_Map_Brush_Shape.Circle)
            {
                if (half_size_x < Circle_Radius_Min || half_size_x > Circle_Radius_Max)
                {
                    return new int[0];
                }
                reach_x = half_size_x;
                reach_y = half_size_x;
                is_circle = true;
            }
            else if (shape == ED_Map_Brush_Shape.Rect)
            {
                if (Is_Rect_Preset(half_size_x, half_size_y) == false)
                {
                    return new int[0];
                }
                reach_x = half_size_x;
                reach_y = half_size_y;
            }
            else
            {
                return new int[0];
            }

            List<int> points = new List<int>();
            int radius_squared = reach_x * reach_x;
            for (int dy = -reach_y; dy <= reach_y; dy = dy + 1)
            {
                int y = center_y + dy;
                if (y < 0 || y >= grid_h)
                {
                    continue;
                }
                for (int dx = -reach_x; dx <= reach_x; dx = dx + 1)
                {
                    int x = center_x + dx;
                    if (x < 0 || x >= grid_w)
                    {
                        continue;
                    }
                    if (is_circle == true && dx * dx + dy * dy > radius_squared)
                    {
                        continue;
                    }
                    points.Add(y * grid_w + x);
                }
            }
            return points.ToArray();
        }

        /// <summary>
        /// 形状求值·按笔刷类型——类型即独立笔刷（点 / 圆 1..8 / 矩形 7 组）。
        /// 类型解析成形状 + 半尺寸后走形状重载（类型表是唯一口径，不在调用侧另存一份）。
        /// 未知类型 → 空数组。
        /// </summary>
        /// <param name="layer">属性层（决定采样点阵：pass 子格 / terrain 格 / height 顶点）。</param>
        /// <param name="type">笔刷类型。</param>
        /// <param name="center_x">中心 X 下标（该层采样点坐标）。</param>
        /// <param name="center_y">中心 Y 下标（该层采样点坐标）。</param>
        /// <param name="size_x">地图横向格数。</param>
        /// <param name="size_y">地图纵向格数。</param>
        /// <returns>行主序扁平下标数组；无有效点或未知类型时为空数组。</returns>
        public static int[] Get_Points(ED_Map_Layer layer, ED_Map_Brush_Type type, int center_x, int center_y, int size_x, int size_y)
        {
            ED_Map_Brush_Shape shape;
            int half_x;
            int half_y;
            if (Resolve_Type(type, out shape, out half_x, out half_y) == false)
            {
                return new int[0];
            }
            return Get_Points(layer, shape, center_x, center_y, half_x, half_y, size_x, size_y);
        }

        /// <summary>
        /// 笔刷类型 → 形状 + 半尺寸——类型表的唯一解析点（未知类型返回 false）。
        /// </summary>
        /// <param name="type">笔刷类型。</param>
        /// <param name="shape">解析出的形状。</param>
        /// <param name="half_x">半尺寸 X（圆 = 半径 · 矩形 = 半宽 · 点 = 0）。</param>
        /// <param name="half_y">半尺寸 Y（矩形 = 半高 · 圆同半径 · 点 = 0）。</param>
        /// <returns>16 个已知类型返回 true。</returns>
        private static bool Resolve_Type(ED_Map_Brush_Type type, out ED_Map_Brush_Shape shape, out int half_x, out int half_y)
        {
            shape = ED_Map_Brush_Shape.Point;
            half_x = 0;
            half_y = 0;
            if (type == ED_Map_Brush_Type.Point)
            {
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_1)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 1;
                half_y = 1;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_2)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 2;
                half_y = 2;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_3)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 3;
                half_y = 3;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_4)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 4;
                half_y = 4;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_5)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 5;
                half_y = 5;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_6)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 6;
                half_y = 6;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_7)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 7;
                half_y = 7;
                return true;
            }
            if (type == ED_Map_Brush_Type.Circle_8)
            {
                shape = ED_Map_Brush_Shape.Circle;
                half_x = 8;
                half_y = 8;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_3_3)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 1;
                half_y = 1;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_3_5)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 1;
                half_y = 2;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_5_3)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 2;
                half_y = 1;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_5_5)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 2;
                half_y = 2;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_3_7)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 1;
                half_y = 3;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_7_3)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 3;
                half_y = 1;
                return true;
            }
            if (type == ED_Map_Brush_Type.Rect_7_7)
            {
                shape = ED_Map_Brush_Shape.Rect;
                half_x = 3;
                half_y = 3;
                return true;
            }
            return false;
        }
        /// <summary>
        /// 笔刷类型键——16 个类型各一小写稳定键（`point` · `circle_1`…`circle_8` · `rect_3_3`…`rect_7_7`）。
        /// CLI 解析的唯一定名处（口径 → docs/editor.md §14.4 · K129）；未知值返回空串。
        /// </summary>
        /// <param name="type">笔刷类型。</param>
        /// <returns>笔刷类型键；未知值返回空串。</returns>
        public static string Get_Type_Key(ED_Map_Brush_Type type)
        {
            if (type == ED_Map_Brush_Type.Point)
            {
                return "point";
            }
            if (type == ED_Map_Brush_Type.Circle_1)
            {
                return "circle_1";
            }
            if (type == ED_Map_Brush_Type.Circle_2)
            {
                return "circle_2";
            }
            if (type == ED_Map_Brush_Type.Circle_3)
            {
                return "circle_3";
            }
            if (type == ED_Map_Brush_Type.Circle_4)
            {
                return "circle_4";
            }
            if (type == ED_Map_Brush_Type.Circle_5)
            {
                return "circle_5";
            }
            if (type == ED_Map_Brush_Type.Circle_6)
            {
                return "circle_6";
            }
            if (type == ED_Map_Brush_Type.Circle_7)
            {
                return "circle_7";
            }
            if (type == ED_Map_Brush_Type.Circle_8)
            {
                return "circle_8";
            }
            if (type == ED_Map_Brush_Type.Rect_3_3)
            {
                return "rect_3_3";
            }
            if (type == ED_Map_Brush_Type.Rect_3_5)
            {
                return "rect_3_5";
            }
            if (type == ED_Map_Brush_Type.Rect_5_3)
            {
                return "rect_5_3";
            }
            if (type == ED_Map_Brush_Type.Rect_5_5)
            {
                return "rect_5_5";
            }
            if (type == ED_Map_Brush_Type.Rect_3_7)
            {
                return "rect_3_7";
            }
            if (type == ED_Map_Brush_Type.Rect_7_3)
            {
                return "rect_7_3";
            }
            if (type == ED_Map_Brush_Type.Rect_7_7)
            {
                return "rect_7_7";
            }
            return string.Empty;
        }

        /// <summary>
        /// 矩形尺寸白名单——半宽 / 半高取 1..3 的 7 组（不含 5×7 与 7×5）。
        /// </summary>
        /// <param name="half_size_x">半宽。</param>
        /// <param name="half_size_y">半高。</param>
        /// <returns>在 7 组名单内返回 true。</returns>
        private static bool Is_Rect_Preset(int half_size_x, int half_size_y)
        {
            if (half_size_x < 1 || half_size_y < 1 || half_size_x > Rect_Half_Max || half_size_y > Rect_Half_Max)
            {
                return false;
            }
            if (half_size_x == 2 && half_size_y == 3)
            {
                return false;
            }
            if (half_size_x == 3 && half_size_y == 2)
            {
                return false;
            }
            return true;
        }
    }
}
