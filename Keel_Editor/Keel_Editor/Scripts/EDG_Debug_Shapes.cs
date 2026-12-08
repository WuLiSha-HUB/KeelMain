using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// debug 对照层几何生成器（K68）——三层各一套网格与材质，参数只取类型事实量
    /// （口径 → docs/asset-spec.md §六 / §八）。
    /// 与 <see cref="EDG_Placeholder"/> 分工：后者产占位替代几何，本类产事实对照叠加层；
    /// 两者共用同一套尺寸口径（radius / height 走类型参数，不从模型包围盒反量）。
    /// 颜色不在本类定义——一律取 <see cref="EDG_Colors"/> 单点。
    /// </summary>
    public static class EDG_Debug_Shapes
    {
        /// <summary>
        /// 薄片厚度（引擎单位）——阻挡格与半径盘共用。
        /// </summary>
        public const float Slice_Thickness = 0.02f;

        /// <summary>
        /// 阻挡薄片离地抬升（引擎单位）——贴地但不插入地面。
        /// </summary>
        public const float Block_Lift = 0.01f;

        /// <summary>
        /// 半径盘离地抬升（引擎单位）——与阻挡层错开，避免同平面闪烁。
        /// </summary>
        public const float Radius_Lift = 0.04f;

        /// <summary>
        /// 高度立柱半径（引擎单位）——细柱近似线框，便于从任意角度看出竖直边界。
        /// </summary>
        public const float Pole_Radius = 0.02f;

        /// <summary>
        /// 对照层透明度——半透明叠在实体几何之上，事实层与实心几何可同时读。
        /// </summary>
        public const float Layer_Alpha = 0.55f;

        /// <summary>
        /// 阻挡格薄片——1 × 薄片厚 × 1 的方盒，实例按格宽缩放。
        /// </summary>
        /// <returns>网格。</returns>
        public static BoxMesh Build_Block_Mesh()
        {
            BoxMesh box = new BoxMesh();
            box.Size = new Vector3(1.0f, Slice_Thickness, 1.0f);
            box.Material = Build_Material(EDG_Colors.Debug_Block);
            return box;
        }

        /// <summary>
        /// 半径圆盘——半径 1 · 薄片厚，实例按类型参数 radius 缩放。
        /// </summary>
        /// <returns>网格。</returns>
        public static CylinderMesh Build_Radius_Mesh()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = Slice_Thickness;
            cylinder.Material = Build_Material(EDG_Colors.Debug_Radius);
            return cylinder;
        }

        /// <summary>
        /// 高度立柱——半径 1 · 高 1，实例按 (立柱半径, height, 立柱半径) 缩放。
        /// </summary>
        /// <returns>网格。</returns>
        public static CylinderMesh Build_Height_Mesh()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = 1.0f;
            cylinder.Material = Build_Material(EDG_Colors.Debug_Height);
            return cylinder;
        }

        /// <summary>
        /// 层材质——固定层色 + 半透明 + 无光照，两侧可见（叠在实体上不被背面剔除吃掉）。
        /// </summary>
        /// <param name="layer_color">层色（来自 <see cref="EDG_Colors"/>）。</param>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Material(Color layer_color)
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(layer_color.R, layer_color.G, layer_color.B, Layer_Alpha);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            return material;
        }
    }
}
