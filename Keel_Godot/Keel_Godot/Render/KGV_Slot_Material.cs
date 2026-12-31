using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 槽材质——资产导入材质的副本，开「顶点色作反照率」使逐实例色（槽基色 / 高亮 / 选中）生效。
    /// </summary>
    public static class KGV_Slot_Material
    {
        /// <summary>
        /// 造可施加实例色的材质副本——原材质为 StandardMaterial3D 即复制，否则新建默认材质。
        /// </summary>
        /// <param name="source">导入材质（可空）。</param>
        /// <returns>顶点色作反照率 · PerPixel 的材质副本。</returns>
        public static Material Make(Material? source)
        {
            StandardMaterial3D? standard = source as StandardMaterial3D;
            StandardMaterial3D result;
            if (standard != null)
            {
                result = (StandardMaterial3D)standard.Duplicate();
            }
            else
            {
                result = new StandardMaterial3D();
            }
            result.VertexColorUseAsAlbedo = true;
            result.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
            return result;
        }
    }
}
