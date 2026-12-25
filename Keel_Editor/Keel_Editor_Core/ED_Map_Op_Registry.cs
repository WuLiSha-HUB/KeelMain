namespace Keel_Editor_Core
{
    /// <summary>
    /// 行为注册表——行为按类型键取实现（K131）；键是唯一定名处（`flatten`）。
    /// 实现体在 K132 落——当前 `Apply` 一律拒（占位），键与类型已就位。
    /// </summary>
    public static class ED_Map_Op_Registry
    {
        /// <summary>
        /// 已注册的行为实现——按键 `Get_Key()` 匹配，类型与键由 `Get_Type_Key` 单点定义。
        /// </summary>
        private static readonly ED_Map_Op[] _ops = new ED_Map_Op[]
        {
            new Op_Flatten()
        };

        /// <summary>
        /// 行为类型键——一小写稳定键（`flatten`）；未知类型返回空串。
        /// </summary>
        /// <param name="type">行为类型。</param>
        /// <returns>行为类型键；未知类型返回空串。</returns>
        public static string Get_Type_Key(ED_Map_Op_Type type)
        {
            if (type == ED_Map_Op_Type.Flatten)
            {
                return "flatten";
            }
            return string.Empty;
        }

        /// <summary>
        /// 按键取行为实现——名称匹配走 `StringComparison.Ordinal`；未命中返回 null（查空出声由调用方做）。
        /// </summary>
        /// <param name="key">行为键（`flatten`）。</param>
        /// <returns>行为实现；未命中返回 null。</returns>
        public static ED_Map_Op? Get(string key)
        {
            for (int i = 0; i < _ops.Length; i = i + 1)
            {
                if (string.Equals(key, _ops[i].Get_Key(), System.StringComparison.Ordinal) == true)
                {
                    return _ops[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 平整化实现——取锚点高度值，笔刷内全部顶点写成该值（K132）。
        /// </summary>
        private sealed class Op_Flatten : ED_Map_Op
        {
            /// <summary>
            /// 读行为类型。
            /// </summary>
            /// <returns>行为类型。</returns>
            public ED_Map_Op_Type Get_Type()
            {
                return ED_Map_Op_Type.Flatten;
            }

            /// <summary>
            /// 读行为键。
            /// </summary>
            /// <returns>行为键。</returns>
            public string Get_Key()
            {
                return ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Flatten);
            }

            /// <summary>
            /// 执行行为——取锚点（中心点）当前高度，笔刷覆盖的全部顶点写成该值（只改模型，不落盘）。
            /// 模型为空 / 层非 `height` / 中心图外 / 笔刷类型非法 → `Edit_Rejected`。
            /// </summary>
            /// <param name="model">地图可写副本。</param>
            /// <param name="args">行为入参（`Layer` 须 `Height`；锚点 = 中心点当前高度）。</param>
            /// <returns>`Edit_OK` 已写；`Edit_Rejected` 被拒。</returns>
            public ED_Map_Edit_Result Apply(ED_Map_Edit_Model model, ED_Map_Op_Args args)
            {
                if (model == null)
                {
                    return ED_Map_Edit_Result.Edit_Rejected;
                }
                if (args.Layer != ED_Map_Layer.Height)
                {
                    return ED_Map_Edit_Result.Edit_Rejected;
                }
                int[] points = ED_Map_Brush.Get_Points(ED_Map_Layer.Height, args.Brush_Type, args.Center_X, args.Center_Y, model.Size_X, model.Size_Y);
                if (points.Length == 0)
                {
                    return ED_Map_Edit_Result.Edit_Rejected;
                }
                int anchor = model.Get_Vertex_Height(args.Center_X, args.Center_Y);
                int stride = model.Size_X + 1;
                for (int i = 0; i < points.Length; i = i + 1)
                {
                    int vx = points[i] % stride;
                    int vy = points[i] / stride;
                    model.Set_Vertex_Height(vx, vy, anchor);
                }
                return ED_Map_Edit_Result.Edit_OK;
            }
        }
    }
}
