using System;
using System.Collections.Generic;
using Godot;

namespace Keel_Godot
{
    /// <summary>
    /// 色号表（palette）——载入 `palette.txt`（`#Keel` 版本头 + `#Palette` 段 + `Count` 自证 · 条目 `号:键|r|g|b`）
    /// 与槽名 → 默认色号查询（口径 → docs/art-asset-spec.md §四 / §五）。
    /// 只引 Godot.NET.Sdk——格式常量自持一份（与内核侧 `Format_Keys` 同值；协议主版随版本头升版走）。
    /// 未登记槽名：出声 + 回中性灰，不静默回落。
    /// </summary>
    public sealed class KGV_Palette
    {
        /// <summary>
        /// 协议主版——反序列化只校 MAJOR（自持复述 · 与内核协议主版同值）。
        /// </summary>
        public const string Protocol_Major = "1";

        /// <summary>
        /// 未登记槽名 / 缺色时的回落色——中性灰。
        /// </summary>
        public static readonly Color Neutral_Color = new Color(0.5f, 0.5f, 0.5f);

        /// <summary>
        /// 版本头标题。
        /// </summary>
        private const string Version_Head = "Keel";

        /// <summary>
        /// 色号段标题。
        /// </summary>
        private const string Palette_Title = "Palette";

        /// <summary>
        /// 版本头键——协议串。
        /// </summary>
        private const string Protocol_Key = "Protocol";

        /// <summary>
        /// 版本头键——载体种类。
        /// </summary>
        private const string Kind_Key = "Kind";

        /// <summary>
        /// 载体种类取值。
        /// </summary>
        private const string Kind_Palette = "Palette";

        /// <summary>
        /// 色号段的条目数键（全集自证）。
        /// </summary>
        private const string Count_Key = "Count";

        /// <summary>
        /// 槽名白名单 → 默认色号（docs/art-asset-spec.md §四 · Ordinal 匹配）。
        /// </summary>
        private static readonly Dictionary<string, int> Slot_Default_Ids = Build_Slot_Default_Ids();

        /// <summary>
        /// 色号 → 颜色的表。
        /// </summary>
        private readonly Dictionary<int, Color> _colors;

        /// <summary>
        /// 已载入色号数。
        /// </summary>
        public int Color_Count
        {
            get
            {
                return _colors.Count;
            }
        }

        /// <summary>
        /// 私有构造——实例只经 <see cref="Load"/> 产出。
        /// </summary>
        /// <param name="colors">色号到颜色的表。</param>
        private KGV_Palette(Dictionary<int, Color> colors)
        {
            _colors = colors;
        }

        /// <summary>
        /// 构造槽名白名单 → 默认色号表——10 条单点（flesh 1001 … emissive 1010）。
        /// </summary>
        /// <returns>槽名到默认色号的表。</returns>
        private static Dictionary<string, int> Build_Slot_Default_Ids()
        {
            Dictionary<string, int> table = new Dictionary<string, int>(StringComparer.Ordinal);
            table.Add("flesh", 1001);
            table.Add("hair", 1002);
            table.Add("cloth", 1003);
            table.Add("leather", 1004);
            table.Add("metal", 1005);
            table.Add("wood", 1006);
            table.Add("foliage", 1007);
            table.Add("stone", 1008);
            table.Add("glass", 1009);
            table.Add("emissive", 1010);
            return table;
        }

        /// <summary>
        /// 载入色号表——读全文后交解析：校版本头（`#Keel` / Protocol MAJOR / `Kind:Palette`）与 `Count` 自证。
        /// 失败回 null + error 文案 + 出声（GD.PushWarning）。
        /// </summary>
        /// <param name="path">色号表路径（res:// 或绝对路径，交 Godot FileAccess）。</param>
        /// <param name="error">失败原因；成功为空串。</param>
        /// <returns>色号表实例；失败返回 null。</returns>
        public static KGV_Palette? Load(string path, out string error)
        {
            error = string.Empty;
            if (FileAccess.FileExists(path) == false)
            {
                error = "色号表不存在 ｜ " + path;
                GD.PushWarning("色号表载入失败 ｜ " + error);
                return null;
            }
            FileAccess? file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null)
            {
                error = "色号表打开失败 ｜ " + path + " ｜ " + FileAccess.GetOpenError();
                GD.PushWarning("色号表载入失败 ｜ " + error);
                return null;
            }
            string text = file.GetAsText();
            file.Close();
            KGV_Palette? result = Parse(text, out error);
            if (result == null)
            {
                GD.PushWarning("色号表载入失败 ｜ " + path + " ｜ " + error);
            }
            return result;
        }

        /// <summary>
        /// 解析色号表文本——标题行 / KV 行按 design-persist 规范切分，条目 `色号:键|r|g|b` 切四段。
        /// </summary>
        /// <param name="text">全文文本。</param>
        /// <param name="error">失败原因；成功为空串。</param>
        /// <returns>色号表实例；失败返回 null。</returns>
        private static KGV_Palette? Parse(string text, out string error)
        {
            error = string.Empty;
            string protocol = string.Empty;
            string kind = string.Empty;
            string section = string.Empty;
            int declared_count = -1;
            Dictionary<int, Color> colors = new Dictionary<int, Color>();
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    section = line.Substring(1);
                    continue;
                }
                int separator = line.IndexOf(':');
                if (separator <= 0)
                {
                    error = "行无键值分隔 ｜ line=" + (i + 1);
                    return null;
                }
                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                if (string.Equals(section, Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                    }
                    if (string.Equals(key, Kind_Key, StringComparison.Ordinal) == true)
                    {
                        kind = value;
                    }
                    continue;
                }
                if (string.Equals(section, Palette_Title, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Count_Key, StringComparison.Ordinal) == true)
                    {
                        int count;
                        if (int.TryParse(value, out count) == false || count < 0)
                        {
                            error = "Count 非整数 ｜ line=" + (i + 1);
                            return null;
                        }
                        declared_count = count;
                        continue;
                    }
                    int palette_id;
                    if (int.TryParse(key, out palette_id) == false || palette_id <= 0)
                    {
                        error = "色号非正整数 ｜ line=" + (i + 1);
                        return null;
                    }
                    Color color;
                    if (Try_Parse_Color(value, out color) == false)
                    {
                        error = "色值非法 ｜ line=" + (i + 1) + " ｜ " + value;
                        return null;
                    }
                    if (colors.ContainsKey(palette_id) == true)
                    {
                        error = "色号重复 ｜ id=" + palette_id;
                        return null;
                    }
                    colors.Add(palette_id, color);
                }
            }
            if (string.Equals(kind, Kind_Palette, StringComparison.Ordinal) == false)
            {
                error = "载体种类不符 ｜ kind=" + kind;
                return null;
            }
            if (string.Equals(Get_Major(protocol), Protocol_Major, StringComparison.Ordinal) == false)
            {
                error = "协议不兼容 ｜ 期望主版=" + Protocol_Major + " ｜ 实得=" + protocol;
                return null;
            }
            if (declared_count < 0)
            {
                error = "缺 Count 自证";
                return null;
            }
            if (declared_count != colors.Count)
            {
                error = "Count 不自证 ｜ 声明=" + declared_count + " ｜ 实得=" + colors.Count;
                return null;
            }
            return new KGV_Palette(colors);
        }

        /// <summary>
        /// 取协议串的主版段——首个 `.` 之前；无点即整串。
        /// </summary>
        /// <param name="protocol">协议串。</param>
        /// <returns>主版串。</returns>
        private static string Get_Major(string protocol)
        {
            int dot = protocol.IndexOf('.');
            if (dot < 0)
            {
                return protocol;
            }
            return protocol.Substring(0, dot);
        }

        /// <summary>
        /// 解析一条色值——`键|r|g|b`，三通道整数 0–255。
        /// </summary>
        /// <param name="value">KV 值文本。</param>
        /// <param name="color">输出颜色（sRGB 0–1）；失败不写。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Try_Parse_Color(string value, out Color color)
        {
            color = Neutral_Color;
            string[] parts = value.Split('|');
            if (parts.Length != 4)
            {
                return false;
            }
            if (parts[0].Length == 0)
            {
                return false;
            }
            int red;
            int green;
            int blue;
            if (int.TryParse(parts[1], out red) == false || red < 0 || red > 255)
            {
                return false;
            }
            if (int.TryParse(parts[2], out green) == false || green < 0 || green > 255)
            {
                return false;
            }
            if (int.TryParse(parts[3], out blue) == false || blue < 0 || blue > 255)
            {
                return false;
            }
            color = new Color(red / 255.0f, green / 255.0f, blue / 255.0f);
            return true;
        }

        /// <summary>
        /// 按色号取色。
        /// </summary>
        /// <param name="palette_id">色号。</param>
        /// <param name="color">输出颜色（sRGB 0–1）；未登记为默认值。</param>
        /// <returns>命中返回 true。</returns>
        public bool Try_Get_Color(int palette_id, out Color color)
        {
            return _colors.TryGetValue(palette_id, out color);
        }

        /// <summary>
        /// 槽名 → 默认色号——白名单 10 条按 material 名 Ordinal 匹配。
        /// </summary>
        /// <param name="slot_name">槽名（GLB material 名）。</param>
        /// <param name="palette_id">输出默认色号；未登记为 0。</param>
        /// <returns>命中返回 true。</returns>
        public bool Try_Get_Slot_Id(string slot_name, out int palette_id)
        {
            if (slot_name == null)
            {
                palette_id = 0;
                return false;
            }
            return Slot_Default_Ids.TryGetValue(slot_name, out palette_id);
        }

        /// <summary>
        /// 槽名 → 颜色——按默认色号查色号表；未登记槽名或色号缺失即出声并回中性灰。
        /// </summary>
        /// <param name="slot_name">槽名（GLB material 名）。</param>
        /// <returns>颜色；未登记返回 <see cref="Neutral_Color"/>。</returns>
        public Color Get_Slot_Color(string slot_name)
        {
            int palette_id = 0;
            if (Try_Get_Slot_Id(slot_name, out palette_id) == false)
            {
                GD.PushWarning("槽名未登记 ｜ " + slot_name + " ｜ 回中性灰");
                return Neutral_Color;
            }
            Color color;
            if (Try_Get_Color(palette_id, out color) == false)
            {
                GD.PushWarning("色号未登记 ｜ 槽名 " + slot_name + " ｜ 色号 " + palette_id + " ｜ 回中性灰");
                return Neutral_Color;
            }
            return color;
        }
    }
}
