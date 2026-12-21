using System;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 地图写回——`ED_Map_Edit_Model` 内存模型 → `Kind:Map` 文件字节（`docs/editor.md` §十四 · `docs/map-file.md`）。
    /// 头部是 ASCII 文本（版本头 / `#Map` / `#Terrain` / `#Binary`），其后紧接三段二进制体：
    /// 通行等级图（2 bit/子格）· 地形半字节 · 顶点高度 int16 小端。
    /// 本类只做编码与长度自校验（不写盘——落盘工序归 K120）；数值一律取自模型的只读查询面。
    /// </summary>
    public static class ED_Map_Writer
    {
        /// <summary>
        /// 编码整份地图文件字节——头文本 + `#Binary` + 三段二进制体，构建后长度自校验。
        /// </summary>
        /// <param name="model">地图编辑模型。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>文件全部字节；失败时返回空数组并写 error。</returns>
        public static byte[] Encode(ED_Map_Edit_Model model, out string error)
        {
            error = string.Empty;
            if (model == null)
            {
                error = "编码失败 ｜ 模型为空";
                return new byte[0];
            }
            byte[] header = Encoding.UTF8.GetBytes(Build_Header(model));
            int size_x = model.Size_X;
            int size_y = model.Size_Y;
            int pass_stride = size_x;
            int terrain_stride = (size_x + 1) / 2;
            long pass_length = (long)pass_stride * size_y * I_Map.Sub_Per_Cell;
            long terrain_length = (long)terrain_stride * size_y;
            long vertex_count = (long)(size_x + 1) * (size_y + 1);
            long expected = header.LongLength + pass_length + terrain_length + vertex_count * 2;
            if (expected > int.MaxValue)
            {
                error = "编码失败 ｜ 文件长度超出 int 上限 ｜ expected=" + expected.ToString(CultureInfo.InvariantCulture);
                return new byte[0];
            }
            byte[] data = new byte[expected];
            Array.Copy(header, 0, data, 0, header.Length);
            long body = header.LongLength;

            int sub_nx = size_x * I_Map.Sub_Per_Cell;
            int sub_ny = size_y * I_Map.Sub_Per_Cell;
            for (int sy = 0; sy < sub_ny; sy = sy + 1)
            {
                for (int sx = 0; sx < sub_nx; sx = sx + 1)
                {
                    int level = (int)model.Get_Pass_Level(sx, sy);
                    if (level == 0)
                    {
                        continue;
                    }
                    long offset = body + (long)sy * pass_stride + (sx >> 2);
                    int shift = (sx & 3) * 2;
                    data[offset] = (byte)(data[offset] | (level << shift));
                }
            }

            for (int gy = 0; gy < size_y; gy = gy + 1)
            {
                for (int gx = 0; gx < size_x; gx = gx + 1)
                {
                    int terrain_id = model.Get_Terrain(gx, gy);
                    long offset = body + pass_length + (long)gy * terrain_stride + (gx >> 1);
                    if ((gx & 1) == 0)
                    {
                        data[offset] = (byte)((data[offset] & 0xF0) | (terrain_id & 0x0F));
                    }
                    else
                    {
                        data[offset] = (byte)((data[offset] & 0x0F) | ((terrain_id & 0x0F) << 4));
                    }
                }
            }

            long height_base = body + pass_length + terrain_length;
            for (int vy = 0; vy <= size_y; vy = vy + 1)
            {
                for (int vx = 0; vx <= size_x; vx = vx + 1)
                {
                    int height = model.Get_Vertex_Height(vx, vy);
                    int raw = height / Format_Keys.Height_Store_Unit;
                    long offset = height_base + ((long)vy * (size_x + 1) + vx) * 2;
                    data[offset] = (byte)(raw & 0xFF);
                    data[offset + 1] = (byte)((raw >> 8) & 0xFF);
                }
            }

            long cursor = height_base + vertex_count * 2;
            if (cursor != data.LongLength)
            {
                error = "长度自校验失败 ｜ 写入游标=" + cursor.ToString(CultureInfo.InvariantCulture) + " ｜ 缓冲=" + data.LongLength.ToString(CultureInfo.InvariantCulture);
                return new byte[0];
            }
            return data;
        }

        /// <summary>
        /// 拼装文件头文本——以 `#Binary` 行收尾（其后即二进制体）。
        /// </summary>
        /// <param name="model">地图编辑模型。</param>
        /// <returns>头文本（UTF-8 编码前）。</returns>
        private static string Build_Header(ED_Map_Edit_Model model)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Format_Keys.Title_Mark + Format_Keys.Version_Head + Format_Keys.Line_End);
            builder.Append(Format_Keys.Protocol_Key + ":" + KRT_Text.Protocol_Text + Format_Keys.Line_End);
            builder.Append(Format_Keys.Kind_Key + ":" + Format_Keys.Kind_Map + Format_Keys.Line_End);
            builder.Append(Format_Keys.Title_Mark + Format_Keys.Title_Map + Format_Keys.Line_End);
            builder.Append(Format_Keys.Name_Key + ":" + model.Name + Format_Keys.Line_End);
            builder.Append(Format_Keys.Size_X_Key + ":" + model.Size_X.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            builder.Append(Format_Keys.Size_Y_Key + ":" + model.Size_Y.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            builder.Append(Format_Keys.Cell_Size_Key + ":" + model.Cell_Size.ToString(CultureInfo.InvariantCulture) + Format_Keys.Line_End);
            builder.Append(Format_Keys.Title_Mark + Format_Keys.Title_Terrain + Format_Keys.Line_End);
            for (int id = 1; id <= model.Terrain_Count; id = id + 1)
            {
                builder.Append(id.ToString(CultureInfo.InvariantCulture));
                builder.Append(":");
                builder.Append(model.Get_Terrain_Key(id));
                builder.Append("|");
                builder.Append(model.Get_Terrain_Atlas(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                builder.Append(model.Get_Terrain_Cost(id).ToString(CultureInfo.InvariantCulture));
                builder.Append("|");
                if (model.Get_Terrain_Buildable(id) == true)
                {
                    builder.Append("true");
                }
                else
                {
                    builder.Append("false");
                }
                builder.Append(Format_Keys.Line_End);
            }
            builder.Append(Format_Keys.Title_Mark + Format_Keys.Title_Binary + Format_Keys.Line_End);
            return builder.ToString();
        }
        /// <summary>
        /// 落盘工序——编码 → 临时文件 → `Move_Replace` → 重装回读 + 摘要（`docs/editor.md` §14.6）。
        /// 任一环失败即出声并返回对应结果码；重装回读后再编码一次，与写盘字节逐位比对。
        /// </summary>
        /// <param name="model">地图编辑模型。</param>
        /// <param name="path">目标文件绝对路径。</param>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="summary">成功摘要（内存回执，不落盘）；失败时为空串。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>结果码。</returns>
        public static ED_Map_Edit_Result Write(ED_Map_Edit_Model model, string path, I_File_IO io, out string summary, out string error)
        {
            summary = string.Empty;
            error = string.Empty;
            if (model == null)
            {
                error = "保存失败 ｜ 模型为空";
                return ED_Map_Edit_Result.Save_Validate_Failed;
            }
            if (string.IsNullOrEmpty(path) == true)
            {
                error = "保存失败 ｜ 目标路径为空";
                return ED_Map_Edit_Result.Save_Validate_Failed;
            }
            if (io == null)
            {
                error = "保存失败 ｜ 文件 IO 为空";
                return ED_Map_Edit_Result.Save_Validate_Failed;
            }
            byte[] bytes = Encode(model, out error);
            if (bytes.Length == 0)
            {
                if (error.Length == 0)
                {
                    error = "保存失败 ｜ 编码失败";
                }
                return ED_Map_Edit_Result.Save_Validate_Failed;
            }
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                io.Write_Durable(temporary, bytes);
                io.Move_Replace(temporary, path);
            }
            catch (Exception ex)
            {
                error = "保存失败 ｜ 写盘异常 ｜ " + ex.GetType().Name + ": " + ex.Message;
                return ED_Map_Edit_Result.Save_Write_Failed;
            }
            finally
            {
                if (io.Exists(temporary) == true)
                {
                    io.Delete(temporary);
                }
            }
            KRT_Runtime runtime = new KRT_Runtime(io, false);
            if (runtime.Load_Map(path) == false)
            {
                error = "保存失败 ｜ 重装回读失败 ｜ " + runtime.Map_Last_Error;
                return ED_Map_Edit_Result.Save_Write_Failed;
            }
            I_Map reloaded = runtime.Map;
            ED_Map_Edit_Model again = ED_Map_Edit_Model.From(reloaded);
            string readback_error;
            if (Check_Readback(again, bytes, out readback_error) == false)
            {
                error = "保存失败 ｜ 重装回读不一致 ｜ " + readback_error;
                return ED_Map_Edit_Result.Save_Write_Failed;
            }
            summary = "地图已保存 ｜ " + path + " ｜ " + reloaded.Size_X + "×" + reloaded.Size_Y + " ｜ " + bytes.LongLength.ToString(CultureInfo.InvariantCulture) + " B ｜ 指纹 " + reloaded.Hash;
            return ED_Map_Edit_Result.Save_OK;
        }
        /// <summary>
        /// 重装回读校验——回读模型再编码一次，与写盘字节逐位比对。
        /// </summary>
        /// <param name="reloaded">回读模型。</param>
        /// <param name="bytes">已写盘字节。</param>
        /// <param name="error">失败原因；一致时为空串。</param>
        /// <returns>逐位一致返回 true。</returns>
        private static bool Check_Readback(ED_Map_Edit_Model reloaded, byte[] bytes, out string error)
        {
            error = string.Empty;
            string encode_error;
            byte[] again = Encode(reloaded, out encode_error);
            if (again.Length == 0)
            {
                error = "回读再编码失败 ｜ " + encode_error;
                return false;
            }
            if (again.Length != bytes.Length)
            {
                error = "字节数不符 ｜ 写=" + bytes.Length.ToString(CultureInfo.InvariantCulture) + " ｜ 读=" + again.Length.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            for (int i = 0; i < bytes.Length; i = i + 1)
            {
                if (again[i] != bytes[i])
                {
                    error = "字节不符 ｜ 首个差异 @" + i.ToString(CultureInfo.InvariantCulture);
                    return false;
                }
            }
            return true;
        }
    }
}
