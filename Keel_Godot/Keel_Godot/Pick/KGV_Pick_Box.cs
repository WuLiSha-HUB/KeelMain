using System;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 单个可点选目标的点击盒——底面中心 + 形状 + 尺寸。
    /// 底面中心取单位落点，盒沿 +Y（Godot 坐标）向上生长；与碰撞体积无关。
    /// </summary>
    public readonly struct KGV_Pick_Box
    {
        /// <summary>
        /// 单元号——点选结果输出的编号，0 表示无效。
        /// </summary>
        public readonly int Unit_Id;

        /// <summary>
        /// 形状。
        /// </summary>
        public readonly KGV_Pick_Shape Shape;

        /// <summary>
        /// 底面中心（世界坐标）。
        /// </summary>
        public readonly Vector3 Bottom;

        /// <summary>
        /// 圆柱半径 / 方柱半边长。
        /// </summary>
        public readonly float Radius;

        /// <summary>
        /// 盒高（自底面向上）。
        /// </summary>
        public readonly float Height;

        /// <summary>
        /// 构造一个点击盒。
        /// </summary>
        /// <param name="unit_id">单元号。</param>
        /// <param name="shape">形状。</param>
        /// <param name="bottom">底面中心（世界坐标）。</param>
        /// <param name="radius">圆柱半径 / 方柱半边长。</param>
        /// <param name="height">盒高。</param>
        public KGV_Pick_Box(int unit_id, KGV_Pick_Shape shape, Vector3 bottom, float radius, float height)
        {
            Unit_Id = unit_id;
            Shape = shape;
            Bottom = bottom;
            Radius = radius;
            Height = height;
        }
    }
}
