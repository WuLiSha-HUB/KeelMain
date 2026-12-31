using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 槽实例批——一个槽的 MultiMesh（Transform3D 格式 · 逐实例色 · 块包围盒剔除）。
    /// </summary>
    public static class KGV_Slot_MultiMesh
    {
        /// <summary>
        /// 建一个槽 MultiMesh——Transform3D 格式 · 逐实例色 · 块包围盒剔除（每块一份，AABB 按块不按全图）。
        /// </summary>
        /// <param name="count">实例数。</param>
        /// <param name="mesh">网格。</param>
        /// <param name="aabb">块包围盒（CustomAabb——引擎视锥剔除按它判）。</param>
        /// <returns>已配好格式的 MultiMesh。</returns>
        public static MultiMesh Build(int count, Mesh mesh, Aabb aabb)
        {
            MultiMesh result = new MultiMesh();
            result.TransformFormat = MultiMesh.TransformFormatEnum.Transform3D;
            result.UseColors = true;
            result.InstanceCount = count;
            result.VisibleInstanceCount = count;
            result.Mesh = mesh;
            result.CustomAabb = aabb;
            return result;
        }
    }
}
