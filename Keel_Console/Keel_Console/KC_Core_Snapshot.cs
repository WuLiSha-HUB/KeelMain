using System;
using System.Collections.Generic;
using System.Globalization;

namespace Keel_Console
{
    /// <summary>
    /// Core Info 快照——解析内核 Core Info 规范串，拆出版本头、Core 段键值与 Units 段单元面。
    /// 只解析不渲染：显示编排归各视图（键值面板 / unit 表格）。
    /// </summary>
    internal sealed class KC_Core_Snapshot
    {
        /// <summary>
        /// 协议版本（版本头 Protocol 值）。
        /// </summary>
        public string Protocol = string.Empty;

        /// <summary>
        /// 载体种类（版本头 Kind 值）。
        /// </summary>
        public string Kind = string.Empty;

        /// <summary>
        /// Core 段键值——保持数据源顺序。
        /// </summary>
        public List<KeyValuePair<string, string>> Core_Items = new List<KeyValuePair<string, string>>();

        /// <summary>
        /// 是否有当前态（Units 段 State 非空）。
        /// </summary>
        public bool Has_State;

        /// <summary>
        /// 当前态。
        /// </summary>
        public KC_Unit_Row State;

        /// <summary>
        /// modal 栈层数。
        /// </summary>
        public int Modal_Count;

        /// <summary>
        /// 是否有栈顶 modal。
        /// </summary>
        public bool Has_Modal_Top;

        /// <summary>
        /// 栈顶 modal。
        /// </summary>
        public KC_Unit_Row Modal_Top;

        /// <summary>
        /// cats 数量（数据源 Count 值，全集自证）。
        /// </summary>
        public int Cats_Count;

        /// <summary>
        /// cats 列表——保持数据源顺序。
        /// </summary>
        public List<KC_Unit_Row> Cats = new List<KC_Unit_Row>();

        /// <summary>
        /// dogs 数量。
        /// </summary>
        public int Dogs_Count;

        /// <summary>
        /// dogs 列表——保持数据源顺序。
        /// </summary>
        public List<KC_Unit_Row> Dogs = new List<KC_Unit_Row>();

        /// <summary>
        /// 解析 Core Info 规范串——逐行按所属段落分派；不识别的行跳过。
        /// </summary>
        /// <param name="text">Core Info 规范串。</param>
        /// <returns>快照；空输入返回 null。</returns>
        public static KC_Core_Snapshot? Parse(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }
            KC_Core_Snapshot snapshot = new KC_Core_Snapshot();
            string[] lines = text.Split('\n');
            int section = Section_None;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (KC_Text.Is_Title(line) == true)
                {
                    section = Resolve_Section(KC_Text.Title_Name(line));
                    continue;
                }
                string key;
                string value;
                if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
                {
                    continue;
                }
                if (section == Section_Version)
                {
                    Apply_Version(snapshot, key, value);
                }
                else if (section == Section_Core)
                {
                    snapshot.Core_Items.Add(new KeyValuePair<string, string>(key, value));
                }
                else if (section == Section_Units)
                {
                    Apply_Units(snapshot, key, value);
                }
            }
            return snapshot;
        }

        /// <summary>
        /// 段落未定。
        /// </summary>
        private const int Section_None = 0;

        /// <summary>
        /// 版本头段。
        /// </summary>
        private const int Section_Version = 1;

        /// <summary>
        /// Core 段。
        /// </summary>
        private const int Section_Core = 2;

        /// <summary>
        /// Units 段。
        /// </summary>
        private const int Section_Units = 3;

        /// <summary>
        /// 标题名解析为段落标记。
        /// </summary>
        /// <param name="name">标题名。</param>
        /// <returns>段落标记。</returns>
        private static int Resolve_Section(string name)
        {
            if (string.Equals(name, KC_Text.Version_Head, StringComparison.Ordinal) == true)
            {
                return Section_Version;
            }
            if (string.Equals(name, "Core", StringComparison.Ordinal) == true)
            {
                return Section_Core;
            }
            if (string.Equals(name, "Units", StringComparison.Ordinal) == true)
            {
                return Section_Units;
            }
            return Section_None;
        }

        /// <summary>
        /// 版本头键值分派。
        /// </summary>
        /// <param name="snapshot">目标快照。</param>
        /// <param name="key">键名。</param>
        /// <param name="value">值。</param>
        private static void Apply_Version(KC_Core_Snapshot snapshot, string key, string value)
        {
            if (string.Equals(key, KC_Text.Protocol_Key, StringComparison.Ordinal) == true)
            {
                snapshot.Protocol = value;
            }
            else if (string.Equals(key, KC_Text.Kind_Key, StringComparison.Ordinal) == true)
            {
                snapshot.Kind = value;
            }
        }

        /// <summary>
        /// Units 段键值分派——按键归入对应字段。
        /// </summary>
        /// <param name="snapshot">目标快照。</param>
        /// <param name="key">键名。</param>
        /// <param name="value">值。</param>
        private static void Apply_Units(KC_Core_Snapshot snapshot, string key, string value)
        {
            if (string.Equals(key, "State", StringComparison.Ordinal) == true)
            {
                KC_Unit_Row row;
                snapshot.Has_State = Try_Parse_Row(value, "state", out row);
                snapshot.State = row;
            }
            else if (string.Equals(key, "Modal_Count", StringComparison.Ordinal) == true)
            {
                snapshot.Modal_Count = Parse_Int(value);
            }
            else if (string.Equals(key, "Modal_Top", StringComparison.Ordinal) == true)
            {
                KC_Unit_Row row;
                snapshot.Has_Modal_Top = Try_Parse_Row(value, "modal", out row);
                snapshot.Modal_Top = row;
            }
            else if (string.Equals(key, "Cats_Count", StringComparison.Ordinal) == true)
            {
                snapshot.Cats_Count = Parse_Int(value);
            }
            else if (string.Equals(key, "Cats", StringComparison.Ordinal) == true)
            {
                KC_Unit_Row row;
                if (Try_Parse_Row(value, "cats", out row) == true)
                {
                    snapshot.Cats.Add(row);
                }
            }
            else if (string.Equals(key, "Dogs_Count", StringComparison.Ordinal) == true)
            {
                snapshot.Dogs_Count = Parse_Int(value);
            }
            else if (string.Equals(key, "Dogs", StringComparison.Ordinal) == true)
            {
                KC_Unit_Row row;
                if (Try_Parse_Row(value, "dogs", out row) == true)
                {
                    snapshot.Dogs.Add(row);
                }
            }
        }

        /// <summary>
        /// 解析单元三元组「名字|实例号|类型序」；空值或段数不足即失败。
        /// </summary>
        /// <param name="value">值文本。</param>
        /// <param name="category">类别。</param>
        /// <param name="row">解析结果。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Parse_Row(string value, string category, out KC_Unit_Row row)
        {
            row = new KC_Unit_Row();
            if (string.IsNullOrEmpty(value) == true)
            {
                return false;
            }
            string[] parts = value.Split(KC_Text.Value_Separator);
            if (parts.Length < 3)
            {
                return false;
            }
            row.Category = category;
            row.Name = parts[0];
            row.Unit_Id = Parse_Int(parts[1]);
            row.Type_Id = Parse_Int(parts[2]);
            return true;
        }

        /// <summary>
        /// 解析整数——失败回落 0。
        /// </summary>
        /// <param name="value">值文本。</param>
        /// <returns>整数值。</returns>
        private static int Parse_Int(string value)
        {
            int result;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) == true)
            {
                return result;
            }
            return 0;
        }
    }
}
