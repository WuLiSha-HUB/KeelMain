using System;
using System.Collections.Generic;

namespace Keel_Console
{
    /// <summary>
    /// 画面帧快照——解析内核画面帧串，拆成「段 / 键 / 值」行序列。
    /// 只解析不渲染：行序保持数据源顺序（Frame 头 → state → modal → dogs → cats），不排序不合并。
    /// </summary>
    internal sealed class KC_Frame_Snapshot
    {
        /// <summary>
        /// 帧行序列——保持数据源顺序。
        /// </summary>
        public List<KC_Frame_Row> Rows = new List<KC_Frame_Row>();

        /// <summary>
        /// 解析画面帧串——版本头段（#Keel）整体跳过；未进入任何段的行丢弃。
        /// </summary>
        /// <param name="text">画面帧规范串。</param>
        /// <returns>快照；空输入返回 null。</returns>
        public static KC_Frame_Snapshot? Parse(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return null;
            }
            KC_Frame_Snapshot snapshot = new KC_Frame_Snapshot();
            string section = string.Empty;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (KC_Text.Is_Title(line) == true)
                {
                    string name = KC_Text.Title_Name(line);
                    if (string.Equals(name, KC_Text.Version_Head, StringComparison.Ordinal) == true)
                    {
                        section = string.Empty;
                        continue;
                    }
                    section = name;
                    continue;
                }
                if (section.Length == 0)
                {
                    continue;
                }
                string key;
                string value;
                if (KC_Text.Try_Parse_Kv(line, out key, out value) == false)
                {
                    continue;
                }
                KC_Frame_Row row = new KC_Frame_Row();
                row.Section = section;
                row.Key = key;
                row.Value = value;
                snapshot.Rows.Add(row);
            }
            return snapshot;
        }
    }
}
