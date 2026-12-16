using System;
using System.Collections.Generic;
using System.Globalization;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 编辑期数据模型——从只读装载面拷入的一份可写副本（CLI 与 GUI 共用，零 Godot）。
    /// 设计正文 → `docs/editor.md` §十三；本类只承载内存态，落盘归 `ED_Set_Writer` / `ED_Deco_Writer`。
    /// 🔴 不构造内核实例（不得出现 `K_Core` / `Open_Session` / `Create_*`，门禁由 `cli check` 扫描）。
    /// </summary>
    public sealed class ED_Edit_Model
    {
        /// <summary>
        /// 类型行——`#Types` 段的一行加上它的参数表。
        /// </summary>
        public sealed class Type_Row
        {
            /// <summary>
            /// 类型号——唯一 · 单调递增 · 删除不复用。
            /// </summary>
            public int Type_Id { get; set; }

            /// <summary>
            /// 类型键——下划线分段，包内唯一。
            /// </summary>
            public string Type_Key { get; set; } = string.Empty;

            /// <summary>
            /// 类别——七类之一；编辑期不可改（改类别 = 删 + 增）。
            /// </summary>
            public Entity_Category Category { get; set; }

            /// <summary>
            /// 资产号——`0` = 无资产。
            /// </summary>
            public int Asset_Id { get; set; }

            /// <summary>
            /// 参数列表——**列表顺序即参数号**（从 1 连续，删除后自然补齐）。
            /// </summary>
            public List<Param_Row> Params { get; } = new List<Param_Row>();
        }

        /// <summary>
        /// 参数行——`#Params` 段的一行；值按原文本存，与落盘同构，读写不各存一份。
        /// </summary>
        public sealed class Param_Row
        {
            /// <summary>
            /// 参数键——须属本类别允许集（齐备性由保存前全量校验兜）。
            /// </summary>
            public string Key { get; set; } = string.Empty;

            /// <summary>
            /// 类型字符——`l` / `i` / `b` / `s`。
            /// </summary>
            public string Kind { get; set; } = string.Empty;

            /// <summary>
            /// 值的文本形态——写入时已按类型字符校验过可解析。
            /// </summary>
            public string Value_Text { get; set; } = string.Empty;
        }

        /// <summary>
        /// 资产行——`#Assets` 段的一行；跨类共享，唯一真相。
        /// </summary>
        public sealed class Asset_Row
        {
            /// <summary>
            /// 资产号——取现存最大 + 1，删除不复用。
            /// </summary>
            public int Asset_Id { get; set; }

            /// <summary>
            /// 资产键——下划线分段，全局唯一。
            /// </summary>
            public string Asset_Key { get; set; } = string.Empty;

            /// <summary>
            /// 资源路径——`res://` 形态；空串 = 无资产（走占位几何）。
            /// </summary>
            public string Asset_Path { get; set; } = string.Empty;
        }

        /// <summary>
        /// 实例行——`deco_base.bin` 一条 18 B 实例的可写形态；列表顺序即绘制顺序。
        /// </summary>
        public sealed class Instance_Row
        {
            /// <summary>
            /// 类型号——指向类别为 `deco` 的类型。
            /// </summary>
            public int Type_Id { get; set; }

            /// <summary>
            /// 平面 X（千分位定点）。
            /// </summary>
            public int X { get; set; }

            /// <summary>
            /// 平面 Y（千分位定点）。
            /// </summary>
            public int Y { get; set; }

            /// <summary>
            /// 高度 Z（千分位定点）——编辑器期已吸附地面。
            /// </summary>
            public int Z { get; set; }

            /// <summary>
            /// 朝向（千分位定点弧度）。
            /// </summary>
            public int Yaw { get; set; }

            /// <summary>
            /// 缩放（千分位定点，`1000` = 原尺寸）。
            /// </summary>
            public int Scale { get; set; }
        }

        /// <summary>
        /// 类型表——按类型号升序存放。
        /// </summary>
        private readonly List<Type_Row> _types;

        /// <summary>
        /// 资产表——按资产号升序存放。
        /// </summary>
        private readonly List<Asset_Row> _assets;

        /// <summary>
        /// 实例表——按文件顺序存放（即绘制顺序）。
        /// </summary>
        private readonly List<Instance_Row> _instances;

        /// <summary>
        /// 下一个可用类型号（水位）——删除不复用。
        /// </summary>
        private int _next_type_id;

        /// <summary>
        /// 下一个可用资产号（水位）——取现存最大 + 1，删除不复用。
        /// </summary>
        private int _next_asset_id;

        /// <summary>
        /// 是否有未保存变更。
        /// </summary>
        private bool _dirty;

        /// <summary>
        /// 最近一次拒绝原因——成功时为空串。
        /// </summary>
        private string _last_error;

        /// <summary>
        /// 建立空模型——只允许 <see cref="From"/> 走通拷贝后对外使用。
        /// </summary>
        private ED_Edit_Model()
        {
            _types = new List<Type_Row>();
            _assets = new List<Asset_Row>();
            _instances = new List<Instance_Row>();
            _next_type_id = 1;
            _next_asset_id = 1;
            _dirty = false;
            _last_error = string.Empty;
        }

        /// <summary>
        /// 从只读装载面拷入可写副本——装载面保持只读，本模型是它的编辑态投影。
        /// </summary>
        /// <param name="set">实体数据集查询面。</param>
        /// <param name="deco">装饰物实例查询面。</param>
        /// <returns>编辑模型。</returns>
        public static ED_Edit_Model From(I_Entity_Set set, I_Deco_Set deco)
        {
            ED_Edit_Model model = new ED_Edit_Model();
            int max_type_id = 0;
            for (int type_id = 1; type_id < set.Next_Type_Id; type_id = type_id + 1)
            {
                string type_key = set.Get_Type_Key(type_id);
                if (type_key.Length == 0)
                {
                    continue;
                }
                Type_Row row = new Type_Row();
                row.Type_Id = type_id;
                row.Type_Key = type_key;
                row.Category = set.Get_Category(type_id);
                row.Asset_Id = set.Get_Asset_Id(type_id);
                int param_count = set.Get_Param_Count(type_id);
                for (int i = 0; i < param_count; i = i + 1)
                {
                    string param_key = set.Get_Param_Key(type_id, i);
                    string param_kind = set.Get_Param_Kind(type_id, i);
                    Param_Row param = new Param_Row();
                    param.Key = param_key;
                    param.Kind = param_kind;
                    param.Value_Text = ED_Type_Lister.Param_Value_Text(set, type_id, param_key, param_kind);
                    row.Params.Add(param);
                }
                model._types.Add(row);
                if (type_id > max_type_id)
                {
                    max_type_id = type_id;
                }
            }
            int max_asset_id = 0;
            for (int i = 0; i < set.Asset_Count; i = i + 1)
            {
                int asset_id = set.Get_Asset_Id_At(i);
                if (asset_id == 0)
                {
                    continue;
                }
                Asset_Row asset = new Asset_Row();
                asset.Asset_Id = asset_id;
                asset.Asset_Key = set.Get_Asset_Key(asset_id);
                asset.Asset_Path = set.Get_Asset_Path(asset_id);
                model._assets.Add(asset);
                if (asset_id > max_asset_id)
                {
                    max_asset_id = asset_id;
                }
            }
            for (int i = 0; i < deco.Count; i = i + 1)
            {
                Deco_Instance? source = deco.Get_Instance(i);
                if (source.HasValue == false)
                {
                    continue;
                }
                Deco_Instance instance = source.Value;
                Instance_Row row = new Instance_Row();
                row.Type_Id = instance.Type_Id;
                row.X = instance.X;
                row.Y = instance.Y;
                row.Z = instance.Z;
                row.Yaw = instance.Yaw;
                row.Scale = instance.Scale;
                model._instances.Add(row);
            }
            model._next_type_id = set.Next_Type_Id;
            if (model._next_type_id <= max_type_id)
            {
                model._next_type_id = max_type_id + 1;
            }
            model._next_asset_id = max_asset_id + 1;
            model._dirty = false;
            return model;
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
        /// 实例数。
        /// </summary>
        public int Instance_Count
        {
            get
            {
                return _instances.Count;
            }
        }

        /// <summary>
        /// 下一个可用类型号（水位）。
        /// </summary>
        public int Next_Type_Id
        {
            get
            {
                return _next_type_id;
            }
        }

        /// <summary>
        /// 下一个可用资产号（水位）。
        /// </summary>
        public int Next_Asset_Id
        {
            get
            {
                return _next_asset_id;
            }
        }

        /// <summary>
        /// 是否有未保存变更。
        /// </summary>
        public bool Dirty
        {
            get
            {
                return _dirty;
            }
        }

        /// <summary>
        /// 最近一次拒绝原因——成功时为空串。
        /// </summary>
        public string Last_Error
        {
            get
            {
                return _last_error;
            }
        }

        /// <summary>
        /// 按序号取类型行——越界返回 null。
        /// </summary>
        /// <param name="index">序号（0 起）。</param>
        /// <returns>类型行；越界为 null。</returns>
        public Type_Row? Get_Type_At(int index)
        {
            if (index < 0 || index >= _types.Count)
            {
                return null;
            }
            return _types[index];
        }

        /// <summary>
        /// 按类型号取类型行——未命中返回 null。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>类型行；未命中为 null。</returns>
        public Type_Row? Get_Type(int type_id)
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
        /// 按序号取资产行——越界返回 null。
        /// </summary>
        /// <param name="index">序号（0 起）。</param>
        /// <returns>资产行；越界为 null。</returns>
        public Asset_Row? Get_Asset_At(int index)
        {
            if (index < 0 || index >= _assets.Count)
            {
                return null;
            }
            return _assets[index];
        }

        /// <summary>
        /// 按资产号取资产行——未命中返回 null。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>资产行；未命中为 null。</returns>
        public Asset_Row? Get_Asset(int asset_id)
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
        /// 按序号取实例行——越界返回 null。
        /// </summary>
        /// <param name="index">序号（0 起）。</param>
        /// <returns>实例行；越界为 null。</returns>
        public Instance_Row? Get_Instance(int index)
        {
            if (index < 0 || index >= _instances.Count)
            {
                return null;
            }
            return _instances[index];
        }

        /// <summary>
        /// 放置一个装饰物实例——追加到末尾（绘制顺序 = 追加顺序）。
        /// </summary>
        /// <param name="type_id">类型号（须为 `deco` 类别）。</param>
        /// <param name="x">平面 X。</param>
        /// <param name="y">平面 Y。</param>
        /// <param name="z">高度 Z——由调用方按落点顶点高度取。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Place_Instance(int type_id, int x, int y, int z)
        {
            Type_Row? type = Get_Type(type_id);
            if (type == null)
            {
                return Reject("放置失败 ｜ 类型号未登记 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            if (type.Category != Entity_Category.Deco)
            {
                return Reject("放置失败 ｜ 类型类别不是 deco ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            Instance_Row row = new Instance_Row();
            row.Type_Id = type_id;
            row.X = x;
            row.Y = y;
            row.Z = z;
            row.Yaw = 0;
            row.Scale = 1000;
            _instances.Add(row);
            return Accept();
        }

        /// <summary>
        /// 移动一个实例——`Z` 由调用方按新格顶点高度重取。
        /// </summary>
        /// <param name="index">实例序号。</param>
        /// <param name="x">新平面 X。</param>
        /// <param name="y">新平面 Y。</param>
        /// <param name="z">新高度 Z。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Move_Instance(int index, int x, int y, int z)
        {
            if (index < 0 || index >= _instances.Count)
            {
                return Reject("移动失败 ｜ 实例序号越界 ｜ index=" + index.ToString(CultureInfo.InvariantCulture));
            }
            _instances[index].X = x;
            _instances[index].Y = y;
            _instances[index].Z = z;
            return Accept();
        }

        /// <summary>
        /// 删除一个实例。
        /// </summary>
        /// <param name="index">实例序号。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Remove_Instance(int index)
        {
            if (index < 0 || index >= _instances.Count)
            {
                return Reject("删除失败 ｜ 实例序号越界 ｜ index=" + index.ToString(CultureInfo.InvariantCulture));
            }
            _instances.RemoveAt(index);
            return Accept();
        }

        /// <summary>
        /// 新增一个类型——类型号从水位取，水位随之后移。
        /// 必填参数齐备性由保存前的全量校验兜（`ED_Checker`），本方法只保证结构安全。
        /// </summary>
        /// <param name="type_key">类型键。</param>
        /// <param name="category">类别。</param>
        /// <param name="asset_id">资产号（`0` = 无资产）。</param>
        /// <param name="type_id">输出——新类型号。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Add_Type(string type_key, Entity_Category category, int asset_id, out int type_id)
        {
            type_id = 0;
            if (Is_Valid_Key(type_key) == false)
            {
                return Reject("新增类型失败 ｜ 类型键非法 ｜ key=" + type_key);
            }
            if (Has_Type_Key(type_key, 0) == true)
            {
                return Reject("新增类型失败 ｜ 类型键重复 ｜ key=" + type_key);
            }
            if (asset_id != 0 && Get_Asset(asset_id) == null)
            {
                return Reject("新增类型失败 ｜ 资产号未登记 ｜ asset_id=" + asset_id.ToString(CultureInfo.InvariantCulture));
            }
            Type_Row row = new Type_Row();
            row.Type_Id = _next_type_id;
            row.Type_Key = type_key;
            row.Category = category;
            row.Asset_Id = asset_id;
            _types.Add(row);
            type_id = _next_type_id;
            _next_type_id = _next_type_id + 1;
            return Accept();
        }

        /// <summary>
        /// 删除一个类型——被实例引用时拒绝（号不复用，删后留下的空洞允许）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Remove_Type(int type_id)
        {
            int index = Find_Type_Index(type_id);
            if (index < 0)
            {
                return Reject("删除类型失败 ｜ 类型号未登记 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            if (Count_Instance_Refs(type_id) > 0)
            {
                return Reject("删除类型失败 ｜ 仍被实例引用 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            _types.RemoveAt(index);
            return Accept();
        }

        /// <summary>
        /// 修改类型的键与资产号——类别不可改（改类别 = 删 + 增）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="type_key">新类型键。</param>
        /// <param name="asset_id">新资产号（`0` = 无资产）。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Update_Type(int type_id, string type_key, int asset_id)
        {
            Type_Row? row = Get_Type(type_id);
            if (row == null)
            {
                return Reject("修改类型失败 ｜ 类型号未登记 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            if (Is_Valid_Key(type_key) == false)
            {
                return Reject("修改类型失败 ｜ 类型键非法 ｜ key=" + type_key);
            }
            if (Has_Type_Key(type_key, type_id) == true)
            {
                return Reject("修改类型失败 ｜ 类型键重复 ｜ key=" + type_key);
            }
            if (asset_id != 0 && Get_Asset(asset_id) == null)
            {
                return Reject("修改类型失败 ｜ 资产号未登记 ｜ asset_id=" + asset_id.ToString(CultureInfo.InvariantCulture));
            }
            row.Type_Key = type_key;
            row.Asset_Id = asset_id;
            return Accept();
        }

        /// <summary>
        /// 新增或更新一个 long 参数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <param name="value">取值。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Set_Param_Long(int type_id, string key, long value)
        {
            return Set_Param_Text(type_id, key, "l", value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 新增或更新一个 int 参数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <param name="value">取值。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Set_Param_Int(int type_id, string key, int value)
        {
            return Set_Param_Text(type_id, key, "i", value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 新增或更新一个 bool 参数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <param name="value">取值。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Set_Param_Bool(int type_id, string key, bool value)
        {
            if (value == true)
            {
                return Set_Param_Text(type_id, key, "b", "true");
            }
            return Set_Param_Text(type_id, key, "b", "false");
        }

        /// <summary>
        /// 新增或更新一个 string 参数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <param name="value">取值。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Set_Param_Str(int type_id, string key, string value)
        {
            if (value == null)
            {
                return Reject("设参数失败 ｜ 参数值为 null ｜ key=" + key);
            }
            return Set_Param_Text(type_id, key, "s", value);
        }

        /// <summary>
        /// 删除一个参数——后续参数自然前移，保持编号从 1 连续。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Remove_Param(int type_id, string key)
        {
            Type_Row? row = Get_Type(type_id);
            if (row == null)
            {
                return Reject("删参数失败 ｜ 类型号未登记 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            for (int i = 0; i < row.Params.Count; i = i + 1)
            {
                if (string.Equals(row.Params[i].Key, key, StringComparison.Ordinal) == true)
                {
                    row.Params.RemoveAt(i);
                    return Accept();
                }
            }
            return Reject("删参数失败 ｜ 参数键不存在 ｜ key=" + key);
        }

        /// <summary>
        /// 新增一个资产——资产号取水位（现存最大 + 1），水位随之后移。
        /// </summary>
        /// <param name="asset_key">资产键。</param>
        /// <param name="asset_path">资源路径（空串 = 无资产）。</param>
        /// <param name="asset_id">输出——新资产号。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Add_Asset(string asset_key, string asset_path, out int asset_id)
        {
            asset_id = 0;
            if (Is_Valid_Key(asset_key) == false)
            {
                return Reject("新增资产失败 ｜ 资产键非法 ｜ key=" + asset_key);
            }
            if (Has_Asset_Key(asset_key, 0) == true)
            {
                return Reject("新增资产失败 ｜ 资产键重复 ｜ key=" + asset_key);
            }
            if (asset_path != null && asset_path.Length > 0)
            {
                if (Starts_With(asset_path, "res://") == false)
                {
                    return Reject("新增资产失败 ｜ 资源路径须为 res:// 形态 ｜ path=" + asset_path);
                }
            }
            Asset_Row row = new Asset_Row();
            row.Asset_Id = _next_asset_id;
            row.Asset_Key = asset_key;
            if (asset_path == null)
            {
                row.Asset_Path = string.Empty;
            }
            else
            {
                row.Asset_Path = asset_path;
            }
            _assets.Add(row);
            asset_id = _next_asset_id;
            _next_asset_id = _next_asset_id + 1;
            return Accept();
        }

        /// <summary>
        /// 删除一个资产——被类型引用时拒绝。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Remove_Asset(int asset_id)
        {
            int index = Find_Asset_Index(asset_id);
            if (index < 0)
            {
                return Reject("删除资产失败 ｜ 资产号未登记 ｜ asset_id=" + asset_id.ToString(CultureInfo.InvariantCulture));
            }
            if (Count_Asset_Refs(asset_id) > 0)
            {
                return Reject("删除资产失败 ｜ 仍被类型引用 ｜ asset_id=" + asset_id.ToString(CultureInfo.InvariantCulture));
            }
            _assets.RemoveAt(index);
            return Accept();
        }

        /// <summary>
        /// 清除脏标记——保存成功后调用。
        /// </summary>
        public void Clear_Dirty()
        {
            _dirty = false;
        }

        /// <summary>
        /// 深拷贝一份模型——快照用，拷贝后两份互不影响。
        /// </summary>
        /// <returns>独立副本。</returns>
        public ED_Edit_Model Clone()
        {
            ED_Edit_Model copy = new ED_Edit_Model();
            copy.Copy_From(this);
            return copy;
        }

        /// <summary>
        /// 就地复制另一份模型的全部内容——撤销恢复用。
        /// </summary>
        /// <param name="source">来源模型。</param>
        public void Copy_From(ED_Edit_Model source)
        {
            _types.Clear();
            for (int i = 0; i < source._types.Count; i = i + 1)
            {
                Type_Row source_type = source._types[i];
                Type_Row row = new Type_Row();
                row.Type_Id = source_type.Type_Id;
                row.Type_Key = source_type.Type_Key;
                row.Category = source_type.Category;
                row.Asset_Id = source_type.Asset_Id;
                for (int k = 0; k < source_type.Params.Count; k = k + 1)
                {
                    Param_Row source_param = source_type.Params[k];
                    Param_Row param = new Param_Row();
                    param.Key = source_param.Key;
                    param.Kind = source_param.Kind;
                    param.Value_Text = source_param.Value_Text;
                    row.Params.Add(param);
                }
                _types.Add(row);
            }
            _assets.Clear();
            for (int i = 0; i < source._assets.Count; i = i + 1)
            {
                Asset_Row source_asset = source._assets[i];
                Asset_Row row = new Asset_Row();
                row.Asset_Id = source_asset.Asset_Id;
                row.Asset_Key = source_asset.Asset_Key;
                row.Asset_Path = source_asset.Asset_Path;
                _assets.Add(row);
            }
            _instances.Clear();
            for (int i = 0; i < source._instances.Count; i = i + 1)
            {
                Instance_Row source_instance = source._instances[i];
                Instance_Row row = new Instance_Row();
                row.Type_Id = source_instance.Type_Id;
                row.X = source_instance.X;
                row.Y = source_instance.Y;
                row.Z = source_instance.Z;
                row.Yaw = source_instance.Yaw;
                row.Scale = source_instance.Scale;
                _instances.Add(row);
            }
            _next_type_id = source._next_type_id;
            _next_asset_id = source._next_asset_id;
            _dirty = source._dirty;
            _last_error = source._last_error;
        }

        /// <summary>
        /// 记一次成功——脏标记置真，诊断清空。
        /// </summary>
        /// <returns>结果码。</returns>
        private ED_Edit_Result Accept()
        {
            _dirty = true;
            _last_error = string.Empty;
            return ED_Edit_Result.Edit_OK;
        }

        /// <summary>
        /// 记一次拒绝——诊断可见，模型保持原状。
        /// </summary>
        /// <param name="message">拒绝原因。</param>
        /// <returns>结果码。</returns>
        private ED_Edit_Result Reject(string message)
        {
            _last_error = message;
            return ED_Edit_Result.Edit_Rejected;
        }

        /// <summary>
        /// 按类型号找类型行下标——未命中返回 -1。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>下标；未命中为 -1。</returns>
        private int Find_Type_Index(int type_id)
        {
            for (int i = 0; i < _types.Count; i = i + 1)
            {
                if (_types[i].Type_Id == type_id)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 按资产号找资产行下标——未命中返回 -1。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>下标；未命中为 -1。</returns>
        private int Find_Asset_Index(int asset_id)
        {
            for (int i = 0; i < _assets.Count; i = i + 1)
            {
                if (_assets[i].Asset_Id == asset_id)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 类型键是否已被占用——`exclude_type_id` 排除自身（改名场景）。
        /// </summary>
        /// <param name="type_key">类型键。</param>
        /// <param name="exclude_type_id">排除的类型号（`0` = 不排除）。</param>
        /// <returns>已占用返回 true。</returns>
        private bool Has_Type_Key(string type_key, int exclude_type_id)
        {
            for (int i = 0; i < _types.Count; i = i + 1)
            {
                if (_types[i].Type_Id == exclude_type_id)
                {
                    continue;
                }
                if (string.Equals(_types[i].Type_Key, type_key, StringComparison.Ordinal) == true)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 资产键是否已被占用——`exclude_asset_id` 排除自身。
        /// </summary>
        /// <param name="asset_key">资产键。</param>
        /// <param name="exclude_asset_id">排除的资产号（`0` = 不排除）。</param>
        /// <returns>已占用返回 true。</returns>
        private bool Has_Asset_Key(string asset_key, int exclude_asset_id)
        {
            for (int i = 0; i < _assets.Count; i = i + 1)
            {
                if (_assets[i].Asset_Id == exclude_asset_id)
                {
                    continue;
                }
                if (string.Equals(_assets[i].Asset_Key, asset_key, StringComparison.Ordinal) == true)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 引用某类型的实例条数。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <returns>条数。</returns>
        private int Count_Instance_Refs(int type_id)
        {
            int count = 0;
            for (int i = 0; i < _instances.Count; i = i + 1)
            {
                if (_instances[i].Type_Id == type_id)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 引用某资产的类型条数。
        /// </summary>
        /// <param name="asset_id">资产号。</param>
        /// <returns>条数。</returns>
        private int Count_Asset_Refs(int asset_id)
        {
            int count = 0;
            for (int i = 0; i < _types.Count; i = i + 1)
            {
                if (_types[i].Asset_Id == asset_id)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 新增或更新参数——键合法性 · 类型字符匹配 · 值按类型字符可解析，全在此一处校验。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="key">参数键。</param>
        /// <param name="kind">类型字符。</param>
        /// <param name="value_text">值的文本形态。</param>
        /// <returns>结果码。</returns>
        public ED_Edit_Result Set_Param_Text(int type_id, string key, string kind, string value_text)
        {
            Type_Row? row = Get_Type(type_id);
            if (row == null)
            {
                return Reject("设参数失败 ｜ 类型号未登记 ｜ type_id=" + type_id.ToString(CultureInfo.InvariantCulture));
            }
            if (Is_Valid_Key(key) == false)
            {
                return Reject("设参数失败 ｜ 参数键非法 ｜ key=" + key);
            }
            if (Is_Valid_Param_Value(kind, value_text) == false)
            {
                return Reject("设参数失败 ｜ 参数值非法 ｜ key=" + key + " ｜ kind=" + kind + " ｜ value=" + value_text);
            }
            for (int i = 0; i < row.Params.Count; i = i + 1)
            {
                if (string.Equals(row.Params[i].Key, key, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                if (string.Equals(row.Params[i].Kind, kind, StringComparison.Ordinal) == false)
                {
                    return Reject("设参数失败 ｜ 参数已存在且类型字符不同 ｜ key=" + key + " ｜ 既有=" + row.Params[i].Kind + " ｜ 新=" + kind);
                }
                row.Params[i].Value_Text = value_text;
                return Accept();
            }
            Param_Row param = new Param_Row();
            param.Key = key;
            param.Kind = kind;
            param.Value_Text = value_text;
            row.Params.Add(param);
            return Accept();
        }

        /// <summary>
        /// 参数值合法性——按类型字符校验（`l` long · `i` int · `b` true/false · `s` 不含保留字符）。
        /// 录入即拒（GUI）与应用（Core）共用这一个判据，不各写一份。
        /// </summary>
        /// <param name="kind">类型字符。</param>
        /// <param name="value">值的文本形态。</param>
        /// <returns>合法返回 true。</returns>
        public static bool Is_Valid_Param_Value(string kind, string value)
        {
            if (value == null)
            {
                return false;
            }
            if (string.Equals(kind, "l", StringComparison.Ordinal) == true)
            {
                long parsed;
                return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
            }
            if (string.Equals(kind, "i", StringComparison.Ordinal) == true)
            {
                int parsed;
                return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
            }
            if (string.Equals(kind, "b", StringComparison.Ordinal) == true)
            {
                if (string.Equals(value, "true", StringComparison.Ordinal) == true)
                {
                    return true;
                }
                return string.Equals(value, "false", StringComparison.Ordinal) == true;
            }
            if (string.Equals(kind, "s", StringComparison.Ordinal) == true)
            {
                return Has_Reserved_Char(value) == false;
            }
            return false;
        }

        /// <summary>
        /// 文本含序列化保留字符——`:` `|` `#` `&lt;` `&gt;` 与换行族（值面保留字符）。
        /// </summary>
        /// <param name="value">待检文本。</param>
        /// <returns>含保留字符返回 true。</returns>
        private static bool Has_Reserved_Char(string value)
        {
            for (int i = 0; i < value.Length; i = i + 1)
            {
                char c = value[i];
                if (c == ':' || c == '|' || c == '#' || c == '<' || c == '>' || c == '\n' || c == '\r')
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 受影响面最小校验——单个类型：参数值按类型字符可解析 · 引用型参数目标存在且类别匹配。
        /// 全量十三条留保存链（`ED_Set_Writer`）一次性执行（`docs/editor.md` §13.3）。
        /// </summary>
        /// <param name="type_id">类型号。</param>
        /// <param name="error">失败原因；通过时为空串。</param>
        /// <returns>通过返回 true。</returns>
        public bool Validate_Type_Params(int type_id, out string error)
        {
            error = string.Empty;
            Type_Row? row = Get_Type(type_id);
            if (row == null)
            {
                error = "类型号未登记 ｜ " + type_id.ToString(CultureInfo.InvariantCulture);
                return false;
            }
            for (int i = 0; i < row.Params.Count; i = i + 1)
            {
                Param_Row param = row.Params[i];
                if (Is_Valid_Param_Value(param.Kind, param.Value_Text) == false)
                {
                    error = "参数值非法 ｜ " + param.Key + " ｜ kind=" + param.Kind + " ｜ value=" + param.Value_Text;
                    return false;
                }
                bool is_buff_ref = string.Equals(param.Key, "grant_buff", StringComparison.Ordinal) == true;
                bool is_skill_ref = string.Equals(param.Key, "grant_skill", StringComparison.Ordinal) == true;
                if (is_buff_ref == false && is_skill_ref == false)
                {
                    continue;
                }
                int target_id;
                if (int.TryParse(param.Value_Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out target_id) == false)
                {
                    error = "引用参数值非整数 ｜ " + param.Key + " ｜ " + param.Value_Text;
                    return false;
                }
                Type_Row? target = Get_Type(target_id);
                if (target == null)
                {
                    error = "引用类型不存在 ｜ " + param.Key + " ｜ " + target_id.ToString(CultureInfo.InvariantCulture);
                    return false;
                }
                Entity_Category expected = Entity_Category.Skill;
                if (is_buff_ref == true)
                {
                    expected = Entity_Category.Buff;
                }
                if (target.Category != expected)
                {
                    error = "引用类别不符 ｜ " + param.Key + " ｜ " + target.Type_Key;
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 键合法性——非空、无空白、无保留字符（`docs/entity-set.md` §八-4）。
        /// </summary>
        /// <param name="key">待检键。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Valid_Key(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return false;
            }
            for (int i = 0; i < key.Length; i = i + 1)
            {
                char c = key[i];
                if (char.IsWhiteSpace(c) == true)
                {
                    return false;
                }
                if (c == '.' || c == ':' || c == '|' || c == '#' || c == '<' || c == '>')
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 前缀判断——用序号遍历，避免子串语义。
        /// </summary>
        /// <param name="text">待检文本。</param>
        /// <param name="prefix">前缀。</param>
        /// <returns>以前缀开头返回 true。</returns>
        private static bool Starts_With(string text, string prefix)
        {
            if (text.Length < prefix.Length)
            {
                return false;
            }
            for (int i = 0; i < prefix.Length; i = i + 1)
            {
                if (text[i] != prefix[i])
                {
                    return false;
                }
            }
            return true;
        }
    }
}
