using System;
using System.Collections.Generic;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 资产槽网格读取——读 PackedScene（.glb 的资源路径即 .glb 本身）→ 递归收集全部 MeshInstance3D 的 surface，
    /// 按 material 名（槽名）分块 → 每槽一张单 surface 网格（节点变换烘进顶点）。
    /// 槽名 Ordinal 升序；不存在 / 加载失败 / 无网格 → null + error（不静默）。
    /// </summary>
    public static class KGV_Slot_Mesh_Reader
    {
        /// <summary>
        /// 读资产槽网格——每个槽的单 surface 网格已挂顶点色作反照率的材质副本。
        /// </summary>
        /// <param name="path">资源路径（res://）；.glb 的资源路径即 .glb 本身。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>槽网格数组（槽名 Ordinal 升序）；不存在 / 加载失败 / 无网格返回 null。</returns>
        public static KGV_Slot_Mesh[]? Read(string path, out string error)
        {
            error = string.Empty;
            if (ResourceLoader.Exists(path) == false)
            {
                error = "资源不存在 ｜ " + path;
                return null;
            }
            PackedScene? scene = ResourceLoader.Load<PackedScene>(path);
            if (scene == null)
            {
                error = "资源不是 PackedScene ｜ " + path;
                return null;
            }
            Node? root = scene.Instantiate();
            if (root == null)
            {
                error = "场景实例化失败 ｜ " + path;
                return null;
            }
            SortedDictionary<string, SurfaceTool> tools = new SortedDictionary<string, SurfaceTool>(StringComparer.Ordinal);
            SortedDictionary<string, Material> materials = new SortedDictionary<string, Material>(StringComparer.Ordinal);
            Collect_Surfaces(root, Transform3D.Identity, tools, materials);
            root.Free();
            if (tools.Count == 0)
            {
                error = "资产无网格 ｜ " + path;
                return null;
            }
            KGV_Slot_Mesh[] slots = new KGV_Slot_Mesh[tools.Count];
            int index = 0;
            foreach (KeyValuePair<string, SurfaceTool> pair in tools)
            {
                Material? source = null;
                materials.TryGetValue(pair.Key, out source);
                ArrayMesh slot_mesh = new ArrayMesh();
                pair.Value.SetMaterial(KGV_Slot_Material.Make(source));
                pair.Value.Commit(slot_mesh);
                slots[index] = new KGV_Slot_Mesh(pair.Key, slot_mesh, source);
                index = index + 1;
            }
            return slots;
        }

        /// <summary>
        /// 递归收集场景全部网格的 surface——按 material 名（槽名）分块，累乘节点变换。
        /// </summary>
        /// <param name="node">当前节点。</param>
        /// <param name="parent_transform">父级累乘变换。</param>
        /// <param name="tools">按槽名分块的 SurfaceTool 表（累积）。</param>
        /// <param name="materials">按槽名分块的导入材质表（累积）。</param>
        private static void Collect_Surfaces(Node node, Transform3D parent_transform,
            SortedDictionary<string, SurfaceTool> tools, SortedDictionary<string, Material> materials)
        {
            Transform3D local = parent_transform;
            Node3D? node3d = node as Node3D;
            if (node3d != null)
            {
                local = parent_transform * node3d.Transform;
            }
            MeshInstance3D? mesh_node = node as MeshInstance3D;
            if (mesh_node != null && mesh_node.Mesh != null)
            {
                Mesh mesh = mesh_node.Mesh;
                for (int surface = 0; surface < mesh.GetSurfaceCount(); surface = surface + 1)
                {
                    Material? material = mesh.SurfaceGetMaterial(surface);
                    string slot = string.Empty;
                    if (material != null)
                    {
                        slot = material.ResourceName;
                    }
                    SurfaceTool? tool = null;
                    if (tools.TryGetValue(slot, out tool) == false)
                    {
                        tool = new SurfaceTool();
                        tool.Begin(Mesh.PrimitiveType.Triangles);
                        tools.Add(slot, tool);
                        materials.Add(slot, material!);
                    }
                    tool.AppendFrom(mesh, surface, local);
                }
            }
            foreach (Node child in node.GetChildren())
            {
                Collect_Surfaces(child, local, tools, materials);
            }
        }
    }
}
