using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 一次性迁移器——把旧 `deco_base.bin` 内联的 `#Deco_Types` 类型表迁入统一实体数据集。
    /// 迁移后：`entity_base.txt` 承载 deco 类型（键加 `deco_` 前缀），`deco_base.bin` 只留实例体，
    /// 实例类型号重映射到新类型号（`docs/entity-set.md` §七）。
    /// 🔴 破坏性：覆盖写两个文件——调用方须先备份（CLI 命令会提示）。
    /// </summary>
    public static class ED_Deco_Migrator
    {
        /// <summary>
        /// 旧类型行段标题——迁移后该段应消失。
        /// </summary>
        private const string Legacy_Types_Head = "#Deco_Types";

        /// <summary>
        /// 二进制段标记。
        /// </summary>
        private const string Binary_Tag = "#Binary\n";

        /// <summary>
        /// 单条实例字节数。
        /// </summary>
        private const int Instance_Bytes = 18;

        /// <summary>
        /// 新类型键前缀——避免与同名 breakable / pawn 类型冲突。
        /// </summary>
        private const string Type_Key_Prefix = "deco_";

        /// <summary>
        /// 迁移结果。
        /// </summary>
        public sealed class Result
        {
            /// <summary>是否成功。</summary>
            public bool Ok;

            /// <summary>诊断信息。</summary>
            public string Message = string.Empty;

            /// <summary>迁入的类型数。</summary>
            public int Migrated_Types;

            /// <summary>重映射的实例数。</summary>
            public int Remapped_Instances;
        }

        /// <summary>
        /// 执行迁移。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="data_dir">数据目录绝对路径。</param>
        /// <returns>结果。</returns>
        public static Result Migrate(I_File_IO io, string data_dir)
        {
            Result result = new Result();
            if (string.IsNullOrEmpty(data_dir) == true || io.Directory_Exists(data_dir) == false)
            {
                result.Message = "数据目录不存在 ｜ " + data_dir;
                return result;
            }
            string deco_path = Path.Combine(data_dir, ED_Data_Locator.Deco_File_Name);
            string entity_path = Path.Combine(data_dir, ED_Data_Locator.Entity_File_Name);
            if (io.Exists(deco_path) == false)
            {
                result.Message = "装饰物文件不存在 ｜ " + deco_path;
                return result;
            }
            if (io.Exists(entity_path) == false)
            {
                result.Message = "实体数据集不存在 ｜ " + entity_path;
                return result;
            }
            byte[] deco_data = io.Read_Bytes(deco_path);
            int tag_start = Find_Binary_Tag(deco_data);
            if (tag_start < 0)
            {
                result.Message = "装饰物文件缺少二进制段标记";
                return result;
            }
            string header = Encoding.UTF8.GetString(deco_data, 0, tag_start);
            List<Legacy_Type> legacy = Parse_Legacy_Types(header);
            if (legacy.Count == 0)
            {
                result.Message = "未找到 " + Legacy_Types_Head + " 段——文件可能已迁移，无需重复执行";
                return result;
            }
            List<string> lines = Read_Lines(io, entity_path);
            int next_type_id = Read_Next_Type_Id(lines);
            if (next_type_id <= 0)
            {
                result.Message = "实体数据集缺少可解析的 Next_Type_Id";
                return result;
            }
            List<string> asset_keys = Read_Asset_Keys(lines);
            int next_asset_id = Read_Next_Asset_Id(lines);
            List<string> new_asset_lines = new List<string>();
            List<string> new_type_lines = new List<string>();
            List<string> new_param_lines = new List<string>();
            Dictionary<int, int> remap = new Dictionary<int, int>();
            for (int i = 0; i < legacy.Count; i = i + 1)
            {
                Legacy_Type old = legacy[i];
                int type_id = next_type_id + i;
                remap[old.Type_Id] = type_id;
                string asset_key = old.Key + "_mesh";
                int asset_id = 0;
                for (int k = 0; k < asset_keys.Count; k = k + 1)
                {
                    if (string.Equals(asset_keys[k], asset_key, StringComparison.Ordinal) == true)
                    {
                        asset_id = k + 1;
                        break;
                    }
                }
                if (asset_id == 0)
                {
                    asset_id = next_asset_id;
                    next_asset_id = next_asset_id + 1;
                    asset_keys.Add(asset_key);
                    new_asset_lines.Add(asset_id + ":" + asset_key + "|");
                }
                new_type_lines.Add(type_id + ":" + Type_Key_Prefix + old.Key + "|deco|" + asset_id);
                new_param_lines.Add(type_id + ":1|radius|l|" + old.Radius.ToString(CultureInfo.InvariantCulture));
                new_param_lines.Add(type_id + ":2|height|l|" + old.Height.ToString(CultureInfo.InvariantCulture));
                new_param_lines.Add(type_id + ":3|tint|i|" + old.Color_Id.ToString(CultureInfo.InvariantCulture));
            }
            int new_next_type_id = next_type_id + legacy.Count;
            List<string> output = Insert_Into_Lines(lines, new_asset_lines, new_type_lines, new_param_lines, new_next_type_id);
            Write_Lines(io, entity_path, output);

            byte[] new_deco = Rebuild_Deco(deco_data, tag_start + Binary_Tag.Length, remap, out int remapped);
            Write_Atomically(io, deco_path, new_deco);

            result.Ok = true;
            result.Migrated_Types = legacy.Count;
            result.Remapped_Instances = remapped;
            result.Message = "迁移完成 ｜ 类型 " + legacy.Count + " ｜ 实例 " + remapped + " ｜ 新水位 " + new_next_type_id;
            return result;
        }
        /// <summary>
        /// 读文本并按行切分——行尾按格式单点去 `\r`，兼容旧文件。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>行列表（不含行尾）。</returns>
        private static List<string> Read_Lines(I_File_IO io, string path)
        {
            string text = io.Read_Text(path);
            string[] raw = text.Split(Format_Keys.Line_End);
            List<string> lines = new List<string>(raw.Length);
            for (int i = 0; i < raw.Length; i = i + 1)
            {
                lines.Add(raw[i].TrimEnd('\r'));
            }
            return lines;
        }
        /// <summary>
        /// 按格式单点写回若干行——临时文件耐久写入后覆盖移动。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="path">目标路径。</param>
        /// <param name="lines">行列表。</param>
        private static void Write_Lines(I_File_IO io, string path, List<string> lines)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < lines.Count; i = i + 1)
            {
                builder.Append(lines[i] + Format_Keys.Line_End);
            }
            Write_Atomically(io, path, new UTF8Encoding(false).GetBytes(builder.ToString()));
        }
        /// <summary>
        /// 原子写盘——临时文件耐久写入后覆盖移动，失败时清理临时件。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="path">目标路径。</param>
        /// <param name="bytes">文件内容。</param>
        private static void Write_Atomically(I_File_IO io, string path, byte[] bytes)
        {
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                io.Write_Durable(temporary, bytes);
                io.Move_Replace(temporary, path);
            }
            finally
            {
                if (io.Exists(temporary) == true)
                {
                    io.Delete(temporary);
                }
            }
        }

        /// <summary>
        /// 旧类型行。
        /// </summary>
        private sealed class Legacy_Type
        {
            /// <summary>旧类型号。</summary>
            public int Type_Id;

            /// <summary>旧类型键。</summary>
            public string Key = string.Empty;

            /// <summary>半径（千分位定点）。</summary>
            public long Radius;

            /// <summary>高度（千分位定点）。</summary>
            public long Height;

            /// <summary>配色号。</summary>
            public int Color_Id;
        }

        /// <summary>
        /// 解析旧类型段——形态：类型号:类型键|资产键|半径|高度|配色号。
        /// </summary>
        /// <param name="header">头文本。</param>
        /// <returns>旧类型列表。</returns>
        private static List<Legacy_Type> Parse_Legacy_Types(string header)
        {
            List<Legacy_Type> list = new List<Legacy_Type>();
            string[] lines = header.Split('\n');
            bool in_types = false;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    in_types = string.Equals(line, Legacy_Types_Head, StringComparison.Ordinal);
                    continue;
                }
                if (in_types == false)
                {
                    continue;
                }
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                int type_id;
                if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out type_id) == false)
                {
                    continue;
                }
                string[] cells = line.Substring(colon + 1).Split('|');
                if (cells.Length < 5)
                {
                    continue;
                }
                Legacy_Type type = new Legacy_Type();
                type.Type_Id = type_id;
                type.Key = cells[0];
                long.TryParse(cells[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out type.Radius);
                long.TryParse(cells[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out type.Height);
                int.TryParse(cells[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out type.Color_Id);
                list.Add(type);
            }
            return list;
        }

        /// <summary>
        /// 读类型号水位。
        /// </summary>
        /// <param name="lines">实体数据集行。</param>
        /// <returns>水位；未找到为 0。</returns>
        private static int Read_Next_Type_Id(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("Next_Type_Id:", StringComparison.Ordinal) == true)
                {
                    int value;
                    if (int.TryParse(line.Substring("Next_Type_Id:".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) == true)
                    {
                        return value;
                    }
                }
            }
            return 0;
        }

        /// <summary>
        /// 读资产键列表（下标 + 1 = 资产号，与文件序号一致时成立）。
        /// </summary>
        /// <param name="lines">实体数据集行。</param>
        /// <returns>资产键列表。</returns>
        private static List<string> Read_Asset_Keys(List<string> lines)
        {
            List<string> keys = new List<string>();
            bool in_assets = false;
            for (int i = 0; i < lines.Count; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    in_assets = string.Equals(line, "#Assets", StringComparison.Ordinal);
                    continue;
                }
                if (in_assets == false)
                {
                    continue;
                }
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                string[] cells = line.Substring(colon + 1).Split('|');
                keys.Add(cells[0]);
            }
            return keys;
        }

        /// <summary>
        /// 读下一个可用资产号——取现有最大号 + 1。
        /// </summary>
        /// <param name="lines">实体数据集行。</param>
        /// <returns>资产号。</returns>
        private static int Read_Next_Asset_Id(List<string> lines)
        {
            int max_id = 0;
            bool in_assets = false;
            for (int i = 0; i < lines.Count; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    in_assets = string.Equals(line, "#Assets", StringComparison.Ordinal);
                    continue;
                }
                if (in_assets == false)
                {
                    continue;
                }
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }
                int id;
                if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out id) == true && id > max_id)
                {
                    max_id = id;
                }
            }
            return max_id + 1;
        }

        /// <summary>
        /// 按段插入——资产行插在 `#Types` 之前，类型行插在 `#Params` 之前，参数行追加到末尾，水位就地替换。
        /// </summary>
        /// <param name="lines">原行。</param>
        /// <param name="asset_lines">新资产行。</param>
        /// <param name="type_lines">新类型行。</param>
        /// <param name="param_lines">新参数行。</param>
        /// <param name="next_type_id">新水位。</param>
        /// <returns>新行集合。</returns>
        private static List<string> Insert_Into_Lines(List<string> lines, List<string> asset_lines, List<string> type_lines, List<string> param_lines, int next_type_id)
        {
            List<string> output = new List<string>();
            bool assets_done = false;
            bool types_done = false;
            for (int i = 0; i < lines.Count; i = i + 1)
            {
                string line = lines[i];
                string trimmed = line.Trim();
                if (trimmed.StartsWith("Next_Type_Id:", StringComparison.Ordinal) == true)
                {
                    output.Add("Next_Type_Id:" + next_type_id.ToString(CultureInfo.InvariantCulture));
                    continue;
                }
                if (assets_done == false && string.Equals(trimmed, "#Types", StringComparison.Ordinal) == true)
                {
                    output.AddRange(asset_lines);
                    assets_done = true;
                }
                if (types_done == false && string.Equals(trimmed, "#Params", StringComparison.Ordinal) == true)
                {
                    output.AddRange(type_lines);
                    types_done = true;
                }
                output.Add(line);
            }
            output.AddRange(param_lines);
            return output;
        }

        /// <summary>
        /// 重建装饰物文件——新头 + `#Binary` + 重映射后的实例体。
        /// </summary>
        /// <param name="data">旧文件字节。</param>
        /// <param name="body_start">实例体起点。</param>
        /// <param name="remap">类型号映射。</param>
        /// <param name="remapped">重映射的实例数。</param>
        /// <returns>新文件字节。</returns>
        private static byte[] Rebuild_Deco(byte[] data, int body_start, Dictionary<int, int> remap, out int remapped)
        {
            remapped = 0;
            int count = (data.Length - body_start) / Instance_Bytes;
            byte[] body = new byte[count * Instance_Bytes];
            Array.Copy(data, body_start, body, 0, body.Length);
            for (int i = 0; i < count; i = i + 1)
            {
                int at = i * Instance_Bytes;
                int old_id = body[at] | (body[at + 1] << 8);
                int new_id;
                if (remap.TryGetValue(old_id, out new_id) == true)
                {
                    body[at] = (byte)(new_id & 0xFF);
                    body[at + 1] = (byte)((new_id >> 8) & 0xFF);
                    remapped = remapped + 1;
                }
            }
            string header = "#Keel\nProtocol:" + Keel_Main.KRT_Text.Protocol_Text + "\nKind:Deco_Set\n#Deco\nName:deco_base\n" + Binary_Tag;
            byte[] head = Encoding.UTF8.GetBytes(header);
            byte[] result = new byte[head.Length + body.Length];
            Array.Copy(head, 0, result, 0, head.Length);
            Array.Copy(body, 0, result, head.Length, body.Length);
            return result;
        }

        /// <summary>
        /// 定位二进制段标记起点。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点；未找到为 -1。</returns>
        private static int Find_Binary_Tag(byte[] data)
        {
            byte[] tag = Encoding.UTF8.GetBytes(Binary_Tag);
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
    }
}
