using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 数据区实现——四类定长块的注册、取用、释放与台账输出。
    /// </summary>
    internal sealed class Data_Space : I_Data_Space
    {
        /// <summary>
        /// int 块表。
        /// </summary>
        private readonly Dictionary<int, int[]> _int_blocks;

        /// <summary>
        /// long 块表。
        /// </summary>
        private readonly Dictionary<int, long[]> _long_blocks;

        /// <summary>
        /// bool 块表。
        /// </summary>
        private readonly Dictionary<int, bool[]> _bool_blocks;

        /// <summary>
        /// string 块表。
        /// </summary>
        private readonly Dictionary<int, string[]> _str_blocks;

        /// <summary>
        /// 块注释表——跨类型共用一份，同时承担全局 ID 查重。
        /// </summary>
        private readonly Dictionary<int, string> _notes;

        /// <summary>
        /// 打包门禁——由内核注入：返回 false 表示当前状态不允许整区打包 / 恢复。
        /// </summary>
        private readonly Func<bool> _pack_gate;

        /// <summary>
        /// 打包协议串——取 Tree 程序集版本的主次两段（如 0.3）。
        /// </summary>
        private readonly string _protocol;

        /// <summary>
        /// 段头前缀（四个破折号）。
        /// </summary>
        private const string Section_Head_Prefix = "————";

        /// <summary>
        /// 段头后缀（六个破折号）。
        /// </summary>
        private const string Section_Head_Suffix = "——————";

        /// <summary>
        /// 打包头段名。
        /// </summary>
        private const string Pack_Section_Name = "Pack";

        /// <summary>
        /// int 数据段名。
        /// </summary>
        private const string Int_Section_Name = "Int";

        /// <summary>
        /// long 数据段名。
        /// </summary>
        private const string Long_Section_Name = "Long";

        /// <summary>
        /// bool 数据段名。
        /// </summary>
        private const string Bool_Section_Name = "Bool";

        /// <summary>
        /// string 数据段名。
        /// </summary>
        private const string Str_Section_Name = "Str";

        /// <summary>
        /// 打包头键名：协议。
        /// </summary>
        private const string Protocol_Key = "Protocol";

        /// <summary>
        /// 打包头键名：块数。
        /// </summary>
        private const string Block_Count_Key = "Block_Count";

        /// <summary>
        /// 打包 JSON 选项——中文不转义，保持可读。
        /// </summary>
        private static readonly JsonSerializerOptions Pack_Json_Options = Build_Pack_Json_Options();
        /// <summary>
        /// 统一出声出口——内核注入。
        /// </summary>
        private I_Log _log;

        /// <summary>
        /// 构造空数据区。
        /// </summary>
        /// <param name="pack_gate">打包门禁；返回 false 时整区打包 / 恢复被拒。</param>
        /// <param name="log">统一出声出口。</param>
        public Data_Space(Func<bool> pack_gate, I_Log log)
        {
            _int_blocks = new Dictionary<int, int[]>();
            _long_blocks = new Dictionary<int, long[]>();
            _bool_blocks = new Dictionary<int, bool[]>();
            _str_blocks = new Dictionary<int, string[]>();
            _notes = new Dictionary<int, string>();
            _pack_gate = pack_gate;
            _log = log;
            _protocol = Build_Protocol();
        }

        /// <summary>
        /// 注册 int 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Int(int id, int length, string note)
        {
            Add_Block<int>(id, length, note, _int_blocks);
        }

        /// <summary>
        /// 注册 long 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Long(int id, int length, string note)
        {
            Add_Block<long>(id, length, note, _long_blocks);
        }

        /// <summary>
        /// 注册 bool 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Bool(int id, int length, string note)
        {
            Add_Block<bool>(id, length, note, _bool_blocks);
        }

        /// <summary>
        /// 注册 string 块。
        /// </summary>
        /// <param name="id">块 ID（全局唯一）。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释（台账 Value）。</param>
        public void Add_Block_Str(int id, int length, string note)
        {
            Add_Block<string>(id, length, note, _str_blocks);
        }

        /// <summary>
        /// 取 int 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<int> Get_Int(int id)
        {
            return Get_Block<int>(id, _int_blocks).AsSpan();
        }

        /// <summary>
        /// 取 long 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<long> Get_Long(int id)
        {
            return Get_Block<long>(id, _long_blocks).AsSpan();
        }

        /// <summary>
        /// 取 bool 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<bool> Get_Bool(int id)
        {
            return Get_Block<bool>(id, _bool_blocks).AsSpan();
        }

        /// <summary>
        /// 取 string 块（读写）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>块视图。</returns>
        public Span<string> Get_Str(int id)
        {
            return Get_Block<string>(id, _str_blocks).AsSpan();
        }

        /// <summary>
        /// 取 int 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<int> Get_Int_Read(int id)
        {
            return new ReadOnlySpan<int>(Get_Block<int>(id, _int_blocks));
        }

        /// <summary>
        /// 取 long 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<long> Get_Long_Read(int id)
        {
            return new ReadOnlySpan<long>(Get_Block<long>(id, _long_blocks));
        }

        /// <summary>
        /// 取 bool 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<bool> Get_Bool_Read(int id)
        {
            return new ReadOnlySpan<bool>(Get_Block<bool>(id, _bool_blocks));
        }

        /// <summary>
        /// 取 string 块（只读）。
        /// </summary>
        /// <param name="id">块 ID。</param>
        /// <returns>只读块视图。</returns>
        public ReadOnlySpan<string> Get_Str_Read(int id)
        {
            return new ReadOnlySpan<string>(Get_Block<string>(id, _str_blocks));
        }

        /// <summary>
        /// 释放块——块可能跨单元共享，故由调用方显式释放，不随单元生命周期回收。
        /// </summary>
        /// <param name="id">块 ID。</param>
        public void Release_Block(int id)
        {
            if (_notes.Remove(id) == false)
            {
                throw new KeyNotFoundException("块 ID 未注册，无法释放：" + id.ToString());
            }
            _int_blocks.Remove(id);
            _long_blocks.Remove(id);
            _bool_blocks.Remove(id);
            _str_blocks.Remove(id);
        }

        /// <summary>
        /// 台账查询——四段（Int / Long / Bool / Str），段落顺序固定，段内按块 ID 升序。
        /// </summary>
        /// <returns>规范化串。</returns>
        public string Get_Space_Info()
        {
            StringBuilder builder = new StringBuilder();
            Append_Section<int>(builder, "Int", _int_blocks);
            Append_Section<long>(builder, "Long", _long_blocks);
            Append_Section<bool>(builder, "Bool", _bool_blocks);
            Append_Section<string>(builder, "Str", _str_blocks);
            return builder.ToString();
        }

        /// <summary>
        /// 整区打包——全部已注册块的值按固定顺序落成文本（段内按块 ID 升序）。
        /// </summary>
        /// <returns>规范化串：Pack 头段（协议 / 块数）+ 四类数据段。</returns>
        public string Get_Pack()
        {
            if (_pack_gate() == false)
            {
                throw new InvalidOperationException("整区打包只在 Core_State = Stopped 时允许");
            }
            StringBuilder builder = new StringBuilder();
            builder.Append(Section_Head_Prefix);
            builder.Append(Pack_Section_Name);
            builder.Append(Section_Head_Suffix);
            builder.Append("\n");
            builder.Append(Protocol_Key);
            builder.Append("：");
            builder.Append(_protocol);
            builder.Append("\n");
            builder.Append(Block_Count_Key);
            builder.Append("：");
            builder.Append(_notes.Count.ToString());
            builder.Append("\n");
            Append_Pack_Section<int>(builder, Int_Section_Name, _int_blocks);
            Append_Pack_Section<long>(builder, Long_Section_Name, _long_blocks);
            Append_Pack_Section<bool>(builder, Bool_Section_Name, _bool_blocks);
            Append_Pack_Section<string>(builder, Str_Section_Name, _str_blocks);
            return builder.ToString();
        }

        /// <summary>
        /// 整区恢复——按打包头校验协议与块清单，全过才整体写入；任一门禁不过即整体不写入。
        /// </summary>
        /// <param name="pack">打包串。</param>
        /// <returns>门禁结论；失败时经 Trace 出声列明细。</returns>
        public Unpack_Result Set_Unpack(string pack)
        {
            if (pack == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 打包串为 null");
                return Unpack_Result.Unpack_Fail_Format;
            }
            if (_pack_gate() == false)
            {
                throw new InvalidOperationException("整区恢复只在 Core_State = Stopped 时允许");
            }
            string protocol;
            int declared_count;
            Dictionary<int, string> int_raw;
            Dictionary<int, string> long_raw;
            Dictionary<int, string> bool_raw;
            Dictionary<int, string> str_raw;
            Unpack_Result parse_result = Parse_Pack(pack, out protocol, out declared_count, out int_raw, out long_raw, out bool_raw, out str_raw);
            if (parse_result != Unpack_Result.Unpack_OK)
            {
                return parse_result;
            }
            if (string.Equals(Get_Major(protocol), Get_Major(_protocol), StringComparison.Ordinal) == false)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 协议不兼容 | pack=" + protocol + " | current=" + _protocol);
                return Unpack_Result.Unpack_Fail_Protocol;
            }
            if (declared_count != _notes.Count)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 块数不符 | declared=" + declared_count.ToString() + " | current=" + _notes.Count.ToString());
                return Unpack_Result.Unpack_Fail_Block;
            }
            Dictionary<int, int[]> int_decoded;
            Dictionary<int, long[]> long_decoded;
            Dictionary<int, bool[]> bool_decoded;
            Dictionary<int, string[]> str_decoded;
            if (Try_Decode_Block<int>(int_raw, _int_blocks, Int_Section_Name, out int_decoded) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Decode_Block<long>(long_raw, _long_blocks, Long_Section_Name, out long_decoded) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Decode_Block<bool>(bool_raw, _bool_blocks, Bool_Section_Name, out bool_decoded) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Decode_Block<string>(str_raw, _str_blocks, Str_Section_Name, out str_decoded) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            Write_Block<int>(_int_blocks, int_decoded);
            Write_Block<long>(_long_blocks, long_decoded);
            Write_Block<bool>(_bool_blocks, bool_decoded);
            Write_Block<string>(_str_blocks, str_decoded);
            return Unpack_Result.Unpack_OK;
        }

        /// <summary>
        /// 输出一个类型数据段——段内按块 ID 升序，值为 JSON 数组。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="section_name">段落名。</param>
        /// <param name="blocks">目标类型块表。</param>
        private void Append_Pack_Section<T>(StringBuilder builder, string section_name, Dictionary<int, T[]> blocks)
        {
            builder.Append(Section_Head_Prefix);
            builder.Append(section_name);
            builder.Append(Section_Head_Suffix);
            builder.Append("\n");
            List<int> keys = new List<int>(blocks.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                builder.Append(keys[i].ToString());
                builder.Append("：");
                builder.Append(JsonSerializer.Serialize<T[]>(blocks[keys[i]], Pack_Json_Options));
                builder.Append("\n");
            }
        }

        /// <summary>
        /// 解析打包串为四类原始行表与打包头——只做语法层拆分，不做块清单校验。
        /// </summary>
        /// <param name="pack">打包串。</param>
        /// <param name="protocol">打包头声明的协议串。</param>
        /// <param name="declared_count">打包头声明的块数。</param>
        /// <param name="int_raw">int 段原始行（块 ID → JSON 数组文本）。</param>
        /// <param name="long_raw">long 段原始行。</param>
        /// <param name="bool_raw">bool 段原始行。</param>
        /// <param name="str_raw">string 段原始行。</param>
        /// <returns>解析结论；格式非法即返回失败并出声。</returns>
        private Unpack_Result Parse_Pack(string pack, out string protocol, out int declared_count,
            out Dictionary<int, string> int_raw, out Dictionary<int, string> long_raw,
            out Dictionary<int, string> bool_raw, out Dictionary<int, string> str_raw)
        {
            protocol = "";
            declared_count = -1;
            int_raw = new Dictionary<int, string>();
            long_raw = new Dictionary<int, string>();
            bool_raw = new Dictionary<int, string>();
            str_raw = new Dictionary<int, string>();
            string[] lines = pack.Split('\n');
            string section = "";
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string head_name;
                if (Try_Parse_Section_Head(line, out head_name) == true)
                {
                    section = head_name;
                    continue;
                }
                int separator = line.IndexOf('：');
                if (separator <= 0)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 行无键值分隔 | line=" + (i + 1).ToString());
                    return Unpack_Result.Unpack_Fail_Format;
                }
                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                if (string.Equals(section, Pack_Section_Name, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                        continue;
                    }
                    if (string.Equals(key, Block_Count_Key, StringComparison.Ordinal) == true)
                    {
                        int count;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) == false)
                        {
                            _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 块数不可解析 | value=" + value);
                            return Unpack_Result.Unpack_Fail_Format;
                        }
                        declared_count = count;
                        continue;
                    }
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 打包头未知键 | key=" + key);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                Dictionary<int, string>? target = Pick_Raw_Section(section, int_raw, long_raw, bool_raw, str_raw);
                if (target == null)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 未知段落 | section=" + section);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                int block_id;
                if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out block_id) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 块 ID 不可解析 | key=" + key);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                if (target.ContainsKey(block_id) == true)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 块 ID 重复 | id=" + block_id.ToString());
                    return Unpack_Result.Unpack_Fail_Format;
                }
                target.Add(block_id, value);
            }
            if (declared_count < 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 缺少块数声明");
                return Unpack_Result.Unpack_Fail_Format;
            }
            if (protocol.Length == 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 缺少协议声明");
                return Unpack_Result.Unpack_Fail_Format;
            }
            return Unpack_Result.Unpack_OK;
        }

        /// <summary>
        /// 按段落名取对应的原始行表。
        /// </summary>
        /// <param name="section">段落名。</param>
        /// <param name="int_raw">int 段原始行。</param>
        /// <param name="long_raw">long 段原始行。</param>
        /// <param name="bool_raw">bool 段原始行。</param>
        /// <param name="str_raw">string 段原始行。</param>
        /// <returns>对应行表；段落名未知返回 null。</returns>
        private static Dictionary<int, string>? Pick_Raw_Section(string section,
            Dictionary<int, string> int_raw, Dictionary<int, string> long_raw,
            Dictionary<int, string> bool_raw, Dictionary<int, string> str_raw)
        {
            if (string.Equals(section, Int_Section_Name, StringComparison.Ordinal) == true)
            {
                return int_raw;
            }
            if (string.Equals(section, Long_Section_Name, StringComparison.Ordinal) == true)
            {
                return long_raw;
            }
            if (string.Equals(section, Bool_Section_Name, StringComparison.Ordinal) == true)
            {
                return bool_raw;
            }
            if (string.Equals(section, Str_Section_Name, StringComparison.Ordinal) == true)
            {
                return str_raw;
            }
            return null;
        }

        /// <summary>
        /// 反序列化并校验一个类型段——ID 集合双向一致、长度与注册一致，任一不符即出声并失败。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="raw">原始行表。</param>
        /// <param name="blocks">目标类型块表（当前注册现状）。</param>
        /// <param name="section_name">段落名（出声用）。</param>
        /// <param name="decoded">解码结果（仅成功时有意义）。</param>
        /// <returns>全部通过返回 true。</returns>
        private bool Try_Decode_Block<T>(Dictionary<int, string> raw, Dictionary<int, T[]> blocks,
            string section_name, out Dictionary<int, T[]> decoded)
        {
            decoded = new Dictionary<int, T[]>();
            foreach (int block_id in raw.Keys)
            {
                if (blocks.ContainsKey(block_id) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 块未注册 | section=" + section_name + " | id=" + block_id.ToString());
                    return false;
                }
            }
            foreach (int block_id in blocks.Keys)
            {
                if (raw.ContainsKey(block_id) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 打包缺少块 | section=" + section_name + " | id=" + block_id.ToString());
                    return false;
                }
            }
            foreach (int block_id in blocks.Keys)
            {
                T[]? values;
                try
                {
                    values = JsonSerializer.Deserialize<T[]>(raw[block_id], Pack_Json_Options);
                }
                catch (JsonException ex)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 数据不可解析 | section=" + section_name + " | id=" + block_id.ToString() + " | " + ex.Message);
                    return false;
                }
                if (values == null)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 数据为空 | section=" + section_name + " | id=" + block_id.ToString());
                    return false;
                }
                if (values.Length != blocks[block_id].Length)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 | 长度不符 | section=" + section_name + " | id=" + block_id.ToString() + " | expected=" + blocks[block_id].Length.ToString() + " | actual=" + values.Length.ToString());
                    return false;
                }
                decoded.Add(block_id, values);
            }
            return true;
        }

        /// <summary>
        /// 把一个类型段的解码结果整体写入现有块——调用前须已通过全部校验。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="blocks">目标类型块表。</param>
        /// <param name="decoded">解码结果。</param>
        private static void Write_Block<T>(Dictionary<int, T[]> blocks, Dictionary<int, T[]> decoded)
        {
            foreach (int block_id in decoded.Keys)
            {
                Array.Copy(decoded[block_id], blocks[block_id], decoded[block_id].Length);
            }
        }

        /// <summary>
        /// 识别段头行——形如「————段落名——————」。
        /// </summary>
        /// <param name="line">待判定行。</param>
        /// <param name="section_name">解析出的段落名。</param>
        /// <returns>是段头返回 true。</returns>
        private static bool Try_Parse_Section_Head(string line, out string section_name)
        {
            section_name = "";
            if (line.StartsWith(Section_Head_Prefix, StringComparison.Ordinal) == false)
            {
                return false;
            }
            if (line.EndsWith(Section_Head_Suffix, StringComparison.Ordinal) == false)
            {
                return false;
            }
            int name_length = line.Length - Section_Head_Prefix.Length - Section_Head_Suffix.Length;
            if (name_length <= 0)
            {
                return false;
            }
            section_name = line.Substring(Section_Head_Prefix.Length, name_length);
            return true;
        }

        /// <summary>
        /// 取协议串的主版本段——用于 MAJOR 一致性校验。
        /// </summary>
        /// <param name="protocol">协议串（形如 0.3）。</param>
        /// <returns>主版本段。</returns>
        private static string Get_Major(string protocol)
        {
            if (protocol == null)
            {
                return "";
            }
            int dot = protocol.IndexOf('.');
            if (dot <= 0)
            {
                return protocol;
            }
            return protocol.Substring(0, dot);
        }

        /// <summary>
        /// 生成打包协议串——取 Tree 程序集版本的主次两段。
        /// </summary>
        /// <returns>协议串（形如 0.3）。</returns>
        private static string Build_Protocol()
        {
            Version? version = typeof(I_Data_Space).Assembly.GetName().Version;
            if (version == null)
            {
                return "0";
            }
            return version.Major.ToString() + "." + version.Minor.ToString();
        }

        /// <summary>
        /// 生成打包 JSON 选项——中文不转义，保持可读。
        /// </summary>
        /// <returns>选项实例。</returns>
        private static JsonSerializerOptions Build_Pack_Json_Options()
        {
            JsonSerializerOptions options = new JsonSerializerOptions();
            options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
            return options;
        }

        /// <summary>
        /// 注册块——四类共用，承担 ID 查重与入参校验。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="id">块 ID。</param>
        /// <param name="length">块长度。</param>
        /// <param name="note">块注释。</param>
        /// <param name="blocks">目标类型块表。</param>
        private void Add_Block<T>(int id, int length, string note, Dictionary<int, T[]> blocks)
        {
            if (_notes.ContainsKey(id) == true)
            {
                throw new ArgumentException("块 ID 已被占用：" + id.ToString(), "id");
            }
            if (length <= 0)
            {
                throw new ArgumentOutOfRangeException("length", "块长度必须为正：" + length.ToString());
            }
            if (note == null)
            {
                throw new ArgumentNullException("note", "块注释必填——它是台账的 Value");
            }
            _notes.Add(id, note);
            blocks.Add(id, new T[length]);
        }

        /// <summary>
        /// 按 ID 取块数组——未注册即抛异常（越界属编码错误，不返回错误码）。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="id">块 ID。</param>
        /// <param name="blocks">目标类型块表。</param>
        /// <returns>块数组本体。</returns>
        private T[] Get_Block<T>(int id, Dictionary<int, T[]> blocks)
        {
            T[]? found = null;
            if (blocks.TryGetValue(id, out found) == false || found == null)
            {
                throw new KeyNotFoundException("块 ID 未注册：" + id.ToString());
            }
            return found;
        }

        /// <summary>
        /// 输出一个类型段——空集合也输出段落头。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="builder">目标缓冲。</param>
        /// <param name="section_name">段落名（= 类型名）。</param>
        /// <param name="blocks">目标类型块表。</param>
        private void Append_Section<T>(StringBuilder builder, string section_name, Dictionary<int, T[]> blocks)
        {
            builder.Append("————");
            builder.Append(section_name);
            builder.Append("——————\n");
            List<int> keys = new List<int>(blocks.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                builder.Append(keys[i].ToString());
                builder.Append("：");
                builder.Append(_notes[keys[i]]);
                builder.Append("\n");
            }
        }
    }
}
