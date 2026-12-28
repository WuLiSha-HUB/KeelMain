using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Keel_Main
{
    /// <summary>
    /// 实体数据集实现——`Kind:Entity_Set` 文件的解析结果（静态层，装配期装载、不进快照）。
    /// 三段结构：`#Assets`（跨类共享资产）· `#Types`（七类同表）· `#Params`（每行一个参数）。
    /// 🔴 解析严格：`docs/entity-set.md` §八 十三条校验中除「deco 实例类型号存在」（跨文件，由消费者做）
    /// 外全部在此执行，任一失败整包拒绝并出声。
    /// </summary>
    public sealed class KRT_Entity_Set : I_Entity_Set
    {
        /// <summary>
        /// 参数类型字符：long。
        /// </summary>
        private const int Param_Kind_Long = 0;

        /// <summary>
        /// 参数类型字符：int。
        /// </summary>
        private const int Param_Kind_Int = 1;

        /// <summary>
        /// 参数类型字符：bool。
        /// </summary>
        private const int Param_Kind_Bool = 2;

        /// <summary>
        /// 参数类型字符：string。
        /// </summary>
        private const int Param_Kind_Str = 3;

        /// <summary>
        /// 资产行——跨类共享的资产登记。
        /// </summary>
        private sealed class Asset_Row
        {
            /// <summary>资产号。</summary>
            public int Asset_Id;

            /// <summary>资产键——全局唯一。</summary>
            public string Asset_Key = string.Empty;

            /// <summary>资源路径——空串表示无资产（走占位几何）。</summary>
            public string Asset_Path = string.Empty;
        }

        /// <summary>
        /// 参数行——一条 `#Params` 条目。
        /// </summary>
        private sealed class Param_Row
        {
            /// <summary>参数键。</summary>
            public string Key = string.Empty;

            /// <summary>类型字符。</summary>
            public int Kind;

            /// <summary>long 值。</summary>
            public long Long_Value;

            /// <summary>bool 值。</summary>
            public bool Bool_Value;

            /// <summary>string 值。</summary>
            public string Str_Value = string.Empty;
        }

        /// <summary>
        /// 类型行——一条 `#Types` 条目及其参数。
        /// </summary>
        private sealed class Type_Row
        {
            /// <summary>类型号。</summary>
            public int Type_Id;

            /// <summary>类型键。</summary>
            public string Type_Key = string.Empty;

            /// <summary>类别。</summary>
            public Entity_Category Category;

            /// <summary>资产号（0 = 无资产）。</summary>
            public int Asset_Id;

            /// <summary>参数表——文件顺序。</summary>
            public List<Param_Row> Params = new List<Param_Row>();
        }

        /// <summary>
        /// 资产表——下标即列表序号，按资产号查。
        /// </summary>
        private readonly List<Asset_Row> _assets;

        /// <summary>
        /// 类型表——下标即列表序号，按类型号查。
        /// </summary>
        private readonly List<Type_Row> _types;

        /// <summary>
        /// 下一个可用类型号（水位）。
        /// </summary>
        private readonly int _next_type_id;

        /// <summary>
        /// 文件指纹（FNV-1a 64 十六进制）。
        /// </summary>
        private readonly string _hash;

        /// <summary>
        /// 最近一次失败原因。
        /// </summary>
        private string _last_error;

        /// <summary>
        /// 出声出口——延迟绑定。
        /// </summary>
        private I_Log? _log;

        /// <summary>
        /// FNV-1a 64 初始值。
        /// </summary>
        private const ulong Hash_Offset = 14695981039346656037UL;

        /// <summary>
        /// FNV-1a 64 乘子。
        /// </summary>
        private const ulong Hash_Prime = 1099511628211UL;

        /// <summary>
        /// 构造一份已解析的数据集——只允许 <see cref="Load"/> 走通校验后调用。
        /// </summary>
        /// <param name="assets">资产表。</param>
        /// <param name="types">类型表。</param>
        /// <param name="next_type_id">类型号水位。</param>
        /// <param name="hash">指纹。</param>
        private KRT_Entity_Set(List<Asset_Row> assets, List<Type_Row> types, int next_type_id, string hash)
        {
            _assets = assets;
            _types = types;
            _next_type_id = next_type_id;
            _hash = hash;
            _last_error = string.Empty;
            _log = null;
        }

        /// <summary>
        /// 建立空数据集——未装载时的占位（类型数为 0）。
        /// </summary>
        /// <returns>空数据集。</returns>
        public static KRT_Entity_Set Create_Empty()
        {
            return new KRT_Entity_Set(new List<Asset_Row>(), new List<Type_Row>(), 1, "0");
        }

        /// <summary>
        /// 解析一份实体数据集——全量校验通过才返回实例。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <param name="path">文件路径（仅用于出声）。</param>
        /// <param name="log">日志出口；可为 null。</param>
        /// <param name="error">失败原因（成功时为空串）。</param>
        /// <returns>数据集；失败返回 null。</returns>
        public static KRT_Entity_Set? Load(byte[] data, string path, I_Log? log, out string error)
        {
            KRT_Entity_Set probe = new KRT_Entity_Set(new List<Asset_Row>(), new List<Type_Row>(), 1, "0");
            probe._log = log;
            KRT_Entity_Set? result = probe.Parse(data, path);
            error = probe._last_error;
            return result;
        }

        /// <summary>
        /// 绑定日志出口——会话建立后由运行环境注入。
        /// </summary>
        /// <param name="log">日志出口。</param>
        public void Bind_Log(I_Log log)
        {
            _log = log;
        }

        /// <summary>
        /// 类型数。
        /// </summary>
        public int Type_Count
        {
            get
            {
                return _types.Count;
            }
        }

        /// <summary>
        /// 资产数。
        /// </summary>
        public int Asset_Count
        {
            get
            {
                return _assets.Count;
            }
        }

        /// <summary>
        /// 下一个可用类型号。
        /// </summary>
        public int Next_Type_Id
        {
            get
            {
                return _next_type_id;
            }
        }

        /// <summary>
        /// 指纹。
        /// </summary>
        public string Hash
        {
            get
            {
                return _hash;
            }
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
        /// 按类型键取类型号——未命中返回 0。
        /// </summary>
        /// <param name="type_key">类型键。</param>
        /// <returns>类型号；未命中为 0。</returns>
        public int Find_Type(string type_key)
        {
            if (string.IsNullOrEmpty(type_key) == true)
            {
                return 0;
            }
            for (int i = 0; i < _types.Count; i = i + 1)
            {
                if (string.Equals(_types[i].Type_Key, type_key, StringComparison.Ordinal) == true)
                {
                    return _types[i].Type_Id;
                }
            }
            return 0;
        }

        /// <summary>
        /// 取类型键。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类型键；编号无效返回空串。</returns>
        public string Get_Type_Key(int type_id)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Type_Key;
        }

        /// <summary>
        /// 取类别。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类别；编号无效返回 Deco。</returns>
        public Entity_Category Get_Category(int type_id)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                return Entity_Category.Deco;
            }
            return row.Category;
        }

        /// <summary>
        /// 取资产号。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>资产号（0 = 无资产）。</returns>
        public int Get_Asset_Id(int type_id)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                return 0;
            }
            return row.Asset_Id;
        }
        /// <summary>
        /// 按序号取资产号——供 `dump` 遍历资产表（资产号不保证连续）。
        /// </summary>
        /// <param name="index">资产序号（0 起，文件顺序）。</param>
        /// <returns>资产号；越界返回 0。</returns>
        public int Get_Asset_Id_At(int index)
        {
            if (index < 0 || index >= _assets.Count)
            {
                return 0;
            }
            return _assets[index].Asset_Id;
        }

        /// <summary>
        /// 取资产键。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资产键；编号无效返回空串。</returns>
        public string Get_Asset_Key(int asset_id)
        {
            Asset_Row? row = Find_Asset_Row(asset_id);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Asset_Key;
        }

        /// <summary>
        /// 取资产资源路径。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资源路径；编号无效返回空串。</returns>
        public string Get_Asset_Path(int asset_id)
        {
            Asset_Row? row = Find_Asset_Row(asset_id);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Asset_Path;
        }

        /// <summary>
        /// 取参数个数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>参数个数；编号无效返回 0。</returns>
        public int Get_Param_Count(int type_id)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                return 0;
            }
            return row.Params.Count;
        }

        /// <summary>
        /// 按序号取参数键。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="index">参数序号（0 起）。</param>
        /// <returns>参数键；越界返回空串。</returns>
        public string Get_Param_Key(int type_id, int index)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null || index < 0 || index >= row.Params.Count)
            {
                return string.Empty;
            }
            return row.Params[index].Key;
        }
        /// <summary>
        /// 按序号取参数类型字符——供 `list` / `dump` 选择取值入口。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="index">参数序号（0 起，文件顺序）。</param>
        /// <returns>类型字符（`l` / `i` / `b` / `s`）；越界返回空串。</returns>
        public string Get_Param_Kind(int type_id, int index)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null || index < 0 || index >= row.Params.Count)
            {
                return string.Empty;
            }
            return Kind_Text(row.Params[index].Kind);
        }
        /// <summary>
        /// 类型字符常量的文本形态。
        /// </summary>
        /// <param name="kind">类型字符常量。</param>
        /// <returns>单字符文本；未知为空串。</returns>
        private static string Kind_Text(int kind)
        {
            if (kind == Param_Kind_Long)
            {
                return "l";
            }
            if (kind == Param_Kind_Int)
            {
                return "i";
            }
            if (kind == Param_Kind_Bool)
            {
                return "b";
            }
            if (kind == Param_Kind_Str)
            {
                return "s";
            }
            return string.Empty;
        }

        /// <summary>
        /// 参数是否存在。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>存在返回 true。</returns>
        public bool Has_Param(int type_id, string param_key)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                return false;
            }
            return Find_Param_Row(row, param_key) != null;
        }

        /// <summary>
        /// 取 long 参数——未命中或类型字符不符时返回 0 并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        public long Get_Long(int type_id, string param_key)
        {
            Param_Row? row = Find_Param(type_id, param_key, Param_Kind_Long);
            if (row == null)
            {
                return 0;
            }
            return row.Long_Value;
        }

        /// <summary>
        /// 取 int 参数——未命中或类型字符不符时返回 0 并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        public int Get_Int(int type_id, string param_key)
        {
            Param_Row? row = Find_Param(type_id, param_key, Param_Kind_Int);
            if (row == null)
            {
                return 0;
            }
            return (int)row.Long_Value;
        }

        /// <summary>
        /// 取 bool 参数——未命中或类型字符不符时返回 false 并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        public bool Get_Bool(int type_id, string param_key)
        {
            Param_Row? row = Find_Param(type_id, param_key, Param_Kind_Bool);
            if (row == null)
            {
                return false;
            }
            return row.Bool_Value;
        }

        /// <summary>
        /// 取 string 参数——未命中或类型字符不符时返回空串并出声。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>值。</returns>
        public string Get_Str(int type_id, string param_key)
        {
            Param_Row? row = Find_Param(type_id, param_key, Param_Kind_Str);
            if (row == null)
            {
                return string.Empty;
            }
            return row.Str_Value;
        }

        /// <summary>
        /// 按类型号找行——未命中返回 null。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类型行。</returns>
        private Type_Row? Find_Type_Row(int type_id)
        {
            for (int i = 0; i < _types.Count; i = i + 1)
            {
                if (_types[i].Type_Id == type_id)
                {
                    return _types[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 按资产号找行——未命中返回 null。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资产行。</returns>
        private Asset_Row? Find_Asset_Row(int asset_id)
        {
            for (int i = 0; i < _assets.Count; i = i + 1)
            {
                if (_assets[i].Asset_Id == asset_id)
                {
                    return _assets[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 按参数键找行——未命中返回 null。
        /// </summary>
        /// <param name="row">类型行。</param>
        /// <param name="param_key">参数键。</param>
        /// <returns>参数行。</returns>
        private static Param_Row? Find_Param_Row(Type_Row row, string param_key)
        {
            for (int i = 0; i < row.Params.Count; i = i + 1)
            {
                if (string.Equals(row.Params[i].Key, param_key, StringComparison.Ordinal) == true)
                {
                    return row.Params[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 取指定类型字符的参数——类型字符不符或未命中即出声并返回 null。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="param_key">参数键。</param>
        /// <param name="expected_kind">期望的类型字符。</param>
        /// <returns>参数行；失败为 null。</returns>
        private Param_Row? Find_Param(int type_id, string param_key, int expected_kind)
        {
            Type_Row? row = Find_Type_Row(type_id);
            if (row == null)
            {
                Report(Log_Levels.Log_Level_Warn, "实体数据集查询 ｜ 类型号未登记 ｜ type_id=" + type_id + " ｜ param=" + param_key);
                return null;
            }
            Param_Row? param = Find_Param_Row(row, param_key);
            if (param == null)
            {
                Report(Log_Levels.Log_Level_Warn, "实体数据集查询 ｜ 参数不存在 ｜ type=" + row.Type_Key + " ｜ param=" + param_key);
                return null;
            }
            if (param.Kind != expected_kind)
            {
                Report(Log_Levels.Log_Level_Warn, "实体数据集查询 ｜ 参数类型字符不符 ｜ type=" + row.Type_Key + " ｜ param=" + param_key);
                return null;
            }
            return param;
        }

        /// <summary>
        /// 统一出声——有日志出口即写日志，同时记入 `Last_Error`。
        /// </summary>
        /// <param name="level">日志级别。</param>
        /// <param name="message">内容。</param>
        private void Report(int level, string message)
        {
            _last_error = message;
            if (_log != null)
            {
                _log.Log_Write(level, "KRT_Entity_Set", message);
            }
        }

        /// <summary>
        /// 解析实现——任一校验失败即返回 null。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>数据集；失败为 null。</returns>
        private KRT_Entity_Set? Parse(byte[] data, string path)
        {
            string text;
            try
            {
                text = Encoding.UTF8.GetString(data);
            }
            catch (Exception ex)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 解码异常 ｜ path=" + path + " ｜ " + ex.Message);
                return null;
            }
            List<Asset_Row> assets = new List<Asset_Row>();
            List<Type_Row> types = new List<Type_Row>();
            string protocol = string.Empty;
            string kind = string.Empty;
            int next_type_id = 0;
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
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 行无键值分隔 ｜ path=" + path + " ｜ line=" + (i + 1));
                    return null;
                }
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                    }
                    if (string.Equals(key, Format_Keys.Kind_Key, StringComparison.Ordinal) == true)
                    {
                        kind = value;
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Entity_Set, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Next_Type_Id_Key, StringComparison.Ordinal) == true)
                    {
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out next_type_id) == false)
                        {
                            Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ Next_Type_Id 不可解析 ｜ path=" + path + " ｜ line=" + (i + 1));
                            return null;
                        }
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Assets, StringComparison.Ordinal) == true)
                {
                    Asset_Row? asset = Parse_Asset_Line(line, i, path);
                    if (asset == null)
                    {
                        return null;
                    }
                    assets.Add(asset);
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Types, StringComparison.Ordinal) == true)
                {
                    Type_Row? type = Parse_Type_Line(line, i, path);
                    if (type == null)
                    {
                        return null;
                    }
                    types.Add(type);
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Params, StringComparison.Ordinal) == true)
                {
                    if (Apply_Param_Line(line, i, types, path) == false)
                    {
                        return null;
                    }
                    continue;
                }
            }
            if (string.Equals(kind, Format_Keys.Kind_Entity_Set, StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 载体种类不符 ｜ path=" + path + " ｜ kind=" + kind);
                return null;
            }
            string expected_major = KRT_Text.Get_Major(KRT_Text.Protocol_Text);
            string actual_major = KRT_Text.Get_Major(protocol);
            if (string.Equals(expected_major, actual_major, StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 协议不兼容 ｜ path=" + path + " ｜ 期望=" + expected_major + " ｜ 实得=" + actual_major);
                return null;
            }
            if (Validate_Assets(assets, path) == false)
            {
                return null;
            }
            if (Validate_Types(assets, types, next_type_id, path, out next_type_id) == false)
            {
                return null;
            }
            string hash = Compute_Hash(data).ToString("X16", CultureInfo.InvariantCulture);
            KRT_Entity_Set result = new KRT_Entity_Set(assets, types, next_type_id, hash);
            result._log = _log;
            result._last_error = _last_error;
            return result;
        }

        /// <summary>
        /// 解析一条资产行——形态：资产号:资产键|资源路径。
        /// </summary>
        /// <param name="line">行文本。</param>
        /// <param name="line_index">行下标（出声用）。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>资产行；形态不合法为 null。</returns>
        private Asset_Row? Parse_Asset_Line(string line, int line_index, string path)
        {
            int colon = line.IndexOf(Format_Keys.Key_Value_Separator);
            if (colon <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产行缺少资产号 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            int asset_id;
            if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out asset_id) == false || asset_id <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产号不可解析 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            string[] cells = KRT_Text.Split_Values(line.Substring(colon + 1));
            if (cells.Length != 2)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产行应为两段（键|路径）｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            if (Is_Legal_Key(cells[0]) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产键非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + cells[0]);
                return null;
            }
            Asset_Row row = new Asset_Row();
            row.Asset_Id = asset_id;
            row.Asset_Key = cells[0];
            row.Asset_Path = cells[1];
            return row;
        }

        /// <summary>
        /// 解析一条类型行——形态：类型号:类型键|类别|资产号。
        /// </summary>
        /// <param name="line">行文本。</param>
        /// <param name="line_index">行下标（出声用）。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>类型行；形态不合法为 null。</returns>
        private Type_Row? Parse_Type_Line(string line, int line_index, string path)
        {
            int colon = line.IndexOf(Format_Keys.Key_Value_Separator);
            if (colon <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型行缺少类型号 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            int type_id;
            if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out type_id) == false || type_id <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型号不可解析 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            string[] cells = KRT_Text.Split_Values(line.Substring(colon + 1));
            if (cells.Length != 3)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型行应为三段（键|类别|资产号）｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            if (Is_Legal_Key(cells[0]) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型键非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + cells[0]);
                return null;
            }
            Entity_Category category;
            if (Try_Parse_Category(cells[1], out category) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类别非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ category=" + cells[1]);
                return null;
            }
            int asset_id;
            if (int.TryParse(cells[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out asset_id) == false || asset_id < 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产号不可解析 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return null;
            }
            Type_Row row = new Type_Row();
            row.Type_Id = type_id;
            row.Type_Key = cells[0];
            row.Category = category;
            row.Asset_Id = asset_id;
            return row;
        }

        /// <summary>
        /// 应用一条参数行——形态：类型号:参数号|参数键|类型字符|值。
        /// </summary>
        /// <param name="line">行文本。</param>
        /// <param name="line_index">行下标（出声用）。</param>
        /// <param name="types">已解析的类型表。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>成功返回 true。</returns>
        private bool Apply_Param_Line(string line, int line_index, List<Type_Row> types, string path)
        {
            int colon = line.IndexOf(Format_Keys.Key_Value_Separator);
            if (colon <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数行缺少类型号 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return false;
            }
            int type_id;
            if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out type_id) == false || type_id <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数行类型号不可解析 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return false;
            }
            string[] cells = KRT_Text.Split_Values(line.Substring(colon + 1));
            if (cells.Length != 4)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数行应为四段（参数号|键|字符|值）｜ path=" + path + " ｜ line=" + (line_index + 1));
                return false;
            }
            int param_index;
            if (int.TryParse(cells[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out param_index) == false || param_index <= 0)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数号不可解析 ｜ path=" + path + " ｜ line=" + (line_index + 1));
                return false;
            }
            Type_Row? type = null;
            for (int i = 0; i < types.Count; i = i + 1)
            {
                if (types[i].Type_Id == type_id)
                {
                    type = types[i];
                    break;
                }
            }
            if (type == null)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数引用类型不存在 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ type_id=" + type_id);
                return false;
            }
            if (param_index != (type.Params.Count + 1))
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数号必须从 1 连续 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ type=" + type.Type_Key);
                return false;
            }
            string param_key = cells[1];
            if (Is_Legal_Key(param_key) == false)
            {
                Report(Log_Levels.Log_Level_Warn, "实体数据集加载失败 ｜ 参数键非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + param_key);
                return false;
            }
            bool required;
            if (Is_Allowed_Param(type.Category, param_key, out required) == false)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数键不属本类别 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ type=" + type.Type_Key + " ｜ key=" + param_key);
                return false;
            }
            if (Find_Param_Row(type, param_key) != null)
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数键包内重复 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ type=" + type.Type_Key + " ｜ key=" + param_key);
                return false;
            }
            Param_Row param = new Param_Row();
            param.Key = param_key;
            string kind_text = cells[2];
            if (string.Equals(kind_text, "l", StringComparison.Ordinal) == true)
            {
                param.Kind = Param_Kind_Long;
                long long_value;
                if (long.TryParse(cells[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out long_value) == false)
                {
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数值非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + param_key);
                    return false;
                }
                param.Long_Value = long_value;
            }
            else if (string.Equals(kind_text, "i", StringComparison.Ordinal) == true)
            {
                param.Kind = Param_Kind_Int;
                int int_value;
                if (int.TryParse(cells[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int_value) == false)
                {
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数值非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + param_key);
                    return false;
                }
                param.Long_Value = int_value;
            }
            else if (string.Equals(kind_text, "b", StringComparison.Ordinal) == true)
            {
                param.Kind = Param_Kind_Bool;
                if (string.Equals(cells[3], "true", StringComparison.Ordinal) == true)
                {
                    param.Bool_Value = true;
                }
                else if (string.Equals(cells[3], "false", StringComparison.Ordinal) == true)
                {
                    param.Bool_Value = false;
                }
                else
                {
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数值非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ key=" + param_key);
                    return false;
                }
            }
            else if (string.Equals(kind_text, "s", StringComparison.Ordinal) == true)
            {
                param.Kind = Param_Kind_Str;
                param.Str_Value = cells[3];
                if (string.Equals(param_key, "pass_level", StringComparison.Ordinal) == true)
                {
                    if (string.Equals(cells[3], "walk", StringComparison.Ordinal) == false && string.Equals(cells[3], "fly", StringComparison.Ordinal) == false)
                    {
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 通行能力取值非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ type=" + type.Type_Key + " ｜ value=" + cells[3]);
                        return false;
                    }
                }
            }
            else
            {
                Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 参数类型字符非法 ｜ path=" + path + " ｜ line=" + (line_index + 1) + " ｜ kind=" + kind_text);
                return false;
            }
            type.Params.Add(param);
            return true;
        }

        /// <summary>
        /// 校验资产表——编号唯一、键唯一。
        /// </summary>
        /// <param name="assets">资产表。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>通过返回 true。</returns>
        private bool Validate_Assets(List<Asset_Row> assets, string path)
        {
            for (int i = 0; i < assets.Count; i = i + 1)
            {
                for (int k = i + 1; k < assets.Count; k = k + 1)
                {
                    if (assets[i].Asset_Id == assets[k].Asset_Id)
                    {
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产号重复 ｜ path=" + path + " ｜ id=" + assets[i].Asset_Id);
                        return false;
                    }
                    if (string.Equals(assets[i].Asset_Key, assets[k].Asset_Key, StringComparison.Ordinal) == true)
                    {
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产键重复 ｜ path=" + path + " ｜ key=" + assets[i].Asset_Key);
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>
        /// 校验类型表——编号唯一且小于水位、键唯一、资产号已登记、必填参数齐备、引用型参数类别匹配。
        /// 水位缺失时取现存最大号 + 1 并出声。
        /// </summary>
        /// <param name="assets">资产表。</param>
        /// <param name="types">类型表。</param>
        /// <param name="next_type_id">文件声明的水位（0 = 缺失）。</param>
        /// <param name="path">文件路径。</param>
        /// <param name="resolved_next">解析后的水位。</param>
        /// <returns>通过返回 true。</returns>
        private bool Validate_Types(List<Asset_Row> assets, List<Type_Row> types, int next_type_id, string path, out int resolved_next)
        {
            int max_type_id = 0;
            for (int i = 0; i < types.Count; i = i + 1)
            {
                if (types[i].Type_Id > max_type_id)
                {
                    max_type_id = types[i].Type_Id;
                }
                for (int k = i + 1; k < types.Count; k = k + 1)
                {
                    if (types[i].Type_Id == types[k].Type_Id)
                    {
                        resolved_next = next_type_id;
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型号重复 ｜ path=" + path + " ｜ id=" + types[i].Type_Id);
                        return false;
                    }
                    if (string.Equals(types[i].Type_Key, types[k].Type_Key, StringComparison.Ordinal) == true)
                    {
                        resolved_next = next_type_id;
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型键包内重复 ｜ path=" + path + " ｜ key=" + types[i].Type_Key);
                        return false;
                    }
                }
                if (types[i].Asset_Id != 0 && Find_Asset_Row_Static(assets, types[i].Asset_Id) == null)
                {
                    resolved_next = next_type_id;
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 资产号未登记 ｜ path=" + path + " ｜ type=" + types[i].Type_Key + " ｜ asset=" + types[i].Asset_Id);
                    return false;
                }
            }
            if (next_type_id <= 0)
            {
                resolved_next = max_type_id + 1;
                Report(Log_Levels.Log_Level_Warn, "实体数据集 ｜ Next_Type_Id 缺失，按最大号 + 1 推定 ｜ path=" + path + " ｜ next=" + resolved_next);
            }
            else
            {
                resolved_next = next_type_id;
            }
            for (int i = 0; i < types.Count; i = i + 1)
            {
                if (types[i].Type_Id >= resolved_next)
                {
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 类型号超出水位 ｜ path=" + path + " ｜ id=" + types[i].Type_Id + " ｜ next=" + resolved_next);
                    return false;
                }
                if (Validate_Required_Params(types[i], path) == false)
                {
                    return false;
                }
                if (Validate_Reference_Params(types, types[i], path) == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 校验必填参数齐备。
        /// </summary>
        /// <param name="type">类型行。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>通过返回 true。</returns>
        private bool Validate_Required_Params(Type_Row type, string path)
        {
            string[] required = Get_Required_Params(type.Category);
            for (int i = 0; i < required.Length; i = i + 1)
            {
                if (Find_Param_Row(type, required[i]) == null)
                {
                    Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 缺必填参数 ｜ path=" + path + " ｜ type=" + type.Type_Key + " ｜ key=" + required[i]);
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 校验引用型参数——`grant_buff` 必须指向 buff 类型，`grant_skill` 必须指向 skill 类型。
        /// </summary>
        /// <param name="types">类型表。</param>
        /// <param name="type">类型行。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>通过返回 true。</returns>
        private bool Validate_Reference_Params(List<Type_Row> types, Type_Row type, string path)
        {
            Param_Row? buff = Find_Param_Row(type, "grant_buff");
            if (buff != null)
            {
                if (Check_Reference(types, type, buff, Entity_Category.Buff, path) == false)
                {
                    return false;
                }
            }
            Param_Row? skill = Find_Param_Row(type, "grant_skill");
            if (skill != null)
            {
                if (Check_Reference(types, type, skill, Entity_Category.Skill, path) == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 校验一条引用型参数的目标类型存在且类别匹配。
        /// </summary>
        /// <param name="types">类型表。</param>
        /// <param name="type">持有该参数的类型。</param>
        /// <param name="param">参数行（值为目标类型号）。</param>
        /// <param name="expected">期望的目标类别。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>通过返回 true。</returns>
        private bool Check_Reference(List<Type_Row> types, Type_Row type, Param_Row param, Entity_Category expected, string path)
        {
            int target_id = (int)param.Long_Value;
            if (target_id == 0)
            {
                return true;
            }
            for (int i = 0; i < types.Count; i = i + 1)
            {
                if (types[i].Type_Id == target_id)
                {
                    if (types[i].Category != expected)
                    {
                        Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 引用类别不符 ｜ path=" + path + " ｜ type=" + type.Type_Key + " ｜ param=" + param.Key + " ｜ target=" + types[i].Type_Key);
                        return false;
                    }
                    return true;
                }
            }
            Report(Log_Levels.Log_Level_Err, "实体数据集加载失败 ｜ 引用类型不存在 ｜ path=" + path + " ｜ type=" + type.Type_Key + " ｜ param=" + param.Key + " ｜ target_id=" + target_id);
            return false;
        }

        /// <summary>
        /// 按资产号找行（静态版，供校验期使用）。
        /// </summary>
        /// <param name="assets">资产表。</param>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资产行；未命中为 null。</returns>
        private static Asset_Row? Find_Asset_Row_Static(List<Asset_Row> assets, int asset_id)
        {
            for (int i = 0; i < assets.Count; i = i + 1)
            {
                if (assets[i].Asset_Id == asset_id)
                {
                    return assets[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 取类别必填参数表。
        /// </summary>
        /// <param name="category">类别。</param>
        /// <returns>必填参数键数组。</returns>
        private static string[] Get_Required_Params(Entity_Category category)
        {
            switch (category)
            {
                case Entity_Category.Deco:
                    return new string[] { "radius", "height", "pick_shape", "pick_radius", "pick_height", "pass_level" };
                case Entity_Category.Breakable:
                    return new string[] { "radius", "height", "hp_max", "block", "pick_shape", "pick_radius", "pick_height", "pass_level" };
                case Entity_Category.Pawn:
                    return new string[] { "radius", "height", "hp_max", "move_speed", "slot_count", "pick_shape", "pick_radius", "pick_height", "pass_level" };
                case Entity_Category.Projectile:
                    return new string[] { "radius", "height", "speed", "life_ms" };
                case Entity_Category.Item:
                    return new string[] { "radius", "height", "pick_shape", "pick_radius", "pick_height", "pass_level" };
                case Entity_Category.Skill:
                    return new string[] { "cd_ms", "cast_ms", "range" };
                case Entity_Category.Buff:
                    return new string[] { "mod_target", "mod_op", "duration_ms", "stack_max", "dispellable" };
                default:
                    return new string[0];
            }
        }

        /// <summary>
        /// 判断参数键是否属该类别（并返回是否必填）。
        /// </summary>
        /// <param name="category">类别。</param>
        /// <param name="key">参数键。</param>
        /// <param name="required">是否必填。</param>
        /// <returns>允许返回 true。</returns>
        private static bool Is_Allowed_Param(Entity_Category category, string key, out bool required)
        {
            required = false;
            string[] required_keys = Get_Required_Params(category);
            for (int i = 0; i < required_keys.Length; i = i + 1)
            {
                if (string.Equals(required_keys[i], key, StringComparison.Ordinal) == true)
                {
                    required = true;
                    return true;
                }
            }
            if (string.Equals(key, "tint", StringComparison.Ordinal) == true)
            {
                return category == Entity_Category.Deco;
            }
            if (string.Equals(key, "grant_buff", StringComparison.Ordinal) == true)
            {
                return category == Entity_Category.Item;
            }
            if (string.Equals(key, "grant_skill", StringComparison.Ordinal) == true)
            {
                return category == Entity_Category.Item;
            }
            if (string.Equals(key, "default_value", StringComparison.Ordinal) == true)
            {
                return category == Entity_Category.Buff;
            }
            return false;
        }

        /// <summary>
        /// 解析类别键。
        /// </summary>
        /// <param name="text">类别键文本。</param>
        /// <param name="category">输出类别。</param>
        /// <returns>识别成功返回 true。</returns>
        private static bool Try_Parse_Category(string text, out Entity_Category category)
        {
            category = Entity_Category.Deco;
            if (string.Equals(text, "deco", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Deco;
                return true;
            }
            if (string.Equals(text, "breakable", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Breakable;
                return true;
            }
            if (string.Equals(text, "pawn", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Pawn;
                return true;
            }
            if (string.Equals(text, "projectile", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Projectile;
                return true;
            }
            if (string.Equals(text, "item", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Item;
                return true;
            }
            if (string.Equals(text, "skill", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Skill;
                return true;
            }
            if (string.Equals(text, "buff", StringComparison.Ordinal) == true)
            {
                category = Entity_Category.Buff;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 键合法性——非空、无点分、无空白、无保留字符。
        /// </summary>
        /// <param name="key">键文本。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Legal_Key(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return false;
            }
            for (int i = 0; i < key.Length; i = i + 1)
            {
                char c = key[i];
                if (c == '.' || char.IsWhiteSpace(c) == true)
                {
                    return false;
                }
                if (c == Format_Keys.Key_Value_Separator || c == Format_Keys.Value_Separator)
                {
                    return false;
                }
                if (c == Format_Keys.Title_Mark || c == '<' || c == '>')
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 计算文件指纹——FNV-1a 64。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>指纹。</returns>
        private static ulong Compute_Hash(byte[] data)
        {
            ulong hash = Hash_Offset;
            for (int i = 0; i < data.Length; i = i + 1)
            {
                hash = hash ^ data[i];
                hash = hash * Hash_Prime;
            }
            return hash;
        }
    }
}
