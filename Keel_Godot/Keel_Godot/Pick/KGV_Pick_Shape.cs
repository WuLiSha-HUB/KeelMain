using System;

namespace Keel_Godot
{
    /// <summary>
    /// 点击盒形状——操作层选号用的几何体，与碰撞体积无关。
    /// </summary>
    public enum KGV_Pick_Shape
    {
        /// <summary>
        /// 竖直圆柱：底面圆 + 高度。
        /// </summary>
        Cylinder = 0,

        /// <summary>
        /// 方形柱：底面正方形（半边长 = 半径）+ 高度。
        /// </summary>
        Box = 1,
    }
}
