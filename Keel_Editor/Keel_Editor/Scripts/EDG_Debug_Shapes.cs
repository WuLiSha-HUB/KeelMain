using Godot;

namespace Keel_Editor
{
    /// <summary>
    /// debug 对照层几何生成器（K68）——四层各一套网格与材质（阻挡 / 半径 / 高度 / 点击盒线框），参数只取类型事实量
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
        /// 点击盒圆周分段数——圆柱上下两圆各按此数折线近似。
        /// </summary>
        public const int Pick_Circle_Segments = 24;

        /// <summary>
        /// 点击盒方柱线框——底面 4 边 + 顶面 4 边 + 4 根竖线（共 12 条边）。
        /// 单位网格：X / Z 取 [-1, 1]、Y 取 [0, 1]——实例按 (pick_radius, pick_height, pick_radius) 缩放。
        /// </summary>
        /// <returns>线框网格。</returns>
        public static ArrayMesh Build_Pick_Box_Mesh()
        {
            Vector3[] points = new Vector3[24];
            int cursor = 0;
            Vector3[] bottom = new Vector3[4];
            bottom[0] = new Vector3(-1.0f, 0.0f, -1.0f);
            bottom[1] = new Vector3(1.0f, 0.0f, -1.0f);
            bottom[2] = new Vector3(1.0f, 0.0f, 1.0f);
            bottom[3] = new Vector3(-1.0f, 0.0f, 1.0f);
            for (int i = 0; i < 4; i = i + 1)
            {
                Vector3 a = bottom[i];
                Vector3 b = bottom[(i + 1) % 4];
                Add_Pick_Segment(points, ref cursor, a, b);
                Add_Pick_Segment(points, ref cursor, new Vector3(a.X, 1.0f, a.Z), new Vector3(b.X, 1.0f, b.Z));
                Add_Pick_Segment(points, ref cursor, a, new Vector3(a.X, 1.0f, a.Z));
            }
            return Build_Pick_Mesh(points);
        }

        /// <summary>
        /// 点击盒圆柱线框——上下两个圆形描边 + 左上 / 左下 / 右上 / 右下四根高度线。
        /// 单位网格：底面圆心在原点、半径 1 在 XZ 平面、Y 取 [0, 1]——实例按 (pick_radius, pick_height, pick_radius) 缩放。
        /// </summary>
        /// <returns>线框网格。</returns>
        public static ArrayMesh Build_Pick_Cylinder_Mesh()
        {
            int segments = Pick_Circle_Segments;
            Vector3[] points = new Vector3[segments * 4 + 8];
            int cursor = 0;
            for (int i = 0; i < segments; i = i + 1)
            {
                float angle_0 = Mathf.Tau * (float)i / (float)segments;
                float angle_1 = Mathf.Tau * (float)(i + 1) / (float)segments;
                Vector3 low_0 = new Vector3(Mathf.Cos(angle_0), 0.0f, Mathf.Sin(angle_0));
                Vector3 low_1 = new Vector3(Mathf.Cos(angle_1), 0.0f, Mathf.Sin(angle_1));
                Add_Pick_Segment(points, ref cursor, low_0, low_1);
                Add_Pick_Segment(points, ref cursor, new Vector3(low_0.X, 1.0f, low_0.Z), new Vector3(low_1.X, 1.0f, low_1.Z));
            }
            for (int i = 0; i < 4; i = i + 1)
            {
                float angle = Mathf.Pi * 0.25f + Mathf.Pi * 0.5f * (float)i;
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                Add_Pick_Segment(points, ref cursor, new Vector3(x, 0.0f, z), new Vector3(x, 1.0f, z));
            }
            return Build_Pick_Mesh(points);
        }

        /// <summary>
        /// 追加一条线框线段——每条线两点，按 `PrimitiveType.Lines` 的成对布局写入。
        /// </summary>
        /// <param name="points">顶点缓冲。</param>
        /// <param name="cursor">游标（引用回写）。</param>
        /// <param name="from">起点。</param>
        /// <param name="to">终点。</param>
        private static void Add_Pick_Segment(Vector3[] points, ref int cursor, Vector3 from, Vector3 to)
        {
            points[cursor] = from;
            points[cursor + 1] = to;
            cursor = cursor + 2;
        }

        /// <summary>
        /// 由成对顶点组出点击盒线框网格——红色无光照材质，`PrimitiveType.Lines`。
        /// </summary>
        /// <param name="points">顶点数组（每两点一条线段）。</param>
        /// <returns>线框网格。</returns>
        private static ArrayMesh Build_Pick_Mesh(Vector3[] points)
        {
            Godot.Collections.Array arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points;
            ArrayMesh mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Lines, arrays);
            mesh.SurfaceSetMaterial(0, Build_Pick_Material());
            return mesh;
        }

        /// <summary>
        /// 点击盒线框材质——红色 · 无光照（线框不做透明混合）。
        /// </summary>
        /// <returns>材质。</returns>
        private static StandardMaterial3D Build_Pick_Material()
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = EDG_Colors.Debug_Pick;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return material;
        }

        /// <summary>
        /// 预选闪烁档点击盒线框材质——黄色 · 无光照（hover 黄框覆盖层专用）。
        /// </summary>
        /// <returns>材质。</returns>
        public static StandardMaterial3D Build_Pick_Hover_Material()
        {
            StandardMaterial3D material = new StandardMaterial3D();
            material.AlbedoColor = EDG_Colors.Debug_Pick_Hover;
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            return material;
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
