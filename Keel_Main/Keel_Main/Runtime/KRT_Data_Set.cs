using System;
using System.Collections.Generic;
using System.Globalization;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 数据集实现——多包叠加、下标索引、指纹累积（数据三类划分的「静态」层 → design-data.md §十）。
    /// 加载即校验：任一不合法则整包不加载并出声，已加载的其他包保持原状。
    /// 热路径走「类型下标 + 参数下标」两次数组访问，无哈希、无字符串比较。
    /// </summary>
    internal sealed class KRT_Data_Set : I_Data_Set
    {
        /// <summary>
        /// 一个参数行——键、类型字符与按类型承载的值。
        /// </summary>
        private sealed class Param_Row
        {
            /// <summary>
            /// 参数键。
            /// </summary>
            public string Key = string.Empty;
            /// <summary>
            /// 类型字符（i / l / b / s）。
            /// </summary>
            public char Kind = 'i';
            /// <summary>
            /// long 取值（i / l 使用）。
            /// </summary>
            public long Long_Value;
            /// <summary>
            /// bool 取值（b 使用）。
            /// </summary>
            public bool Bool_Value;
            /// <summary>
            /// 字符串取值（s 使用）。
            /// </summary>
            public string Str_Value = string.Empty;
        }

        /// <summary>
        /// 一个类型行——类型键、行为类键、类别与参数表。
        /// </summary>
        private sealed class Type_Row
        {
            /// <summary>
            /// 类型键。
            /// </summary>
            public string Type_Key = string.Empty;
            /// <summary>
            /// 行为类键（会话注册表中的单元类型键）。
            /// </summary>
            public string Unit_Key = string.Empty;
            /// <summary>
            /// 单元类别（Cats / Dogs / State / Modal）。
            /// </summary>
            public string Category = string.Empty;
            /// <summary>
            /// 参数表——顺序即参数下标（0 起，对外 1 起）。
            /// </summary>
            public List<Param_Row> Params = new List<Param_Row>();
            /// <summary>
            /// 参数键 → 参数下标（0 起）。
            /// </summary>
            public Dictionary<string, int> Param_Index = new Dictionary<string, int>(StringComparer.Ordinal);
        }

        /// <summary>
        /// 出声出口——延迟绑定：会话建立后由运行环境注入；绑定前失败只记 `Last_Error`。
        /// </summary>
        private I_Log? _log;

        /// <summary>
        /// 最近一次失败原因——未绑定日志时供调用方读取。
        /// </summary>
        private string _last_error = string.Empty;

        /// <summary>
        /// 文件读取出口。
        /// </summary>
        private readonly I_File_IO _io;

        /// <summary>
        /// 类型表——下标 = 类型下标 − 1。
        /// </summary>
        private readonly List<Type_Row> _types;

        /// <summary>
        /// 类型键 → 类型下标（1 起）。
        /// </summary>
        private readonly Dictionary<string, int> _type_index;

        /// <summary>
        /// 指纹累积值——FNV-1a 64，按加载顺序累积。
        /// </summary>
        private ulong _hash;

        /// <summary>
        /// 已加载包数。
        /// </summary>
        private int _pack_count;

        /// <summary>
        /// 构造空数据集。
        /// </summary>
        /// <param name="io">文件读取出口。</param>
        /// <param name="log">出声出口；可为 null（绑定前失败只记 Last_Error）。</param>
        public KRT_Data_Set(I_File_IO io, I_Log? log)
        {
            _io = io;
            _log = log;
            _types = new List<Type_Row>();
            _type_index = new Dictionary<string, int>(StringComparer.Ordinal);
            _hash = 14695981039346656037UL;
            _pack_count = 0;
        }

        /// <summary>
        /// 最近一次失败原因——成功时为空串。
        /// </summary>
        public string Last_Error
        {
            get
            {
                return _last_error;
            }
        }

        /// <summary>
        /// 绑定日志出口——会话建立后由运行环境注入；绑定前失败只记 `Last_Error`。
        /// </summary>
        /// <param name="log">日志出口。</param>
        public void Bind_Log(I_Log log)
        {
            _log = log;
        }

        /// <summary>
        /// 统一出声——有日志出口即写日志，同时记入 `Last_Error`。
        /// </summary>
        /// <param name="level">日志级别。</param>
        /// <param name="message">正文。</param>
        private void Report(int level, string message)
        {
            _last_error = message;
            if (_log != null)
            {
                _log.Log_Write(level, "KRT_Data_Set", message);
            }
        }

        /// <summary>
        /// 数据指纹——十六进制字符串；未加载任何包时为全零串。
        /// </summary>
        public string Hash
        {
            get
            {
                return _hash.ToString("x16", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>
        /// 已加载类型总数。
        /// </summary>
        public int Type_Count
        {
            get
            {
                return _types.Count;
            }
        }

        /// <summary>
        /// 加载一个数据集文件——解析成功后才合并进本容器。
        /// </summary>
        /// <param name="path">数据集文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        public bool Load(string path)
        {
            if (string.IsNullOrEmpty(path) == true)
            {
                Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ 路径为空");
                return false;
            }
            if (_io.Exists(path) == false)
            {
                Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ 文件不存在 ｜ path=" + path);
                return false;
            }
            string text;
            try
            {
                text = _io.Read_Text(path);
            }
            catch (Exception ex)
            {
                Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ 读取异常 ｜ path=" + path + " ｜ " + ex.Message);
                return false;
            }
            List<Type_Row> parsed = new List<Type_Row>();
            if (Parse(text, path, parsed) == false)
            {
                return false;
            }
            for (int i = 0; i < parsed.Count; i = i + 1)
            {
                Merge(parsed[i], path);
            }
            Accumulate_Hash(text);
            _pack_count = _pack_count + 1;
            return true;
        }

        /// <summary>
        /// 按类型键查类型下标。
        /// </summary>
        /// <param name="type_key">类型键。</param>
        /// <returns>类型下标（1 起）；未找到返回 0。</returns>
        public int Find_Type(string type_key)
        {
            if (string.IsNullOrEmpty(type_key) == true)
            {
                return 0;
            }
            int index;
            if (_type_index.TryGetValue(type_key, out index) == false)
            {
                return 0;
            }
            return index;
        }

        /// <summary>
        /// 取类型键。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>类型键；下标无效返回空串并出声。</returns>
        public string Get_Type_Key(int type_index)
        {
            Type_Row? row = Require_Type(type_index, "Get_Type_Key");
            if (row == null)
            {
                return string.Empty;
            }
            return row.Type_Key;
        }

        /// <summary>
        /// 取行为类键。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>单元类型键；下标无效返回空串并出声。</returns>
        public string Get_Unit_Key(int type_index)
        {
            Type_Row? row = Require_Type(type_index, "Get_Unit_Key");
            if (row == null)
            {
                return string.Empty;
            }
            return row.Unit_Key;
        }

        /// <summary>
        /// 取单元类别。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>类别；下标无效返回空串并出声。</returns>
        public string Get_Category(int type_index)
        {
            Type_Row? row = Require_Type(type_index, "Get_Category");
            if (row == null)
            {
                return string.Empty;
            }
            return row.Category;
        }

        /// <summary>
        /// 取参数个数。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <returns>参数个数；下标无效返回 0 并出声。</returns>
        public int Get_Param_Count(int type_index)
        {
            Type_Row? row = Require_Type(type_index, "Get_Param_Count");
            if (row == null)
            {
                return 0;
            }
            return row.Params.Count;
        }

        /// <summary>
        /// 取参数键。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数键；越界返回空串并出声。</returns>
        public string Get_Param_Key(int type_index, int param_index)
        {
            Param_Row? row = Require_Param(type_index, param_index, "Get_Param_Key");
            if (row == null)
            {
                return string.Empty;
            }
            return row.Key;
        }

        /// <summary>
        /// 取参数类型字符。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>类型字符；越界返回空字符并出声。</returns>
        public char Get_Param_Kind(int type_index, int param_index)
        {
            Param_Row? row = Require_Param(type_index, param_index, "Get_Param_Kind");
            if (row == null)
            {
                return '\0';
            }
            return row.Kind;
        }

        /// <summary>
        /// 按参数键查参数下标。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>参数下标（1 起）；未找到返回 0。</returns>
        public int Find_Param(int type_index, string param_key)
        {
            Type_Row? row = Require_Type(type_index, "Find_Param");
            if (row == null || string.IsNullOrEmpty(param_key) == true)
            {
                return 0;
            }
            int index;
            if (row.Param_Index.TryGetValue(param_key, out index) == false)
            {
                return 0;
            }
            return index + 1;
        }

        /// <summary>
        /// 取 long 型参数值。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回 0 并出声。</returns>
        public long Get_Long_At(int type_index, int param_index)
        {
            Param_Row? row = Require_Param(type_index, param_index, "Get_Long_At");
            if (row == null)
            {
                return 0;
            }
            if (row.Kind != 'i' && row.Kind != 'l')
            {
                Report(Log_Levels.Log_Level_Err, "数据集取值失败 ｜ 类型不符 ｜ type=" + type_index.ToString() + " ｜ param=" + param_index.ToString() + " ｜ kind=" + row.Kind.ToString() + " ｜ 期望=i/l");
                return 0;
            }
            return row.Long_Value;
        }

        /// <summary>
        /// 取 bool 型参数值。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回 false 并出声。</returns>
        public bool Get_Bool_At(int type_index, int param_index)
        {
            Param_Row? row = Require_Param(type_index, param_index, "Get_Bool_At");
            if (row == null)
            {
                return false;
            }
            if (row.Kind != 'b')
            {
                Report(Log_Levels.Log_Level_Err, "数据集取值失败 ｜ 类型不符 ｜ type=" + type_index.ToString() + " ｜ param=" + param_index.ToString() + " ｜ kind=" + row.Kind.ToString() + " ｜ 期望=b");
                return false;
            }
            return row.Bool_Value;
        }

        /// <summary>
        /// 取字符串参数值。
        /// </summary>
        /// <param name="type_index">类型下标。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <returns>参数值；越界或类型不符返回空串并出声。</returns>
        public string Get_Str_At(int type_index, int param_index)
        {
            Param_Row? row = Require_Param(type_index, param_index, "Get_Str_At");
            if (row == null)
            {
                return string.Empty;
            }
            if (row.Kind != 's')
            {
                Report(Log_Levels.Log_Level_Err, "数据集取值失败 ｜ 类型不符 ｜ type=" + type_index.ToString() + " ｜ param=" + param_index.ToString() + " ｜ kind=" + row.Kind.ToString() + " ｜ 期望=s");
                return string.Empty;
            }
            return row.Str_Value;
        }

        /// <summary>
        /// 解析一个数据包——成功时产出待合并的类型表；失败时不改动本容器。
        /// </summary>
        /// <param name="text">文件正文。</param>
        /// <param name="path">文件路径（出声用）。</param>
        /// <param name="parsed">输出类型表。</param>
        /// <returns>解析成功返回 true。</returns>
        private bool Parse(string text, string path, List<Type_Row> parsed)
        {
            List<int> type_slots = new List<int>();
            List<string[]> type_cells = new List<string[]>();
            List<int[]> param_slots = new List<int[]>();
            List<string[]> param_cells = new List<string[]>();
            string protocol = string.Empty;
            string section = string.Empty;
            string[] lines = text.Split(Format_Keys.Line_End);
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
                    return Fail(path, (i + 1), "行无键值分隔");
                }
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Types, StringComparison.Ordinal) == true)
                {
                    int slot;
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) == false || slot <= 0)
                    {
                        return Fail(path, (i + 1), "类型下标不可解析");
                    }
                    type_slots.Add(slot);
                    type_cells.Add(KRT_Text.Split_Values(value));
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Params, StringComparison.Ordinal) == true)
                {
                    int type_slot;
                    if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out type_slot) == false || type_slot <= 0)
                    {
                        return Fail(path, (i + 1), "参数行的类型下标不可解析");
                    }
                    string[] cells = KRT_Text.Split_Values(value);
                    if (cells.Length != 4)
                    {
                        return Fail(path, (i + 1), "参数行应为四段（参数下标|参数键|类型字符|值）");
                    }
                    int param_slot;
                    if (int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out param_slot) == false || param_slot <= 0)
                    {
                        return Fail(path, (i + 1), "参数下标不可解析");
                    }
                    param_slots.Add(new int[] { type_slot, param_slot });
                    param_cells.Add(new string[] { cells[1], cells[2], cells[3] });
                    continue;
                }
            }
            if (string.Equals(KRT_Text.Get_Major(protocol), KRT_Text.Get_Major(KRT_Text.Protocol_Text), StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ 协议不兼容 ｜ path=" + path + " ｜ pack=" + protocol + " ｜ current=" + KRT_Text.Protocol_Text);
                return false;
            }
            if (type_cells.Count <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ 无类型段 ｜ path=" + path);
                return false;
            }
            for (int i = 0; i < type_cells.Count; i = i + 1)
            {
                if (type_slots[i] != (i + 1))
                {
                    return Fail(path, 0, "类型下标必须从 1 连续 ｜ 期望=" + (i + 1).ToString() + " ｜ 实际=" + type_slots[i].ToString());
                }
                string[] cells = type_cells[i];
                if (cells.Length != 3)
                {
                    return Fail(path, 0, "类型行应为三段（类型键|行为类键|类别）");
                }
                if (Is_Name_Legal(cells[0]) == false)
                {
                    return Fail(path, 0, "类型键非法（禁点分与空白，且不得为空） ｜ key=" + cells[0]);
                }
                if (Is_Name_Legal(cells[1]) == false)
                {
                    return Fail(path, 0, "行为类键非法 ｜ key=" + cells[1]);
                }
                if (Is_Category_Legal(cells[2]) == false)
                {
                    return Fail(path, 0, "类别非法（Cats / Dogs / State / Modal 之一） ｜ value=" + cells[2]);
                }
                Type_Row row = new Type_Row();
                row.Type_Key = cells[0];
                row.Unit_Key = cells[1];
                row.Category = cells[2];
                for (int j = 0; j < i; j = j + 1)
                {
                    if (string.Equals(parsed[j].Type_Key, row.Type_Key, StringComparison.Ordinal) == true)
                    {
                        return Fail(path, 0, "类型键包内重复 ｜ key=" + row.Type_Key);
                    }
                }
                parsed.Add(row);
            }
            for (int i = 0; i < param_cells.Count; i = i + 1)
            {
                int type_slot = param_slots[i][0];
                if (type_slot > parsed.Count)
                {
                    return Fail(path, 0, "参数行指向不存在的类型下标 ｜ type=" + type_slot.ToString());
                }
                Type_Row owner = parsed[type_slot - 1];
                string param_key = param_cells[i][0];
                if (Is_Name_Legal(param_key) == false)
                {
                    return Fail(path, 0, "参数键非法 ｜ key=" + param_key);
                }
                if (owner.Param_Index.ContainsKey(param_key) == true)
                {
                    return Fail(path, 0, "参数键包内重复 ｜ type=" + owner.Type_Key + " ｜ key=" + param_key);
                }
                Param_Row param = new Param_Row();
                param.Key = param_key;
                if (Parse_Value(param_cells[i][1], param_cells[i][2], param) == false)
                {
                    return Fail(path, 0, "参数值非法 ｜ type=" + owner.Type_Key + " ｜ key=" + param_key + " ｜ kind=" + param_cells[i][1] + " ｜ value=" + param_cells[i][2]);
                }
                owner.Param_Index.Add(param_key, owner.Params.Count);
                owner.Params.Add(param);
            }
            return true;
        }

        /// <summary>
        /// 把一个参数行按类型字符解析进参数行对象。
        /// </summary>
        /// <param name="kind">类型字符。</param>
        /// <param name="value">原始值文本。</param>
        /// <param name="row">目标参数行。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Parse_Value(string kind, string value, Param_Row row)
        {
            if (kind.Length != 1)
            {
                return false;
            }
            char kind_char = kind[0];
            if (kind_char == 'i' || kind_char == 'l')
            {
                long parsed;
                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) == false)
                {
                    return false;
                }
                row.Kind = kind_char;
                row.Long_Value = parsed;
                return true;
            }
            if (kind_char == 'b')
            {
                if (string.Equals(value, "true", StringComparison.Ordinal) == true)
                {
                    row.Kind = kind_char;
                    row.Bool_Value = true;
                    return true;
                }
                if (string.Equals(value, "false", StringComparison.Ordinal) == true)
                {
                    row.Kind = kind_char;
                    row.Bool_Value = false;
                    return true;
                }
                return false;
            }
            if (kind_char == 's')
            {
                row.Kind = kind_char;
                row.Str_Value = value;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 合并一个已解析类型——同键类型保留下标、同键参数保留位置，只覆盖值。
        /// </summary>
        /// <param name="incoming">待合并类型。</param>
        /// <param name="path">文件路径（出声用）。</param>
        private void Merge(Type_Row incoming, string path)
        {
            int existing;
            Type_Row target;
            if (_type_index.TryGetValue(incoming.Type_Key, out existing) == true)
            {
                target = _types[existing - 1];
                Report(Log_Levels.Log_Level_Warn, "数据集覆盖 ｜ type=" + incoming.Type_Key + " ｜ path=" + path);
            }
            else
            {
                target = new Type_Row();
                target.Type_Key = incoming.Type_Key;
                _types.Add(target);
                _type_index.Add(target.Type_Key, _types.Count);
                existing = _types.Count;
            }
            target.Unit_Key = incoming.Unit_Key;
            target.Category = incoming.Category;
            for (int i = 0; i < incoming.Params.Count; i = i + 1)
            {
                Param_Row source = incoming.Params[i];
                int slot;
                if (target.Param_Index.TryGetValue(source.Key, out slot) == true)
                {
                    Param_Row old = target.Params[slot];
                    old.Kind = source.Kind;
                    old.Long_Value = source.Long_Value;
                    old.Bool_Value = source.Bool_Value;
                    old.Str_Value = source.Str_Value;
                }
                else
                {
                    target.Param_Index.Add(source.Key, target.Params.Count);
                    target.Params.Add(source);
                }
            }
        }

        /// <summary>
        /// 把一份文件正文累积进指纹——按加载顺序，不依赖解析结果。
        /// </summary>
        /// <param name="text">文件正文。</param>
        private void Accumulate_Hash(string text)
        {
            for (int i = 0; i < text.Length; i = i + 1)
            {
                _hash = _hash ^ (byte)(text[i] & 0xFF);
                _hash = _hash * 1099511628211UL;
            }
        }

        /// <summary>
        /// 取类型的内部行——越界出声。
        /// </summary>
        /// <param name="type_index">类型下标（1 起）。</param>
        /// <param name="from">调用方名（出声用）。</param>
        /// <returns>类型行；越界为 null。</returns>
        private Type_Row? Require_Type(int type_index, string from)
        {
            if (type_index <= 0 || type_index > _types.Count)
            {
                Report(Log_Levels.Log_Level_Err, "数据集取值失败 ｜ 类型下标越界 ｜ from=" + from + " ｜ type=" + type_index.ToString() + " ｜ count=" + _types.Count.ToString());
                return null;
            }
            _last_error = string.Empty;
            return _types[type_index - 1];
        }

        /// <summary>
        /// 取参数的内部行——越界出声。
        /// </summary>
        /// <param name="type_index">类型下标（1 起）。</param>
        /// <param name="param_index">参数下标（1 起）。</param>
        /// <param name="from">调用方名（出声用）。</param>
        /// <returns>参数行；越界为 null。</returns>
        private Param_Row? Require_Param(int type_index, int param_index, string from)
        {
            Type_Row? row = Require_Type(type_index, from);
            if (row == null)
            {
                return null;
            }
            if (param_index <= 0 || param_index > row.Params.Count)
            {
                Report(Log_Levels.Log_Level_Err, "数据集取值失败 ｜ 参数下标越界 ｜ from=" + from + " ｜ type=" + type_index.ToString() + " ｜ param=" + param_index.ToString() + " ｜ count=" + row.Params.Count.ToString());
                return null;
            }
            _last_error = string.Empty;
            return row.Params[param_index - 1];
        }

        /// <summary>
        /// 名字合法性——非空、无点分、无空白。
        /// </summary>
        /// <param name="name">名字。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Name_Legal(string name)
        {
            if (string.IsNullOrEmpty(name) == true)
            {
                return false;
            }
            for (int i = 0; i < name.Length; i = i + 1)
            {
                char c = name[i];
                if (c == '.' || char.IsWhiteSpace(c) == true)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 类别合法性——四类之一。
        /// </summary>
        /// <param name="category">类别文本。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Category_Legal(string category)
        {
            if (string.Equals(category, "Cats", StringComparison.Ordinal) == true)
            {
                return true;
            }
            if (string.Equals(category, "Dogs", StringComparison.Ordinal) == true)
            {
                return true;
            }
            if (string.Equals(category, "State", StringComparison.Ordinal) == true)
            {
                return true;
            }
            if (string.Equals(category, "Modal", StringComparison.Ordinal) == true)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 报告一次解析失败。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="line">行号（0 表示与行无关）。</param>
        /// <param name="reason">失败原因。</param>
        /// <returns>恒 false——供调用方直接返回。</returns>
        private bool Fail(string path, int line, string reason)
        {
            string where = "path=" + path;
            if (line > 0)
            {
                where = where + " ｜ line=" + line.ToString();
            }
            Report(Log_Levels.Log_Level_Err, "数据集加载失败 ｜ " + reason + " ｜ " + where);
            return false;
        }
    }
}
