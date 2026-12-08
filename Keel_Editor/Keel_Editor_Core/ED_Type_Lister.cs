using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 类型清单渲染——按七类别分组列出类型号 / 类型键 / 资产键 / 参数（只读浏览视图）。
    /// 与 <see cref="ED_Set_Dump"/> 的分工：本类是「人读浏览」，后者是「可回装的标准格式全文」。
    /// </summary>
    public static class ED_Type_Lister
    {
        /// <summary>
        /// 渲染类型清单——按类别分组，空类别照样列（显示 0 类，避免「没列等于没有」）。
        /// </summary>
        /// <param name="set">实体数据集查询面。</param>
        /// <returns>多行文本。</returns>
        public static string Render(I_Entity_Set set)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#EntitySet ｜ 类型 " + set.Type_Count.ToString(CultureInfo.InvariantCulture)
                + " ｜ 资产 " + set.Asset_Count.ToString(CultureInfo.InvariantCulture)
                + " ｜ 水位 " + set.Next_Type_Id.ToString(CultureInfo.InvariantCulture) + "\n");
            Entity_Category[] categories = new Entity_Category[7];
            categories[0] = Entity_Category.Deco;
            categories[1] = Entity_Category.Breakable;
            categories[2] = Entity_Category.Pawn;
            categories[3] = Entity_Category.Projectile;
            categories[4] = Entity_Category.Item;
            categories[5] = Entity_Category.Skill;
            categories[6] = Entity_Category.Buff;
            for (int c = 0; c < categories.Length; c = c + 1)
            {
                Append_Category(builder, set, categories[c]);
            }
            return builder.ToString();
        }

        /// <summary>
        /// 取参数的值的文本形态——按类型字符选择取值入口（`list` 与 `dump` 共用）。
        /// </summary>
        /// <param name="set">实体数据集查询面。</param>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <param name="kind">类型字符（`l` / `i` / `b` / `s`）。</param>
        /// <returns>值的文本形态；类型字符未知时为空串。</returns>
        public static string Param_Value_Text(I_Entity_Set set, int type_id, string param_key, string kind)
        {
            if (string.Equals(kind, "l", StringComparison.Ordinal) == true)
            {
                return set.Get_Long(type_id, param_key).ToString(CultureInfo.InvariantCulture);
            }
            if (string.Equals(kind, "i", StringComparison.Ordinal) == true)
            {
                return set.Get_Int(type_id, param_key).ToString(CultureInfo.InvariantCulture);
            }
            if (string.Equals(kind, "b", StringComparison.Ordinal) == true)
            {
                if (set.Get_Bool(type_id, param_key) == true)
                {
                    return "true";
                }
                return "false";
            }
            if (string.Equals(kind, "s", StringComparison.Ordinal) == true)
            {
                return set.Get_Str(type_id, param_key);
            }
            return string.Empty;
        }

        /// <summary>
        /// 追加一个类别的类型清单。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="set">实体数据集查询面。</param>
        /// <param name="category">类别。</param>
        private static void Append_Category(StringBuilder builder, I_Entity_Set set, Entity_Category category)
        {
            string category_text = category.ToString().ToLowerInvariant();
            StringBuilder body = new StringBuilder();
            int count = 0;
            for (int type_id = 1; type_id < set.Next_Type_Id; type_id = type_id + 1)
            {
                string type_key = set.Get_Type_Key(type_id);
                if (type_key.Length == 0)
                {
                    continue;
                }
                if (set.Get_Category(type_id) != category)
                {
                    continue;
                }
                body.Append("  " + type_id.ToString(CultureInfo.InvariantCulture) + ":" + type_key
                    + " ｜ 资产 " + Asset_Text(set, type_id)
                    + " ｜ " + Params_Text(set, type_id) + "\n");
                count = count + 1;
            }
            builder.Append("#" + category_text + "（" + count.ToString(CultureInfo.InvariantCulture) + " 类）\n");
            builder.Append(body.ToString());
        }

        /// <summary>
        /// 取类型的资产展示文本——资产号 0 显示「无」。
        /// </summary>
        /// <param name="set">实体数据集查询面。</param>
        /// <param name="type_id">类型号。</param>
        /// <returns>资产键或「无」。</returns>
        private static string Asset_Text(I_Entity_Set set, int type_id)
        {
            int asset_id = set.Get_Asset_Id(type_id);
            if (asset_id == 0)
            {
                return "无";
            }
            return set.Get_Asset_Key(asset_id);
        }

        /// <summary>
        /// 拼一个类型的参数串——`键=值` 以 ` ; ` 分隔。
        /// </summary>
        /// <param name="set">实体数据集查询面。</param>
        /// <param name="type_id">类型号。</param>
        /// <returns>参数串；无参数时给显式提示。</returns>
        private static string Params_Text(I_Entity_Set set, int type_id)
        {
            int count = set.Get_Param_Count(type_id);
            if (count == 0)
            {
                return "（无参数）";
            }
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < count; i = i + 1)
            {
                if (i > 0)
                {
                    builder.Append(" ; ");
                }
                string key = set.Get_Param_Key(type_id, i);
                string kind = set.Get_Param_Kind(type_id, i);
                builder.Append(key + "=" + Param_Value_Text(set, type_id, key, kind));
            }
            return builder.ToString();
        }
    }
}
