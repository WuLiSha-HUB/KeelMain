using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 装饰物实例写回——内存模型 → `Kind:Deco_Set` 文件 → 原子替换（`docs/editor.md` §13.5）。
    /// 头部是 ASCII 文本（版本头 / `#Deco` / `#Binary`），其后紧接 18 B 定长实例体。
    /// 🔴 校验复用 `KRT_Deco_Set.Load` 回读一次，不复制规则；范围检查在序列化前做，越界即拒、不静默截断。
    /// 🔴 全部文件访问经 `I_File_IO`（IO 单点），本类不出现 `System.IO`。
    /// </summary>
    public static class ED_Deco_Writer
    {
        /// <summary>
        /// 单条实例的字节数——与 `KRT_Deco_Set.Instance_Bytes` 同值（格式契约，不是重复实现）。
        /// </summary>
        public const int Instance_Bytes = 18;

        /// <summary>
        /// 把模型的实例表写回装饰物文件——校验不通过则零写盘。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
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
            byte[] bytes;
            try
            {
                string set_name = Read_Set_Name(path, io);
                bytes = Build(model, set_name, out error);
            }
            catch (Exception ex)
            {
                error = "保存失败 ｜ 序列化异常 ｜ " + ex.GetType().Name + ": " + ex.Message;
                return ED_Edit_Result.Save_Write_Failed;
            }
            if (bytes.Length == 0)
            {
                return ED_Edit_Result.Save_Validate_Failed;
            }
            ED_Edit_Result validated = Validate(model, bytes, path, out error);
            if (validated != ED_Edit_Result.Save_OK)
            {
                return validated;
            }
            return Write_Atomically(bytes, path, io, out error);
        }

        /// <summary>
        /// 组装文件字节——头部文本 + 18 B × 实例数。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="set_name">包名（空串则省略 Name 行）。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>完整文件字节；序列化前检查失败时返回空数组。</returns>
        private static byte[] Build(ED_Edit_Model model, string set_name, out string error)
        {
            error = string.Empty;
            StringBuilder header = new StringBuilder();
            header.Append(Format_Keys.Title_Mark + Format_Keys.Version_Head + Format_Keys.Line_End);
            header.Append(Format_Keys.Protocol_Key + ":" + KRT_Text.Protocol_Text + Format_Keys.Line_End);
            header.Append(Format_Keys.Kind_Key + ":" + Format_Keys.Kind_Deco_Set + Format_Keys.Line_End);
            header.Append(Format_Keys.Title_Mark + Format_Keys.Title_Deco + Format_Keys.Line_End);
            if (set_name.Length > 0)
            {
                header.Append(Format_Keys.Name_Key + ":" + set_name + Format_Keys.Line_End);
            }
            header.Append(Format_Keys.Title_Mark + Format_Keys.Title_Binary + Format_Keys.Line_End);
            byte[] head_bytes = new UTF8Encoding(false).GetBytes(header.ToString());

            int count = model.Instance_Count;
            byte[] body = new byte[count * Instance_Bytes];
            for (int i = 0; i < count; i = i + 1)
            {
                ED_Edit_Model.Instance_Row? instance = model.Get_Instance(i);
                if (instance == null)
                {
                    continue;
                }
                string range_error;
                if (Check_Range(instance, out range_error) == false)
                {
                    error = "保存前校验失败 ｜ " + range_error;
                    return new byte[0];
                }
                int at = i * Instance_Bytes;
                Write_U16(body, at, instance.Type_Id);
                Write_I32(body, at + 2, instance.X);
                Write_I32(body, at + 6, instance.Y);
                Write_I32(body, at + 10, instance.Z);
                Write_U16(body, at + 14, instance.Yaw);
                Write_U16(body, at + 16, instance.Scale);
            }
            byte[] data = new byte[head_bytes.Length + body.Length];
            Array.Copy(head_bytes, 0, data, 0, head_bytes.Length);
            Array.Copy(body, 0, data, head_bytes.Length, body.Length);
            return data;
        }

        /// <summary>
        /// 字段范围检查——`u16` 字段越界即拒（不静默截断）。
        /// </summary>
        /// <param name="instance">实例行。</param>
        /// <param name="error">失败原因；通过时为空串。</param>
        /// <returns>全部在范围内返回 true。</returns>
        private static bool Check_Range(ED_Edit_Model.Instance_Row instance, out string error)
        {
            error = string.Empty;
            if (instance.Type_Id < 1 || instance.Type_Id > 65535)
            {
                error = "类型号超出 u16 范围 ｜ type_id=" + instance.Type_Id.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            if (instance.Yaw < 0 || instance.Yaw > 65535)
            {
                error = "朝向超出 u16 范围 ｜ yaw=" + instance.Yaw.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            if (instance.Scale < 0 || instance.Scale > 65535)
            {
                error = "缩放超出 u16 范围 ｜ scale=" + instance.Scale.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            return true;
        }

        /// <summary>
        /// 自校验——用真实解析器回读一次，再核实例类型在模型里的类别。
        /// </summary>
        /// <param name="model">编辑模型。</param>
        /// <param name="bytes">文件字节。</param>
        /// <param name="path">目标路径（仅用于诊断）。</param>
        /// <param name="error">失败原因；通过时为空串。</param>
        /// <returns>通过返回 <see cref="ED_Edit_Result.Save_OK"/>。</returns>
        private static ED_Edit_Result Validate(ED_Edit_Model model, byte[] bytes, string path, out string error)
        {
            error = string.Empty;
            string load_error;
            KRT_Deco_Set? parsed = KRT_Deco_Set.Load(bytes, path, null, out load_error);
            if (parsed == null)
            {
                error = "保存前校验失败 ｜ " + load_error;
                return ED_Edit_Result.Save_Validate_Failed;
            }
            if (parsed.Count != model.Instance_Count)
            {
                error = "保存前校验失败 ｜ 回读实例数不符 ｜ 期望="
                    + model.Instance_Count.ToString(CultureInfo.InvariantCulture) + " ｜ 实得="
                    + parsed.Count.ToString(CultureInfo.InvariantCulture);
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
        /// 读原文件的包名——`#Deco` 段的 `Name` 行；文件不存在或无该行时返回空串。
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
            byte[] data = io.Read_Bytes(path);
            int tag_start = Find_Binary_Tag(data);
            string header;
            if (tag_start < 0)
            {
                header = io.Read_Text(path);
            }
            else
            {
                header = Encoding.UTF8.GetString(data, 0, tag_start);
            }
            string prefix = Format_Keys.Name_Key + ":";
            string[] lines = header.Split(Format_Keys.Line_End);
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
        /// 定位二进制段标记起点——未找到返回 -1。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点偏移；未找到为 -1。</returns>
        private static int Find_Binary_Tag(byte[] data)
        {
            byte[] tag = Encoding.UTF8.GetBytes(Format_Keys.Title_Mark + Format_Keys.Title_Binary + Format_Keys.Line_End);
            int limit = data.Length - tag.Length;
            for (int i = 0; i <= limit; i = i + 1)
            {
                bool hit = true;
                for (int k = 0; k < tag.Length; k = k + 1)
                {
                    if (data[i + k] != tag[k])
                    {
                        hit = false;
                        break;
                    }
                }
                if (hit == true)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 写 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_U16(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
        }

        /// <summary>
        /// 写 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="buffer">缓冲。</param>
        /// <param name="offset">偏移。</param>
        /// <param name="value">数值。</param>
        private static void Write_I32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        /// <summary>
        /// 原子写盘——临时文件耐久写入后覆盖移动；失败清理临时件并出声。
        /// </summary>
        /// <param name="bytes">文件字节。</param>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>结果码。</returns>
        private static ED_Edit_Result Write_Atomically(byte[] bytes, string path, I_File_IO io, out string error)
        {
            error = string.Empty;
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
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
