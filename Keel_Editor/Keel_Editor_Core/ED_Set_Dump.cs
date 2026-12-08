using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 实体数据集导出——按唯一格式（`#` 标题 + `Key:Value` + `|` 多值）输出全量文本。
    /// 产物可直接落盘为 `entity_base.txt` 并由 `KRT_Entity_Set` 回装（写入侧与读取侧同形）。
    /// 地图与装饰物不导出：二者主体是二进制格点 / 实例体（`docs/map-file.md`），文本化即失真。
    /// </summary>
    public static class ED_Set_Dump
    {
        /// <summary>
        /// 渲染实体数据集全文。
        /// </summary>
        /// <param name="workspace">工作区（三包已装载）。</param>
        /// <returns>标准格式多行文本。</returns>
        public static string Render(ED_Workspace workspace)
        {
            I_Entity_Set set = workspace.Runtime.Entity_Set;
            StringBuilder builder = new StringBuilder();
            builder.Append("#Keel" + Format_Keys.Line_End);
            builder.Append(Format_Keys.Protocol_Key + ":" + KRT_Text.Protocol_Text + Format_Keys.Line_End);
            builder.Append(Format_Keys.Kind_Key + ":" + Format_Keys.Kind_Entity_Set + Format_Keys.Line_End);
            builder.Append("#" + Format_Keys.Title_Entity_Set + Format_Keys.Line_End);
            builder.Append(Format_Keys.Next_Type_Id_Key + ":"
                + set.Next_Type_Id.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            Append_Assets(builder, set);
            Append_Types(builder, set);
            Append_Params(builder, set);
            return builder.ToString();
        }

        /// <summary>
        /// 追加资产段——`资产号:资产键|资源路径`。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="set">实体数据集查询面。</param>
        private static void Append_Assets(StringBuilder builder, I_Entity_Set set)
        {
            builder.Append("#" + Format_Keys.Title_Assets + Format_Keys.Line_End);
            for (int i = 0; i < set.Asset_Count; i = i + 1)
            {
                int asset_id = set.Get_Asset_Id_At(i);
                if (asset_id == 0)
                {
                    continue;
                }
                builder.Append(asset_id.ToString(CultureInfo.InvariantCulture) + ":"
                    + set.Get_Asset_Key(asset_id) + "|"
                    + set.Get_Asset_Path(asset_id) + Format_Keys.Line_End);
            }
        }

        /// <summary>
        /// 追加类型段——`类型号:类型键|类别|资产号`（跳号跳过）。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="set">实体数据集查询面。</param>
        private static void Append_Types(StringBuilder builder, I_Entity_Set set)
        {
            builder.Append("#" + Format_Keys.Title_Types + Format_Keys.Line_End);
            for (int type_id = 1; type_id < set.Next_Type_Id; type_id = type_id + 1)
            {
                string type_key = set.Get_Type_Key(type_id);
                if (type_key.Length == 0)
                {
                    continue;
                }
                builder.Append(type_id.ToString(CultureInfo.InvariantCulture) + ":" + type_key + "|"
                    + set.Get_Category(type_id).ToString().ToLowerInvariant() + "|"
                    + set.Get_Asset_Id(type_id).ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            }
        }

        /// <summary>
        /// 追加参数段——`类型号:参数号|参数键|类型字符|值`（参数号从 1 连续）。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="set">实体数据集查询面。</param>
        private static void Append_Params(StringBuilder builder, I_Entity_Set set)
        {
            builder.Append("#" + Format_Keys.Title_Params + Format_Keys.Line_End);
            for (int type_id = 1; type_id < set.Next_Type_Id; type_id = type_id + 1)
            {
                string type_key = set.Get_Type_Key(type_id);
                if (type_key.Length == 0)
                {
                    continue;
                }
                int count = set.Get_Param_Count(type_id);
                for (int i = 0; i < count; i = i + 1)
                {
                    string key = set.Get_Param_Key(type_id, i);
                    string kind = set.Get_Param_Kind(type_id, i);
                    builder.Append(type_id.ToString(CultureInfo.InvariantCulture) + ":"
                        + (i + 1).ToString(CultureInfo.InvariantCulture) + "|" + key + "|" + kind + "|"
                        + ED_Type_Lister.Param_Value_Text(set, type_id, key, kind) + Format_Keys.Line_End);
                }
            }
        }
    }
}
