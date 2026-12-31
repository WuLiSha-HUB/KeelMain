using Keel_Godot;
using Xunit;

namespace Keel_Godot.Tests
{
    /// <summary>
    /// 轨道相机算术——位姿换算与四种手势原语在 Keel_Godot 侧的单点判定。
    /// 负例：算式符号写反 / 钳制缺失即红。
    /// </summary>
    public sealed class KGV_Camera_Math_Tests
    {
        /// <summary>
        /// 初值位姿——距离 500 米、俯仰 30 度、偏航 0 度、焦点原点：俯视看向 -Z。
        /// </summary>
        [Fact]
        public void Get_Pose_Should_Match_Default_State()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            KGV_Camera_Pose pose = KGV_Camera_Math.Get_Pose(state);
            Assert.Equal(0, pose.Eye_X);
            Assert.Equal(250000, pose.Eye_Y);
            Assert.Equal(433000, pose.Eye_Z);
            Assert.Equal(0, pose.Forward_X);
            Assert.Equal(-500, pose.Forward_Y);
            Assert.Equal(-866, pose.Forward_Z);
        }

        /// <summary>
        /// 平移——偏航 0 时横移 20 像素把焦点沿 -X 挪 11 个单位（11 × 1000 定点）。
        /// </summary>
        [Fact]
        public void Pan_Should_Move_Focus_By_Scale()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            KGV_Camera_Math.Pan(ref state, 20, 0);
            Assert.Equal(-11000, state.Focus_X);
            Assert.Equal(0, state.Focus_Y);
        }

        /// <summary>
        /// 平移随偏航转向——偏航 90 度时同一横移改的是 Z 轴焦点。
        /// </summary>
        [Fact]
        public void Pan_Should_Follow_Yaw()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            state.Yaw = 90000;
            KGV_Camera_Math.Pan(ref state, 20, 0);
            Assert.Equal(0, state.Focus_X);
            Assert.Equal(11000, state.Focus_Y);
        }

        /// <summary>
        /// 旋转——拖动方向与镜头转向一致：横移 10 像素偏航 -2000（向右拖向右转），纵移 10 像素俯仰 +2000（向下拖俯角变大）。
        /// </summary>
        [Fact]
        public void Rotate_Should_Change_Yaw_And_Pitch()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            KGV_Camera_Math.Rotate(ref state, 10, 0);
            Assert.Equal(KGV_Camera_State.Yaw_Full - 2000, state.Yaw);
            Assert.Equal(30000, state.Pitch);

            KGV_Camera_Math.Rotate(ref state, 0, 10);
            Assert.Equal(32000, state.Pitch);
        }

        /// <summary>
        /// 滚轮缩放——正一格拉近（乘 4/5），负一格拉远（乘 5/4）；越界由钳制兜住。
        /// </summary>
        [Fact]
        public void Zoom_Steps_Should_Scale_Distance()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            KGV_Camera_Math.Zoom_Steps(ref state, 1);
            Assert.Equal(400000, state.Distance);

            KGV_Camera_Math.Zoom_Steps(ref state, -1);
            Assert.Equal(500000, state.Distance);

            KGV_Camera_Math.Zoom_Steps(ref state, -100);
            Assert.Equal(KGV_Camera_State.Distance_Max, state.Distance);
        }

        /// <summary>
        /// 拖拽缩放——系数下限 0.5，往下一路拖也不越界。
        /// </summary>
        [Fact]
        public void Zoom_Drag_Should_Clamp_Factor()
        {
            KGV_Camera_State state = KGV_Camera_State.Create_Default(0, 0);
            KGV_Camera_Math.Zoom_Drag(ref state, -400);
            Assert.Equal(250000, state.Distance);
        }

        /// <summary>
        /// 查表三角——30 度正弦 500、余弦 866（×1000 定点）。
        /// </summary>
        [Fact]
        public void Sin_And_Cos_Should_Match_Table()
        {
            Assert.Equal(500, KGV_Camera_Math.Sin(30000));
            Assert.Equal(866, KGV_Camera_Math.Cos(30000));
            Assert.Equal(0, KGV_Camera_Math.Sin(0));
            Assert.Equal(1000, KGV_Camera_Math.Cos(0));
            Assert.Equal(-500, KGV_Camera_Math.Sin(210000));
        }
    }
}
