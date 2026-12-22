using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 笔刷形状求值冒烟——点 / 圆 / 矩形的偏移图谱、三层采样点阵、边界跳过与行主序（K126）。
    /// </summary>
    public sealed class ED_Map_Brush_Tests
    {
        /// <summary>
        /// 单点——三层各自按其采样点阵的扁平下标返回中心一个点。
        /// </summary>
        [Fact]
        public void Point_Should_Return_Center_Flat_Index_On_Each_Layer()
        {
            int[] terrain = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Point, 4, 3, 0, 0, 10, 10);
            Assert.Equal(new int[] { 34 }, terrain);

            int[] pass = ED_Map_Brush.Get_Points(ED_Map_Layer.Pass, ED_Map_Brush_Shape.Point, 4, 3, 0, 0, 10, 10);
            Assert.Equal(new int[] { 3 * 40 + 4 }, pass);

            int[] height = ED_Map_Brush.Get_Points(ED_Map_Layer.Height, ED_Map_Brush_Shape.Point, 4, 3, 0, 0, 10, 10);
            Assert.Equal(new int[] { 3 * 11 + 4 }, height);
        }

        /// <summary>
        /// 圆形图谱——偏移满足 dx² + dy² ≤ r²，半径 1..8 的点数与格点圆序列一致，行主序递增。
        /// </summary>
        [Fact]
        public void Circle_Should_Follow_Offset_Table_For_Radius_1_To_8()
        {
            int[] expected_counts = new int[] { 5, 13, 29, 49, 81, 113, 149, 197 };
            for (int radius = 1; radius <= 8; radius = radius + 1)
            {
                int[] points = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 20, 20, radius, 0, 60, 60);
                Assert.True(points.Length == expected_counts[radius - 1], "半径 " + radius + " 点数 " + points.Length);
                for (int i = 1; i < points.Length; i = i + 1)
                {
                    Assert.True(points[i] > points[i - 1], "半径 " + radius + " 非行主序");
                }
            }

            int[] r_one = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 10, 10, 1, 0, 20, 20);
            Assert.Equal(new int[] { 9 * 20 + 10, 10 * 20 + 9, 10 * 20 + 10, 10 * 20 + 11, 11 * 20 + 10 }, r_one);
        }

        /// <summary>
        /// 矩形图谱——7 组白名单尺寸各按 (2·半宽+1) × (2·半高+1) 出点，中心居中、行主序。
        /// </summary>
        [Fact]
        public void Rect_Should_Follow_Seven_Presets()
        {
            int[,] presets = new int[,]
            {
                { 1, 1, 9 },
                { 1, 2, 15 },
                { 2, 1, 15 },
                { 2, 2, 25 },
                { 1, 3, 21 },
                { 3, 1, 21 },
                { 3, 3, 49 }
            };
            for (int i = 0; i < 7; i = i + 1)
            {
                int half_x = presets[i, 0];
                int half_y = presets[i, 1];
                int expected = presets[i, 2];
                int[] points = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 20, 20, half_x, half_y, 60, 60);
                Assert.True(points.Length == expected, "矩形 " + half_x + "×" + half_y + " 点数 " + points.Length);
            }

            int[] three = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 10, 10, 1, 1, 20, 20);
            Assert.Equal(new int[]
            {
                9 * 20 + 9, 9 * 20 + 10, 9 * 20 + 11,
                10 * 20 + 9, 10 * 20 + 10, 10 * 20 + 11,
                11 * 20 + 9, 11 * 20 + 10, 11 * 20 + 11
            }, three);
        }

        /// <summary>
        /// 尺寸名单外——圆半径 0 / 9 · 矩形 5×7 / 7×5 / 超界 / 零 · 未知形状 → 空数组。
        /// </summary>
        [Fact]
        public void Sizes_Outside_Presets_Should_Return_Empty()
        {
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 10, 10, 0, 0, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 10, 10, 9, 0, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 10, 10, 2, 3, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 10, 10, 3, 2, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 10, 10, 4, 4, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 10, 10, 0, 1, 20, 20));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, (ED_Map_Brush_Shape)9, 10, 10, 1, 1, 20, 20));
        }

        /// <summary>
        /// 中心必须在图内——图外中心空数组；高度层含边界（Size_X / Size_Y 是合法顶点）。
        /// </summary>
        [Fact]
        public void Center_Outside_Grid_Should_Return_Empty()
        {
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Point, -1, 0, 0, 0, 10, 10));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Point, 10, 0, 0, 0, 10, 10));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Height, ED_Map_Brush_Shape.Point, 11, 0, 0, 0, 10, 10));
            int[] corner = ED_Map_Brush.Get_Points(ED_Map_Layer.Height, ED_Map_Brush_Shape.Point, 10, 10, 0, 0, 10, 10);
            Assert.Equal(new int[] { 10 * 11 + 10 }, corner);
        }

        /// <summary>
        /// 展开区出图的采样点直接跳过——不出现负下标、不出界，点数 == 图内命中数。
        /// </summary>
        [Fact]
        public void Points_Out_Of_Grid_Should_Be_Skipped()
        {
            int[] corner = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 0, 0, 2, 0, 10, 10);
            Assert.Equal(new int[] { 0, 1, 2, 10, 11, 20 }, corner);
            for (int i = 0; i < corner.Length; i = i + 1)
            {
                Assert.True(corner[i] >= 0 && corner[i] < 100, "越界下标 " + corner[i]);
            }
        }

        /// <summary>
        /// 确定性——同一输入重复调用得到同一序列；采样集不同层不同（点阵密度 4 倍 / 顶点错半格）。
        /// </summary>
        [Fact]
        public void Same_Input_Should_Repeat_Same_Points()
        {
            int[] first = ED_Map_Brush.Get_Points(ED_Map_Layer.Pass, ED_Map_Brush_Shape.Circle, 40, 30, 3, 0, 10, 10);
            int[] second = ED_Map_Brush.Get_Points(ED_Map_Layer.Pass, ED_Map_Brush_Shape.Circle, 40, 30, 3, 0, 10, 10);
            Assert.Equal(first, second);

            int[] terrain = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 5, 5, 3, 0, 10, 10);
            Assert.True(terrain.Length != first.Length, "通行层与地形层采样集应不同");
        }

        /// <summary>
        /// 笔刷类型重载——16 个类型各与形状重载同参同集（圆 1..8 / 矩形 7 组各按半尺寸换算）。
        /// </summary>
        [Fact]
        public void Brush_Types_Should_Match_Shape_Overload()
        {
            for (int radius = 1; radius <= 8; radius = radius + 1)
            {
                ED_Map_Brush_Type type = (ED_Map_Brush_Type)radius;
                int[] by_type = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, type, 20, 20, 64, 64);
                int[] by_shape = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Circle, 20, 20, radius, 0, 64, 64);
                Assert.Equal(by_shape, by_type);
            }

            ED_Map_Brush_Type[] rect_types = new ED_Map_Brush_Type[]
            {
                ED_Map_Brush_Type.Rect_3_3, ED_Map_Brush_Type.Rect_3_5, ED_Map_Brush_Type.Rect_5_3,
                ED_Map_Brush_Type.Rect_5_5, ED_Map_Brush_Type.Rect_3_7, ED_Map_Brush_Type.Rect_7_3,
                ED_Map_Brush_Type.Rect_7_7
            };
            int[,] rect_halves = new int[,] { { 1, 1 }, { 1, 2 }, { 2, 1 }, { 2, 2 }, { 1, 3 }, { 3, 1 }, { 3, 3 } };
            for (int i = 0; i < rect_types.Length; i = i + 1)
            {
                int[] by_type = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, rect_types[i], 20, 20, 64, 64);
                int[] by_shape = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Shape.Rect, 20, 20, rect_halves[i, 0], rect_halves[i, 1], 64, 64);
                Assert.Equal(by_shape, by_type);
            }

            int[] point = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, ED_Map_Brush_Type.Point, 20, 20, 64, 64);
            Assert.Equal(new int[] { 20 * 64 + 20 }, point);
        }

        /// <summary>
        /// 笔刷类型枚举边界——16 值皆有效（中心点必在集内），枚举外值（16 / -1）返回空数组。
        /// </summary>
        [Fact]
        public void Unknown_Brush_Type_Should_Return_Empty()
        {
            for (int code = 0; code <= 15; code = code + 1)
            {
                int[] points = ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, (ED_Map_Brush_Type)code, 30, 30, 64, 64);
                Assert.True(points.Length > 0, "类型 " + code + " 无采样点");
            }
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, (ED_Map_Brush_Type)16, 30, 30, 64, 64));
            Assert.Empty(ED_Map_Brush.Get_Points(ED_Map_Layer.Terrain, (ED_Map_Brush_Type)(-1), 30, 30, 64, 64));
        }
        /// <summary>
        /// 笔刷类型键——16 个类型各一小写键（= 枚举名小写）、两两不重复；枚举外值（16 / -1）返回空串（K129）。
        /// </summary>
        [Fact]
        public void Type_Keys_Should_Cover_Sixteen_Types()
        {
            System.Collections.Generic.HashSet<string> keys = new System.Collections.Generic.HashSet<string>();
            for (int code = 0; code <= 15; code = code + 1)
            {
                ED_Map_Brush_Type type = (ED_Map_Brush_Type)code;
                string key = ED_Map_Brush.Get_Type_Key(type);
                Assert.Equal(type.ToString().ToLowerInvariant(), key);
                Assert.True(keys.Add(key), "类型键重复：" + key);
            }
            Assert.Equal("point", ED_Map_Brush.Get_Type_Key(ED_Map_Brush_Type.Point));
            Assert.Equal("circle_1", ED_Map_Brush.Get_Type_Key(ED_Map_Brush_Type.Circle_1));
            Assert.Equal("circle_8", ED_Map_Brush.Get_Type_Key(ED_Map_Brush_Type.Circle_8));
            Assert.Equal("rect_3_3", ED_Map_Brush.Get_Type_Key(ED_Map_Brush_Type.Rect_3_3));
            Assert.Equal("rect_7_7", ED_Map_Brush.Get_Type_Key(ED_Map_Brush_Type.Rect_7_7));
            Assert.Equal(string.Empty, ED_Map_Brush.Get_Type_Key((ED_Map_Brush_Type)16));
            Assert.Equal(string.Empty, ED_Map_Brush.Get_Type_Key((ED_Map_Brush_Type)(-1)));
        }
    }
}
