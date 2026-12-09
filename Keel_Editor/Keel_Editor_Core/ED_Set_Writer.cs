using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 实体数据集写回——内存模型 → 标准格式文本 → 原子替换（`docs/editor.md` §13.5）。
    /// 保存工序：序列化 → 自校验（用真实解析器回读一次）→ 写临时文件 → 覆盖移动。
    /// 🔴 校验复用 `KRT_Entity_Set.Load`，不复制十三条规则——规则只有一份。
    /// 🔴 全部文件访问经 `I_File_IO`（IO 单点），本类不出现 `System.IO`。
    /// </summary>
    public static class ED_Set_Writer
    {
        /// <summary>
        /// 把模型写回实体数据集文件——校验不通过则零写盘。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO` 取得）。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>结果码。</returns>
        public static ED_Edit_Result Write(ED_Edit_Model model, string path, I_File_IO io, out string error)
        {
            error = string.Empty;
            if (model == null)
            {
                error = "保存失败 ｜ 模型为空";
                return ED_Edit_Result.Save_Validate_Failed;
            }
            if (string.IsNullOrEmpty(path) == true)
            {
                error = "保存失败 ｜ 目标路径为空";
                return ED_Edit_Result.Save_Validate_Failed;
            }
            string text;
            try
            {
                string set_name = Read_Set_Name(path, io);
                text = Render(model, set_name);
            }
            catch (Exception ex)
            {
                error = "保存失败 ｜ 序列化异常 ｜ " + ex.GetType().Name + ": " + ex.Message;
                return ED_Edit_Result.Save_Write_Failed;
            }
            ED_Edit_Result validated = Validate(model, text, path, out error);
            if (validated != ED_Edit_Result.Save_OK)
            {
                return validated;
            }
            return Write_Atomically(text, path, io, out error);
        }

        /// <summary>
        /// 渲染实体数据集全文——与 `ED_Set_Dump` 同格式，额外保留原包名行。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="set_name">包名（空串则省略 Name 行）。</param>
        /// <returns>标准格式多行文本。</returns>
        public static string Render(ED_Edit_Model model, string set_name)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#Keel" + Format_Keys.Line_End);
            builder.Append(Format_Keys.Protocol_Key + ":" + KRT_Text.Protocol_Text + Format_Keys.Line_End);
            builder.Append(Format_Keys.Kind_Key + ":" + Format_Keys.Kind_Entity_Set + Format_Keys.Line_End);
            builder.Append("#" + Format_Keys.Title_Entity_Set + Format_Keys.Line_End);
            if (set_name.Length > 0)
            {
                builder.Append(Format_Keys.Name_Key + ":" + set_name + Format_Keys.Line_End);
            }
            builder.Append(Format_Keys.Next_Type_Id_Key + ":" + model.Next_Type_Id.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            Append_Assets(builder, model);
            Append_Types(builder, model);
            Append_Params(builder, model);
            return builder.ToString();
        }

        /// <summary>
        /// 追加资产段——`资产号:资产键|资源路径`。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="model">编辑模型。</param>
        private static void Append_Assets(StringBuilder builder, ED_Edit_Model model)
        {
            builder.Append("#" + Format_Keys.Title_Assets + Format_Keys.Line_End);
            for (int i = 0; i < model.Asset_Count; i = i + 1)
            {
                ED_Edit_Model.Asset_Row? asset = model.Get_Asset_At(i);
                if (asset == null)
                {
                    continue;
                }
                builder.Append(asset.Asset_Id.ToString(CultureInfo.InvariantCulture) + ":"
                    + asset.Asset_Key + "|" + asset.Asset_Path + Format_Keys.Line_End);
            }
        }

        /// <summary>
        /// 追加类型段——`类型号:类型键|类别|资产号`。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="model">编辑模型。</param>
        private static void Append_Types(StringBuilder builder, ED_Edit_Model model)
        {
            builder.Append("#" + Format_Keys.Title_Types + Format_Keys.Line_End);
            for (int i = 0; i < model.Type_Count; i = i + 1)
            {
                ED_Edit_Model.Type_Row? type = model.Get_Type_At(i);
                if (type == null)
                {
                    continue;
                }
                builder.Append(type.Type_Id.ToString(CultureInfo.InvariantCulture) + ":"
                    + type.Type_Key + "|" + type.Category.ToString().ToLowerInvariant() + "|"
                    + type.Asset_Id.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            }
        }

        /// <summary>
        /// 追加参数段——`类型号:参数号|参数键|类型字符|值`（参数号从 1 连续，按列表序）。
        /// </summary>
        /// <param name="builder">输出缓冲。</param>
        /// <param name="model">编辑模型。</param>
        private static void Append_Params(StringBuilder builder, ED_Edit_Model model)
        {
            builder.Append("#" + Format_Keys.Title_Params + Format_Keys.Line_End);
            for (int i = 0; i < model.Type_Count; i = i + 1)
            {
                ED_Edit_Model.Type_Row? type = model.Get_Type_At(i);
                if (type == null)
                {
                    continue;
                }
                for (int k = 0; k < type.Params.Count; k = k + 1)
                {
                    ED_Edit_Model.Param_Row param = type.Params[k];
                    builder.Append(type.Type_Id.ToString(CultureInfo.InvariantCulture) + ":"
                        + (k + 1).ToString(CultureInfo.InvariantCulture) + "|"
                        + param.Key + "|" + param.Kind + "|" + param.Value_Text + Format_Keys.Line_End);
                }
            }
        }

        /// <summary>
        /// 自校验——把序列化结果交真实解析器回读一次，再核实例引用的类别。
        /// 十三条里第 1–10 / 12 / 13 条由解析器覆盖；第 11 条跨文件，在此用模型实例表补判。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="text">序列化结果。</param>
        /// <param name="path">目标路径（仅用于诊断）。</param>
        /// <param name="error">失败原因；通过时为空串。</param>
        /// <returns>通过返回 <see cref="ED_Edit_Result.Save_OK"/>。</returns>
        private static ED_Edit_Result Validate(ED_Edit_Model model, string text, string path, out string error)
        {
            error = string.Empty;
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            string load_error;
            KRT_Entity_Set? parsed = KRT_Entity_Set.Load(bytes, path, null, out load_error);
            if (parsed == null)
            {
                error = "保存前校验失败 ｜ " + load_error;
                return ED_Edit_Result.Save_Validate_Failed;
            }
            for (int i = 0; i < model.Instance_Count; i = i + 1)
            {
                ED_Edit_Model.Instance_Row? instance = model.Get_Instance(i);
                if (instance == null)
                {
                    continue;
                }
                ED_Edit_Model.Type_Row? type = model.Get_Type(instance.Type_Id);
                if (type == null)
                {
                    error = "保存前校验失败 ｜ 实例类型号未登记 ｜ index=" + i.ToString(CultureInfo.InvariantCulture)
                        + " ｜ type_id=" + instance.Type_Id.ToString(CultureInfo.InvariantCulture);
                    return ED_Edit_Result.Save_Validate_Failed;
                }
                if (type.Category != Entity_Category.Deco)
                {
                    error = "保存前校验失败 ｜ 实例类型类别不是 deco ｜ index=" + i.ToString(CultureInfo.InvariantCulture)
                        + " ｜ type_id=" + instance.Type_Id.ToString(CultureInfo.InvariantCulture);
                    return ED_Edit_Result.Save_Validate_Failed;
                }
            }
            return ED_Edit_Result.Save_OK;
        }

        /// <summary>
        /// 读原文件的包名——`#EntitySet` 段的 `Name` 行；文件不存在或无该行时返回空串。
        /// 包名不属编辑面（`docs/editor.md` §13.2）：读原值只为原样写回。
        /// </summary>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务。</param>
        /// <returns>包名；无则空串。</returns>
        private static string Read_Set_Name(string path, I_File_IO io)
        {
            if (io.Exists(path) == false)
            {
                return string.Empty;
            }
            string text = io.Read_Text(path);
            string prefix = Format_Keys.Name_Key + ":";
            string[] lines = text.Split(Format_Keys.Line_End);
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.StartsWith(prefix, StringComparison.Ordinal) == true)
                {
                    return line.Substring(prefix.Length);
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 原子写盘——临时文件耐久写入后覆盖移动；任一步失败清理临时件并出声。
        /// 不用 `Write_Text`：它会留 `.last` 副本，在 `Data/` 里是仓库污染。
        /// </summary>
        /// <param name="text">全文。</param>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>结果码。</returns>
        private static ED_Edit_Result Write_Atomically(string text, string path, I_File_IO io, out string error)
        {
            error = string.Empty;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                io.Write_Durable(temporary, bytes);
                io.Move_Replace(temporary, path);
                return ED_Edit_Result.Save_OK;
            }
            catch (Exception ex)
            {
                error = "保存失败 ｜ 写盘异常 ｜ " + ex.GetType().Name + ": " + ex.Message;
                return ED_Edit_Result.Save_Write_Failed;
            }
            finally
            {
                if (io.Exists(temporary) == true)
                {
                    io.Delete(temporary);
                }
            }
        }
    }
}
