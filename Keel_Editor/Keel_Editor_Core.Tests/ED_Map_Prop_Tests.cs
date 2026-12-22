using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 地形刷属性状态冒烟——默认层 / 三层各自保留 / 值域按层校验 / 未知层拒绝。
    /// </summary>
    public sealed class ED_Map_Prop_Tests
    {
        /// <summary>
        /// 默认态——当前层 = 地形，三层值从 0 起。
        /// </summary>
        [Fact]
        public void Default_Should_Be_Terrain_With_Zero_Values()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);
            Assert.Equal(ED_Map_Layer.Terrain, prop.Get_Layer());
            Assert.Equal(0, prop.Get_Value());
            Assert.Equal(0, prop.Get_Layer_Value(ED_Map_Layer.Pass));
            Assert.Equal(0, prop.Get_Layer_Value(ED_Map_Layer.Terrain));
            Assert.Equal(0, prop.Get_Layer_Value(ED_Map_Layer.Height));
        }

        /// <summary>
        /// 三层各自保留——切层不丢值，回切读回原值。
        /// </summary>
        [Fact]
        public void Layers_Should_Keep_Own_Values()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);
            Assert.True(prop.Set_Value(2));
            Assert.True(prop.Set_Layer(ED_Map_Layer.Pass));
            Assert.Equal(0, prop.Get_Value());
            Assert.True(prop.Set_Value(3));
            Assert.True(prop.Set_Layer(ED_Map_Layer.Height));
            Assert.True(prop.Set_Value(1250));

            Assert.True(prop.Set_Layer(ED_Map_Layer.Terrain));
            Assert.Equal(2, prop.Get_Value());
            Assert.Equal(3, prop.Get_Layer_Value(ED_Map_Layer.Pass));
            Assert.Equal(1250, prop.Get_Layer_Value(ED_Map_Layer.Height));
        }

        /// <summary>
        /// 值域按层校验——地形 0..Terrain_Count · 通行 0..3 · 高度任意 int；越界拒且不改原值。
        /// </summary>
        [Fact]
        public void Set_Value_Should_Validate_By_Layer()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);

            Assert.True(prop.Set_Value(2));
            Assert.False(prop.Set_Value(-1));
            Assert.False(prop.Set_Value(4));
            Assert.Equal(2, prop.Get_Value());
            Assert.True(prop.Set_Value(0));
            Assert.True(prop.Set_Value(3));

            Assert.True(prop.Set_Layer(ED_Map_Layer.Pass));
            Assert.False(prop.Set_Value(-1));
            Assert.False(prop.Set_Value(4));
            Assert.Equal(0, prop.Get_Value());
            Assert.True(prop.Set_Value(0));
            Assert.True(prop.Set_Value(3));
            Assert.Equal(3, prop.Get_Value());

            Assert.True(prop.Set_Layer(ED_Map_Layer.Height));
            Assert.True(prop.Set_Value(int.MinValue));
            Assert.Equal(int.MinValue, prop.Get_Value());
            Assert.True(prop.Set_Value(int.MaxValue));
            Assert.Equal(int.MaxValue, prop.Get_Value());

            Assert.True(prop.Set_Layer(ED_Map_Layer.Terrain));
            Assert.Equal(3, prop.Get_Value());
        }

        /// <summary>
        /// 未知属性层拒绝——强转越界值：Set_Layer 拒且不改当前层，读面回落 0 / 空串 / false。
        /// </summary>
        [Fact]
        public void Set_Layer_Should_Reject_Unknown_Layer()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);
            Assert.False(prop.Set_Layer((ED_Map_Layer)9));
            Assert.False(prop.Set_Layer((ED_Map_Layer)(-1)));
            Assert.Equal(ED_Map_Layer.Terrain, prop.Get_Layer());
            Assert.Equal(0, prop.Get_Layer_Value((ED_Map_Layer)9));
            Assert.False(prop.Is_Valid_Value((ED_Map_Layer)9, 0));
            Assert.Equal(string.Empty, prop.Get_Layer_Key((ED_Map_Layer)9));
        }

        /// <summary>
        /// 属性层键——三值稳定字符串。
        /// </summary>
        [Fact]
        public void Get_Layer_Key_Should_Return_Three_Keys()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);
            Assert.Equal("pass", prop.Get_Layer_Key(ED_Map_Layer.Pass));
            Assert.Equal("terrain", prop.Get_Layer_Key(ED_Map_Layer.Terrain));
            Assert.Equal("height", prop.Get_Layer_Key(ED_Map_Layer.Height));
        }

        /// <summary>
        /// 笔刷类型——默认单点；可切 16 值；枚举外拒绝且不改原值。
        /// </summary>
        [Fact]
        public void Brush_Type_Default_And_Set_Should_Work()
        {
            ED_Map_Prop prop = new ED_Map_Prop(3);
            Assert.Equal(ED_Map_Brush_Type.Point, prop.Get_Brush_Type());
            Assert.True(prop.Set_Brush_Type(ED_Map_Brush_Type.Circle_3));
            Assert.Equal(ED_Map_Brush_Type.Circle_3, prop.Get_Brush_Type());
            Assert.True(prop.Set_Brush_Type(ED_Map_Brush_Type.Rect_7_7));
            Assert.Equal(ED_Map_Brush_Type.Rect_7_7, prop.Get_Brush_Type());
            Assert.False(prop.Set_Brush_Type((ED_Map_Brush_Type)16));
            Assert.False(prop.Set_Brush_Type((ED_Map_Brush_Type)(-1)));
            Assert.Equal(ED_Map_Brush_Type.Rect_7_7, prop.Get_Brush_Type());
        }
    }
}
