namespace Keel_Editor_Core
{
    /// <summary>
    /// 行为注册表——三型行为按类型键取实现（K131）；键是唯一定名处（`flatten` / `cliff` / `line`）。
    /// 三型的实现体在 K132 / K133 / K134 落——当前 `Apply` 一律拒（占位），键与类型已就位。
    /// </summary>
    public static class ED_Map_Op_Registry
    {
        /// <summary>
        /// 已注册的行为实现——按键 `Get_Key()` 匹配，类型与键由 `Get_Type_Key` 单点定义。
        /// </summary>
        private static readonly ED_Map_Op[] _ops = new ED_Map_Op[]
        {
            new Op_Flatten(),
            new Op_Cliff(),
            new Op_Line()
        };

        /// <summary>
        /// 行为类型键——三型各一小写稳定键（`flatten` · `cliff` · `line`）；未知类型返回空串。
        /// </summary>
        /// <param name="type">行为类型。</param>
        /// <returns>行为类型键；未知类型返回空串。</returns>
        public static string Get_Type_Key(ED_Map_Op_Type type)
        {
            if (type == ED_Map_Op_Type.Flatten)
            {
                return "flatten";
            }
            if (type == ED_Map_Op_Type.Cliff)
            {
                return "cliff";
            }
            if (type == ED_Map_Op_Type.Line)
            {
                return "line";
            }
            return string.Empty;
        }

        /// <summary>
        /// 按键取行为实现——名称匹配走 `StringComparison.Ordinal`；未命中返回 null（查空出声由调用方做）。
        /// </summary>
        /// <param name="key">行为键（`flatten` / `cliff` / `line`）。</param>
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
        /// 平整化实现——K132 落实现；当前只占位（Apply 恒拒）。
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
            /// 执行行为——K132 落实现；当前占位恒拒。
            /// </summary>
            /// <param name="model">地图可写副本。</param>
            /// <param name="args">行为入参。</param>
            /// <returns>当前恒 `Edit_Rejected`。</returns>
            public ED_Map_Edit_Result Apply(ED_Map_Edit_Model model, ED_Map_Op_Args args)
            {
                return ED_Map_Edit_Result.Edit_Rejected;
            }
        }

        /// <summary>
        /// 悬崖实现——K133 落实现；当前只占位（Apply 恒拒）。
        /// </summary>
        private sealed class Op_Cliff : ED_Map_Op
        {
            /// <summary>
            /// 读行为类型。
            /// </summary>
            /// <returns>行为类型。</returns>
            public ED_Map_Op_Type Get_Type()
            {
                return ED_Map_Op_Type.Cliff;
            }

            /// <summary>
            /// 读行为键。
            /// </summary>
            /// <returns>行为键。</returns>
            public string Get_Key()
            {
                return ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Cliff);
            }

            /// <summary>
            /// 执行行为——K133 落实现；当前占位恒拒。
            /// </summary>
            /// <param name="model">地图可写副本。</param>
            /// <param name="args">行为入参。</param>
            /// <returns>当前恒 `Edit_Rejected`。</returns>
            public ED_Map_Edit_Result Apply(ED_Map_Edit_Model model, ED_Map_Op_Args args)
            {
                return ED_Map_Edit_Result.Edit_Rejected;
            }
        }

        /// <summary>
        /// 划线实现——K134 落实现；当前只占位（Apply 恒拒）。
        /// </summary>
        private sealed class Op_Line : ED_Map_Op
        {
            /// <summary>
            /// 读行为类型。
            /// </summary>
            /// <returns>行为类型。</returns>
            public ED_Map_Op_Type Get_Type()
            {
                return ED_Map_Op_Type.Line;
            }

            /// <summary>
            /// 读行为键。
            /// </summary>
            /// <returns>行为键。</returns>
            public string Get_Key()
            {
                return ED_Map_Op_Registry.Get_Type_Key(ED_Map_Op_Type.Line);
            }

            /// <summary>
            /// 执行行为——K134 落实现；当前占位恒拒。
            /// </summary>
            /// <param name="model">地图可写副本。</param>
            /// <param name="args">行为入参。</param>
            /// <returns>当前恒 `Edit_Rejected`。</returns>
            public ED_Map_Edit_Result Apply(ED_Map_Edit_Model model, ED_Map_Op_Args args)
            {
                return ED_Map_Edit_Result.Edit_Rejected;
            }
        }
    }
}
