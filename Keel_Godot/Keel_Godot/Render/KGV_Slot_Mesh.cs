using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 单槽网格——按 GLB material 名（槽名）分块后的一槽：槽名 · 单 surface 网格 · 导入材质。
    /// 由 <see cref="KGV_Slot_Mesh_Reader.Read"/> 产出；槽名白名单口径 → docs/art-asset-spec.md §四。
    /// </summary>
    public readonly struct KGV_Slot_Mesh
    {
        /// <summary>
        /// 槽名（GLB material 名 · Ordinal 匹配）。
        /// </summary>
        public readonly string Slot_Name;

        /// <summary>
        /// 该槽的单 surface 网格（节点变换已烘进顶点 · surface 材质 = 顶点色作反照率的副本）。
        /// </summary>
        public readonly ArrayMesh Mesh;

        /// <summary>
        /// 导入材质（原材质 · 可空——副本由 <see cref="KGV_Slot_Material.Make"/> 产出）。
        /// </summary>
        public readonly Material? Source_Material;

        /// <summary>
        /// 构造一个槽网格。
        /// </summary>
        /// <param name="slot_name">槽名。</param>
        /// <param name="mesh">单 surface 网格。</param>
        /// <param name="source_material">导入材质（可空）。</param>
        public KGV_Slot_Mesh(string slot_name, ArrayMesh mesh, Material? source_material)
        {
            Slot_Name = slot_name;
            Mesh = mesh;
            Source_Material = source_material;
        }
    }
}
