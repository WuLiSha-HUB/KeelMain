using Xunit;

namespace Keel_Editor_Core.Tests
{
    /// <summary>
    /// 轨道相机四参钳制——距离 / 俯仰越界即钳回、偏航归一到 [0, 360 度)、焦点不钳。
    /// 负例：越界不钳即红。
    /// </summary>
    public sealed class ED_Camera_State_Tests
    {
        /// <summary>
        /// 距离与俯仰越界被钳回边界——上下各一例，返回值标出发生过钳制。
        /// </summary>
        [Fact]
        public void Clamp_Should_Clamp_Distance_And_Pitch()
        {
            ED_Camera_State low = ED_Camera_State.Create_Default(0, 0);
            low.Distance = ED_Camera_State.Distance_Min - 1;
            low.Pitch = ED_Camera_State.Pitch_Min - 1;
            Assert.True(ED_Camera_State.Clamp(ref low));
            Assert.Equal(ED_Camera_State.Distance_Min, low.Distance);
            Assert.Equal(ED_Camera_State.Pitch_Min, low.Pitch);

            ED_Camera_State high = ED_Camera_State.Create_Default(0, 0);
            high.Distance = ED_Camera_State.Distance_Max + 1;
            high.Pitch = ED_Camera_State.Pitch_Max + 1;
            Assert.True(ED_Camera_State.Clamp(ref high));
            Assert.Equal(ED_Camera_State.Distance_Max, high.Distance);
            Assert.Equal(ED_Camera_State.Pitch_Max, high.Pitch);
        }

        /// <summary>
        /// 合法值不钳——返回值假，四参原样。
        /// </summary>
        [Fact]
        public void Clamp_Should_Keep_Valid_State()
        {
            ED_Camera_State state = ED_Camera_State.Create_Default(12000, -3000);
            Assert.False(ED_Camera_State.Clamp(ref state));
            Assert.Equal(ED_Camera_State.Create_Default(12000, -3000).Distance, state.Distance);
            Assert.Equal(12000, state.Focus_X);
            Assert.Equal(-3000, state.Focus_Y);
            Assert.Equal(30000, state.Pitch);
            Assert.Equal(0, state.Yaw);
        }

        /// <summary>
        /// 偏航归一到 [0, 360 度)——负角与超一圈各一例。
        /// </summary>
        [Fact]
        public void Clamp_Should_Normalize_Yaw()
        {
            ED_Camera_State negative = ED_Camera_State.Create_Default(0, 0);
            negative.Yaw = -1000;
            Assert.True(ED_Camera_State.Clamp(ref negative));
            Assert.Equal(359000, negative.Yaw);

            ED_Camera_State over = ED_Camera_State.Create_Default(0, 0);
            over.Yaw = 370000;
            Assert.True(ED_Camera_State.Clamp(ref over));
            Assert.Equal(10000, over.Yaw);
        }

        /// <summary>
        /// 焦点不钳——超出地图的焦点值原样保留，不返回钳制。
        /// </summary>
        [Fact]
        public void Clamp_Should_Not_Clamp_Focus()
        {
            ED_Camera_State state = ED_Camera_State.Create_Default(0, 0);
            state.Focus_X = 999999;
            state.Focus_Y = -999999;
            Assert.False(ED_Camera_State.Clamp(ref state));
            Assert.Equal(999999, state.Focus_X);
            Assert.Equal(-999999, state.Focus_Y);
        }

        /// <summary>
        /// 初值——距离 500 米、俯仰 30 度、偏航 0 度、焦点按入参。
        /// </summary>
        [Fact]
        public void Create_Default_Should_Give_Documented_Values()
        {
            ED_Camera_State state = ED_Camera_State.Create_Default(1000, 2000);
            Assert.Equal(500000, state.Distance);
            Assert.Equal(500000, state.View_Distance);
            Assert.Equal(30000, state.Pitch);
            Assert.Equal(0, state.Yaw);
            Assert.Equal(1000, state.Focus_X);
            Assert.Equal(2000, state.Focus_Y);
        }

        /// <summary>
        /// 镜头裁剪距离越界被钳回边界——上下各一例（K150）。
        /// </summary>
        [Fact]
        public void Clamp_Should_Clamp_View_Distance()
        {
            ED_Camera_State low = ED_Camera_State.Create_Default(0, 0);
            low.View_Distance = ED_Camera_State.View_Distance_Min - 1;
            Assert.True(ED_Camera_State.Clamp(ref low));
            Assert.Equal(ED_Camera_State.View_Distance_Min, low.View_Distance);

            ED_Camera_State high = ED_Camera_State.Create_Default(0, 0);
            high.View_Distance = ED_Camera_State.View_Distance_Max + 1;
            Assert.True(ED_Camera_State.Clamp(ref high));
            Assert.Equal(ED_Camera_State.View_Distance_Max, high.View_Distance);
        }
    }
}
