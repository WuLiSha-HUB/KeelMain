using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// 占位几何生成器——资产缺失时的替代几何与配色（口径 → docs/asset-spec.md §五 / §六）。
    /// 一套实现两种用法：K61 的占位替代、K68 的 debug 对照叠加；参数只取类型事实量，
    /// 不读模型包围盒（从模型量尺寸再对比模型是自证）。
    /// </summary>
    public static class EDG_Placeholder
    {
        /// <summary>
        /// 占位几何透明度——半透明虚影口径，与 TG 侧一致。
        /// </summary>
        public const float Deco_Alpha = 0.35f;

        /// <summary>
        /// 单位装饰柱——半径 1 · 高 1 · 原点在中心；实例按 radius / height 缩放即可（asset-spec §五 deco 行）。
        /// 材质走顶点色（`tint` 经 SetInstanceColor 逐实例上色），不透明排序只按材质统一给。
        /// </summary>
        /// <returns>装饰柱网格。</returns>
        public static CylinderMesh Build_Deco_Mesh()
        {
            CylinderMesh cylinder = new CylinderMesh();
            cylinder.TopRadius = 1.0f;
            cylinder.BottomRadius = 1.0f;
            cylinder.Height = 1.0f;
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = new Color(1.0f, 1.0f, 1.0f, Deco_Alpha);
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.VertexColorUseAsAlbedo = true;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            cylinder.Material = material;
            return cylinder;
        }

        /// <summary>
        /// 占位配色——按类型参数 `tint` 区分树种 / 岩石 / 灌木；色值与 TG 侧同口径。
        /// </summary>
        /// <param name="tint">类型参数 tint。</param>
        /// <returns>颜色（半透明由材质统一给）。</returns>
        public static Color Deco_Color(int tint)
        {
            if (tint == 1)
            {
                return new Color(0.30f, 0.55f, 0.30f);
            }
            if (tint == 2)
            {
                return new Color(0.55f, 0.55f, 0.58f);
            }
            if (tint == 3)
            {
                return new Color(0.45f, 0.60f, 0.25f);
            }
            return new Color(0.70f, 0.70f, 0.75f);
        }
    }
}
