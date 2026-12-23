using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Keel_Main;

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
        /// 取包门禁——由内核注入：返回 false 表示当前时刻不允许整区打包（有帧正在执行）。
        /// 快照取点在帧外：帧边界取值才不撕裂状态。
        /// </summary>
        private readonly Func<bool> _pack_gate;

        /// <summary>
        /// 灌包门禁——由内核注入：返回 false 表示当前状态不允许整区恢复。
        /// 恢复只在未启动时允许——运行中灌包会撕裂正在演进的帧序。
        /// </summary>
        private readonly Func<bool> _unpack_gate;

        /// <summary>
        /// 统一出声出口——内核注入。
        /// </summary>
        private I_Log _log;

        /// <summary>
        /// 构造空数据区。
        /// </summary>
        /// <param name="pack_gate">取包门禁；返回 false 时整区打包被拒。</param>
        /// <param name="unpack_gate">灌包门禁；返回 false 时整区恢复被拒。</param>
        /// <param name="log">统一出声出口。</param>
        public Data_Space(Func<bool> pack_gate, Func<bool> unpack_gate, I_Log log)
        {
            _int_blocks = new Dictionary<int, int[]>();
            _long_blocks = new Dictionary<int, long[]>();
            _bool_blocks = new Dictionary<int, bool[]>();
            _str_blocks = new Dictionary<int, string[]>();
            _notes = new Dictionary<int, string>();
            _spec_kinds = new Dictionary<int, string>();
            _spec_lengths = new Dictionary<int, int>();
            _pack_gate = pack_gate;
            _unpack_gate = unpack_gate;
            _log = log;
        }
        /// <summary>
        /// 块规格表——块 ID → 类别字符（i / l / b / s）。
        /// </summary>
        private readonly Dictionary<int, string> _spec_kinds;
        /// <summary>
        /// 块规格表——块 ID → 登记长度（峰值容量）；序列化按有效长度，复原按登记长度补齐。
        /// </summary>
        private readonly Dictionary<int, int> _spec_lengths;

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
        /// 复原期自动建块的台账注释——打包文本只带块 ID 与值，注释信息不随包搬移。
        /// </summary>
        private const string Restore_Block_Note = "复原自动建块";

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
            _spec_kinds.Remove(id);
            _spec_lengths.Remove(id);
        }

        /// <summary>
        /// 台账查询——四段（Int / Long / Bool / Str），段落顺序固定，段内按块 ID 升序。
        /// </summary>
        /// <returns>规范化串。</returns>
        public string Get_Space_Info()
        {
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Space_Info);
            Append_Section<int>(builder, Format_Keys.Title_Space_Int, _int_blocks);
            Append_Section<long>(builder, Format_Keys.Title_Space_Long, _long_blocks);
            Append_Section<bool>(builder, Format_Keys.Title_Space_Bool, _bool_blocks);
            Append_Section<string>(builder, Format_Keys.Title_Space_Str, _str_blocks);
            return builder.ToString();
        }
        /// <summary>
        /// 统计某类别下「有效长度大于零」的块数——整区包的块数声明（稀疏后 = 实际写出的行数）。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="blocks">目标类型块表。</param>
        /// <returns>行数。</returns>
        private static int Count_Pack_Rows<T>(Dictionary<int, T[]> blocks)
        {
            int count = 0;
            foreach (int block_id in blocks.Keys)
            {
                if (Trim_Count<T>(blocks[block_id]) > 0)
                {
                    count = count + 1;
                }
            }
            return count;
        }
        /// <summary>
        /// 输出块规格段——每个已注册块一行「类别字符 | 登记长度」，复原按它建块补齐。
        /// 规格段与值段分离：值段只写有效前缀，全默认块在值段整行不出现，长度信息仍完整。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        private void Append_Block_Specs(StringBuilder builder)
        {
            KRT_Text.Append_Title(builder, Format_Keys.Title_Blocks, string.Empty);
            List<int> keys = new List<int>(_spec_lengths.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                int block_id = keys[i];
                string[] texts = new string[2];
                texts[0] = _spec_kinds[block_id];
                texts[1] = _spec_lengths[block_id].ToString(CultureInfo.InvariantCulture);
                KRT_Text.Append_Safe_Values(builder, block_id.ToString(), texts, _log, "Data_Space");
            }
        }

        /// <summary>
        /// 整区打包——全部已注册块的值按固定顺序落成文本（段内按块 ID 升序）。
        /// </summary>
        /// <returns>规范化串：Pack 头段（协议 / 块数）+ 四类数据段。</returns>
        public string Get_Pack()
        {
            if (_pack_gate() == false)
            {
                throw new InvalidOperationException("整区打包只在帧外允许（有帧正在执行）");
            }
            int block_rows = Count_Pack_Rows<int>(_int_blocks)
                + Count_Pack_Rows<long>(_long_blocks)
                + Count_Pack_Rows<bool>(_bool_blocks)
                + Count_Pack_Rows<string>(_str_blocks);
            StringBuilder builder = new StringBuilder();
            KRT_Text.Append_Version_Head(builder, Format_Keys.Kind_Data_Pack);
            KRT_Text.Append_Title(builder, Format_Keys.Title_Pack, string.Empty);
            KRT_Text.Append_Value(builder, Format_Keys.Block_Count_Key, block_rows.ToString());
            Append_Block_Specs(builder);
            Append_Pack_Section<int>(builder, Format_Keys.Title_Space_Int, _int_blocks);
            Append_Pack_Section<long>(builder, Format_Keys.Title_Space_Long, _long_blocks);
            Append_Pack_Section<bool>(builder, Format_Keys.Title_Space_Bool, _bool_blocks);
            Append_Pack_Section<string>(builder, Format_Keys.Title_Space_Str, _str_blocks);
            return builder.ToString();
        }

        /// <summary>
        /// 整区恢复——按打包头校验协议与块清单，全过才整体写入；任一门禁不过即整体不写入。
        /// </summary>
        /// <param name="pack">打包串。</param>
        /// <returns>门禁结论；失败时经日志出口出声列明细。</returns>
        public Unpack_Result Set_Unpack(string pack)
        {
            if (pack == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 打包串为 null");
                return Unpack_Result.Unpack_Fail_Format;
            }
            if (_unpack_gate() == false)
            {
                throw new InvalidOperationException("整区恢复只在未启动时允许");
            }
            string protocol;
            int declared_count;
            Dictionary<int, string> spec_raw;
            Dictionary<int, string> int_raw;
            Dictionary<int, string> long_raw;
            Dictionary<int, string> bool_raw;
            Dictionary<int, string> str_raw;
            Unpack_Result parse_result = Parse_Pack(pack, out protocol, out declared_count, out spec_raw, out int_raw, out long_raw, out bool_raw, out str_raw);
            if (parse_result != Unpack_Result.Unpack_OK)
            {
                return parse_result;
            }
            if (string.Equals(KRT_Text.Get_Major(protocol), KRT_Text.Get_Major(KRT_Text.Protocol_Text), StringComparison.Ordinal) == false)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 协议不兼容 ｜ pack=" + protocol + " ｜ current=" + KRT_Text.Protocol_Text);
                return Unpack_Result.Unpack_Fail_Protocol;
            }
            int actual_count = int_raw.Count + long_raw.Count + bool_raw.Count + str_raw.Count;
            if (declared_count != actual_count)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块数不符 ｜ declared=" + declared_count.ToString() + " ｜ actual=" + actual_count.ToString());
                return Unpack_Result.Unpack_Fail_Block;
            }
            // 复原输入只有快照——块结构按规格段重建（旧包无规格段时按值个数重建），值段只覆盖有效前缀
            Clear_All_Blocks();
            if (Try_Open_Block<int>(int_raw, spec_raw, Format_Keys.Title_Space_Int, _int_blocks) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Open_Block<long>(long_raw, spec_raw, Format_Keys.Title_Space_Long, _long_blocks) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Open_Block<bool>(bool_raw, spec_raw, Format_Keys.Title_Space_Bool, _bool_blocks) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
            if (Try_Open_Block<string>(str_raw, spec_raw, Format_Keys.Title_Space_Str, _str_blocks) == false)
            {
                return Unpack_Result.Unpack_Fail_Block;
            }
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
            KRT_Text.Append_Title(builder, section_name, string.Empty);
            List<int> keys = new List<int>(blocks.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                T[] values = blocks[keys[i]];
                int count = Trim_Count<T>(values);
                if (count <= 0)
                {
                    continue;
                }
                string[] texts = new string[count];
                for (int j = 0; j < count; j = j + 1)
                {
                    texts[j] = Value_To_Text<T>(values[j]);
                }
                KRT_Text.Append_Safe_Values(builder, keys[i].ToString(), texts, _log, "Data_Space");
            }
        }
        /// <summary>
        /// 把一个块元素转成序列化文本——bool 取 true/false，int / long 走不变文化，string 原样。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="value">元素值。</param>
        /// <returns>文本形态。</returns>
        private static string Value_To_Text<T>(T value)
        {
            if (value == null)
            {
                return string.Empty;
            }
            if (typeof(T) == typeof(bool))
            {
                bool flag = (bool)(object)value;
                if (flag == true)
                {
                    return "true";
                }
                return "false";
            }
            if (typeof(T) == typeof(int))
            {
                return ((int)(object)value).ToString(CultureInfo.InvariantCulture);
            }
            if (typeof(T) == typeof(long))
            {
                return ((long)(object)value).ToString(CultureInfo.InvariantCulture);
            }
            if (typeof(T) == typeof(string))
            {
                return (string)(object)value;
            }
            return string.Empty;
        }
        /// <summary>
        /// 把一段序列化文本还原成块元素——类型不符或格式非法即失败。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="text">文本形态。</param>
        /// <param name="value">还原结果。</param>
        /// <returns>还原成功返回 true。</returns>
        private static bool Try_Parse_Value<T>(string text, out T value)
        {
            value = default(T)!;
            if (typeof(T) == typeof(string))
            {
                value = (T)(object)text;
                return true;
            }
            if (typeof(T) == typeof(bool))
            {
                if (string.Equals(text, "true", StringComparison.Ordinal) == true)
                {
                    value = (T)(object)true;
                    return true;
                }
                if (string.Equals(text, "false", StringComparison.Ordinal) == true)
                {
                    value = (T)(object)false;
                    return true;
                }
                return false;
            }
            if (typeof(T) == typeof(int))
            {
                int parsed_int;
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed_int) == false)
                {
                    return false;
                }
                value = (T)(object)parsed_int;
                return true;
            }
            if (typeof(T) == typeof(long))
            {
                long parsed_long;
                if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed_long) == false)
                {
                    return false;
                }
                value = (T)(object)parsed_long;
                return true;
            }
            return false;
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
        /// <param name="spec_raw">规格段原始行（块 ID → `类别字符|登记长度`）。</param>
        private Unpack_Result Parse_Pack(string pack, out string protocol, out int declared_count,
            out Dictionary<int, string> spec_raw, out Dictionary<int, string> int_raw,
            out Dictionary<int, string> long_raw, out Dictionary<int, string> bool_raw,
            out Dictionary<int, string> str_raw)
        {
            protocol = "";
            declared_count = -1;
            spec_raw = new Dictionary<int, string>();
            int_raw = new Dictionary<int, string>();
            long_raw = new Dictionary<int, string>();
            bool_raw = new Dictionary<int, string>();
            str_raw = new Dictionary<int, string>();
            string[] lines = pack.Split(Format_Keys.Line_End);
            string section = "";
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                string title;
                if (KRT_Text.Try_Parse_Title(line, out title) == true)
                {
                    section = title;
                    continue;
                }
                string key;
                string value;
                if (KRT_Text.Try_Split_Key_Value(line, out key, out value) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 行无键值分隔 ｜ line=" + (i + 1).ToString());
                    return Unpack_Result.Unpack_Fail_Format;
                }
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                        continue;
                    }
                    if (string.Equals(key, Format_Keys.Kind_Key, StringComparison.Ordinal) == true)
                    {
                        continue;
                    }
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 版本头未知键 ｜ key=" + key);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                if (string.Equals(section, Format_Keys.Title_Pack, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Block_Count_Key, StringComparison.Ordinal) == true)
                    {
                        int count;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) == false)
                        {
                            _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块数不可解析 ｜ value=" + value);
                            return Unpack_Result.Unpack_Fail_Format;
                        }
                        declared_count = count;
                        continue;
                    }
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 打包头未知键 ｜ key=" + key);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                if (string.Equals(section, Format_Keys.Title_Blocks, StringComparison.Ordinal) == true)
                {
                    int spec_id;
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out spec_id) == false)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 规格块 ID 不可解析 ｜ key=" + key);
                        return Unpack_Result.Unpack_Fail_Format;
                    }
                    if (spec_raw.ContainsKey(spec_id) == true)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 规格块 ID 重复 ｜ id=" + spec_id.ToString());
                        return Unpack_Result.Unpack_Fail_Format;
                    }
                    spec_raw.Add(spec_id, value);
                    continue;
                }
                Dictionary<int, string>? target = Pick_Raw_Section(section, int_raw, long_raw, bool_raw, str_raw);
                if (target == null)
                {
                    // 快照壳段与单元清单段随包同行，不参与块数据还原——跳过；其余未知段落仍拒
                    if (string.Equals(section, Format_Keys.Title_Snapshot, StringComparison.Ordinal) == true
                        || string.Equals(section, Format_Keys.Title_Units, StringComparison.Ordinal) == true)
                    {
                        continue;
                    }
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 未知段落 ｜ section=" + section);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                int block_id;
                if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out block_id) == false)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块 ID 不可解析 ｜ key=" + key);
                    return Unpack_Result.Unpack_Fail_Format;
                }
                if (target.ContainsKey(block_id) == true)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块 ID 重复 ｜ id=" + block_id.ToString());
                    return Unpack_Result.Unpack_Fail_Format;
                }
                target.Add(block_id, value);
            }
            if (declared_count < 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 缺少块数声明");
                return Unpack_Result.Unpack_Fail_Format;
            }
            if (protocol.Length == 0)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 缺少协议声明");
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
            if (string.Equals(section, Format_Keys.Title_Space_Int, StringComparison.Ordinal) == true)
            {
                return int_raw;
            }
            if (string.Equals(section, Format_Keys.Title_Space_Long, StringComparison.Ordinal) == true)
            {
                return long_raw;
            }
            if (string.Equals(section, Format_Keys.Title_Space_Bool, StringComparison.Ordinal) == true)
            {
                return bool_raw;
            }
            if (string.Equals(section, Format_Keys.Title_Space_Str, StringComparison.Ordinal) == true)
            {
                return str_raw;
            }
            return null;
        }

        /// <summary>按包开辟一个类型段——先按规格段建满登记长度（旧包无规格段时按值个数），再用值段覆盖有效前缀。</summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="raw">原始行表。</param>
        /// <param name="spec_raw">规格段原始行——按它建满登记长度，值段只覆盖有效前缀。</param>
        /// <param name="section_name">段落名（出声用）。</param>
        /// <param name="blocks">目标类型块表（调用前须已清空）。</param>
        /// <returns>全部通过返回 true。</returns>
        private bool Try_Open_Block<T>(Dictionary<int, string> raw, Dictionary<int, string> spec_raw, string section_name, Dictionary<int, T[]> blocks)
        {
            string expect_kind = Kind_Of<T>();
            foreach (int spec_id in spec_raw.Keys)
            {
                string[] spec_parts = KRT_Text.Split_Values(spec_raw[spec_id]);
                if (spec_parts.Length != 2)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 规格行形态非法 ｜ section=" + section_name + " ｜ id=" + spec_id.ToString());
                    return false;
                }
                if (string.Equals(spec_parts[0], expect_kind, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                int length;
                if (int.TryParse(spec_parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out length) == false || length <= 0)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 规格长度不可解析 ｜ section=" + section_name + " ｜ id=" + spec_id.ToString());
                    return false;
                }
                if (_notes.ContainsKey(spec_id) == true)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块 ID 重复 ｜ section=" + section_name + " ｜ id=" + spec_id.ToString());
                    return false;
                }
                _notes.Add(spec_id, Restore_Block_Note);
                _spec_kinds.Add(spec_id, expect_kind);
                _spec_lengths.Add(spec_id, length);
                blocks.Add(spec_id, new T[length]);
            }
            foreach (int block_id in raw.Keys)
            {
                string[] parts = KRT_Text.Split_Values(raw[block_id]);
                if (parts.Length <= 0)
                {
                    _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块长度为空 ｜ section=" + section_name + " ｜ id=" + block_id.ToString());
                    return false;
                }
                T[] values = new T[0];
                T[]? found;
                if (blocks.TryGetValue(block_id, out found) == false)
                {
                    if (_notes.ContainsKey(block_id) == true)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 块 ID 重复 ｜ section=" + section_name + " ｜ id=" + block_id.ToString());
                        return false;
                    }
                    values = new T[parts.Length];
                    _notes.Add(block_id, Restore_Block_Note);
                    _spec_kinds.Add(block_id, expect_kind);
                    _spec_lengths.Add(block_id, parts.Length);
                    blocks.Add(block_id, values);
                }
                else
                {
                    values = found ?? new T[0];
                    if (parts.Length > values.Length)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 值个数超出登记长度 ｜ section=" + section_name + " ｜ id=" + block_id.ToString() + " ｜ values=" + parts.Length.ToString() + " ｜ length=" + values.Length.ToString());
                        return false;
                    }
                }
                for (int i = 0; i < parts.Length; i = i + 1)
                {
                    T parsed;
                    if (Try_Parse_Value<T>(parts[i], out parsed) == false)
                    {
                        _log.Log_Write(Log_Levels.Log_Level_Err, "Data_Space", "整区恢复失败 ｜ 数据不可解析 ｜ section=" + section_name + " ｜ id=" + block_id.ToString() + " ｜ value=" + parts[i]);
                        return false;
                    }
                    values[i] = parsed;
                }
            }
            return true;
        }

        /// <summary>
        /// 清空全部块表与台账——复原前调用，块结构完全由包决定。
        /// </summary>
        private void Clear_All_Blocks()
        {
            _notes.Clear();
            _int_blocks.Clear();
            _long_blocks.Clear();
            _bool_blocks.Clear();
            _str_blocks.Clear();
            _spec_kinds.Clear();
            _spec_lengths.Clear();
        }
        /// <summary>
        /// 块元素类型对应的类别字符——规格段与复原建块共用一份判定。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <returns>类别字符（i / l / b / s）。</returns>
        private static string Kind_Of<T>()
        {
            if (typeof(T) == typeof(int))
            {
                return Format_Keys.Block_Kind_Int;
            }
            if (typeof(T) == typeof(long))
            {
                return Format_Keys.Block_Kind_Long;
            }
            if (typeof(T) == typeof(bool))
            {
                return Format_Keys.Block_Kind_Bool;
            }
            return Format_Keys.Block_Kind_Str;
        }
        /// <summary>
        /// 判定一个块元素是否为类型默认值——稀疏序列化的修剪判据。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="value">元素值。</param>
        /// <returns>是默认值返回 true。</returns>
        private static bool Is_Default<T>(T value)
        {
            if (typeof(T) == typeof(string))
            {
                object? boxed = value;
                return string.IsNullOrEmpty(boxed as string);
            }
            T fallback = default(T)!;
            return EqualityComparer<T>.Default.Equals(value, fallback);
        }
        /// <summary>
        /// 计算块的有效长度——从尾部剥掉连续默认值；全默认返回 0（块级稀疏：整行不写）。
        /// </summary>
        /// <typeparam name="T">块元素类型。</typeparam>
        /// <param name="values">块数组（登记长度的完整数组）。</param>
        /// <returns>有效长度。</returns>
        private static int Trim_Count<T>(T[] values)
        {
            for (int i = values.Length - 1; i >= 0; i = i - 1)
            {
                if (Is_Default<T>(values[i]) == false)
                {
                    return i + 1;
                }
            }
            return 0;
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
            _spec_kinds.Add(id, Kind_Of<T>());
            _spec_lengths.Add(id, length);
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
            KRT_Text.Append_Title(builder, section_name, string.Empty);
            List<int> keys = new List<int>(blocks.Keys);
            keys.Sort();
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                KRT_Text.Append_Safe_Value(builder, keys[i].ToString(), _notes[keys[i]], _log, "Data_Space");
            }
        }
    }
}
