using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Keel_Main
{
    /// <summary>
    /// 3D 判定烘焙包读取器——把 `Kind:Collision_Pack` 文件的字节解析为 <see cref="K3D_Pack"/>。
    /// 格式 → ccbp:Project/Keel/design-3d.md §五 5.7；格式解析唯一实现。
    /// </summary>
    public static class K3D_Pack_Reader
    {
        /// <summary>
        /// 二进制段标记的字节序列长度（`#Binary`）。
        /// </summary>
        private const int Binary_Tag_Length = 7;

        /// <summary>
        /// 组表行的列数——组键|类别|体积碰撞|碰撞即毁|帧数|循环|活跃起|活跃止|球数|胶囊数。
        /// </summary>
        private const int Group_Row_Cells = 10;

        /// <summary>
        /// 球数上界——胶囊球号以 u16 落盘。
        /// </summary>
        private const int Ball_Count_Max = 65535;

        /// <summary>
        /// 二进制段标记字节序列——`#Binary`。
        /// </summary>
        private static readonly byte[] Binary_Tag = new byte[] { 0x23, 0x42, 0x69, 0x6E, 0x61, 0x72, 0x79 };

        /// <summary>
        /// 组表行——解析中间态（一行组类型头段）。
        /// </summary>
        private struct Group_Row
        {
            /// <summary>组键。</summary>
            public string Group_Key;

            /// <summary>组类别。</summary>
            public string Kind;

            /// <summary>体积碰撞标志。</summary>
            public bool Volume_Collide;

            /// <summary>碰撞即毁标志。</summary>
            public bool Collide_Destroy;

            /// <summary>帧数。</summary>
            public int Frame_Count;

            /// <summary>循环标志。</summary>
            public bool Loop;

            /// <summary>活跃帧区间起点（含）。</summary>
            public int Active_Start_Frame;

            /// <summary>活跃帧区间终点（含）。</summary>
            public int Active_End_Frame;

            /// <summary>球数。</summary>
            public int Ball_Count;

            /// <summary>胶囊数。</summary>
            public int Capsule_Count;
        }

        /// <summary>
        /// 解析烘焙包字节——全量校验通过才构造包对象（校验按清单 1→6 序短路，首败即返）。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="pack">输出——成功时为包对象；失败为 null。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>读取结果码。</returns>
        public static K3D_Pack_Read_Result Read(byte[] data, out K3D_Pack? pack, out string error)
        {
            pack = null;
            error = string.Empty;
            if (data == null || data.Length == 0)
            {
                error = "烘焙包读取失败 ｜ 数据为空";
                return K3D_Pack_Read_Result.Read_Fail_Header;
            }
            // [段1] 定位二进制体起点
            int header_length;
            int body_start = Find_Binary_Body_Start(data, out header_length);
            if (body_start < 0)
            {
                error = "烘焙包读取失败 ｜ 缺少二进制段标记";
                return K3D_Pack_Read_Result.Read_Fail_Header;
            }
            string header = Encoding.UTF8.GetString(data, 0, header_length);
            // [段2] 扫描文本头
            string protocol = string.Empty;
            string kind = string.Empty;
            string pack_key = string.Empty;
            bool has_pack_section = false;
            bool has_groups_section = false;
            bool has_count = false;
            int declared_count = 0;
            List<Group_Row> rows = new List<Group_Row>();
            K3D_Pack_Read_Result scan_error = K3D_Pack_Read_Result.Read_OK;
            string scan_error_text = string.Empty;
            string section = string.Empty;
            string[] lines = header.Split(Format_Keys.Line_End);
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
                    if (string.Equals(title, Format_Keys.Title_Pack, StringComparison.Ordinal) == true)
                    {
                        has_pack_section = true;
                    }
                    if (string.Equals(title, Format_Keys.Title_Groups, StringComparison.Ordinal) == true)
                    {
                        has_groups_section = true;
                    }
                    continue;
                }
                string key;
                string value;
                if (KRT_Text.Try_Split_Key_Value(line, out key, out value) == false)
                {
                    Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Header, "行无键值分隔 ｜ line=" + (i + 1).ToString());
                    continue;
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
                if (string.Equals(section, Format_Keys.Title_Pack, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Name_Key, StringComparison.Ordinal) == true)
                    {
                        pack_key = value;
                    }
                    continue;
                }
                if (string.Equals(section, Format_Keys.Title_Groups, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Count_Key, StringComparison.Ordinal) == true)
                    {
                        int count_value;
                        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count_value) == false || count_value < 0)
                        {
                            Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Header, "Count 不可解析 ｜ line=" + (i + 1).ToString());
                        }
                        else
                        {
                            declared_count = count_value;
                            has_count = true;
                        }
                        continue;
                    }
                    Parse_Group_Row(key, value, rows, ref scan_error, ref scan_error_text, i + 1);
                }
            }
            // [段3] 协议与载体种类（校验清单 1）
            string expected_major = KRT_Text.Get_Major(KRT_Text.Protocol_Text);
            string actual_major = KRT_Text.Get_Major(protocol);
            if (string.Equals(expected_major, actual_major, StringComparison.Ordinal) == false)
            {
                error = "烘焙包读取失败 ｜ 协议不兼容 ｜ protocol=" + protocol + " ｜ current=" + KRT_Text.Protocol_Text;
                return K3D_Pack_Read_Result.Read_Fail_Protocol;
            }
            if (string.Equals(kind, Format_Keys.Kind_Collision_Pack, StringComparison.Ordinal) == false)
            {
                error = "烘焙包读取失败 ｜ 载体种类不符 ｜ kind=" + kind;
                return K3D_Pack_Read_Result.Read_Fail_Kind;
            }
            // [段4] 包头结构（校验清单 2）
            if (has_pack_section == false || pack_key.Length == 0)
            {
                error = "烘焙包读取失败 ｜ 包头非法 ｜ #Pack / Name 缺失";
                return K3D_Pack_Read_Result.Read_Fail_Header;
            }
            if (has_groups_section == false || has_count == false)
            {
                error = "烘焙包读取失败 ｜ 组表段缺失 ｜ #Groups / Count";
                return K3D_Pack_Read_Result.Read_Fail_Header;
            }
            if (scan_error != K3D_Pack_Read_Result.Read_OK)
            {
                error = scan_error_text;
                return scan_error;
            }
            if (declared_count != rows.Count)
            {
                error = "烘焙包读取失败 ｜ Count 与组表行数不符 ｜ Count=" + declared_count.ToString() + " ｜ rows=" + rows.Count.ToString();
                return K3D_Pack_Read_Result.Read_Fail_Groups;
            }
            // [段5] 组键 / 类别合法性 + 组键包内唯一（校验清单 3）
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                Group_Row row = rows[i];
                if (Is_Valid_Key_Text(row.Group_Key) == false)
                {
                    error = "烘焙包读取失败 ｜ 组键非法 ｜ index=" + (i + 1).ToString();
                    return K3D_Pack_Read_Result.Read_Fail_Group_Key;
                }
                if (Is_Valid_Key_Text(row.Kind) == false)
                {
                    error = "烘焙包读取失败 ｜ 组类别非法 ｜ group=" + row.Group_Key;
                    return K3D_Pack_Read_Result.Read_Fail_Group_Key;
                }
                for (int j = 0; j < i; j = j + 1)
                {
                    if (string.Equals(rows[j].Group_Key, row.Group_Key, StringComparison.Ordinal) == true)
                    {
                        error = "烘焙包读取失败 ｜ 组键包内重复 ｜ group=" + row.Group_Key;
                        return K3D_Pack_Read_Result.Read_Fail_Group_Key;
                    }
                }
            }
            // [段6] 计数护栏 + 长度自证（校验清单 4）+ 球数上界（校验清单 5）
            Int128 expected_length = 0;
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                Group_Row row = rows[i];
                if (row.Frame_Count < 1 || row.Ball_Count < 1 || row.Capsule_Count < 0)
                {
                    error = "烘焙包读取失败 ｜ 帧数 / 球数 / 胶囊数非法 ｜ group=" + row.Group_Key;
                    return K3D_Pack_Read_Result.Read_Fail_Semantic;
                }
                expected_length = expected_length + (Int128)row.Ball_Count * 4;
                expected_length = expected_length + (Int128)row.Capsule_Count * 4;
                expected_length = expected_length + (Int128)row.Frame_Count * row.Ball_Count * 12;
            }
            long actual_length = data.LongLength - body_start;
            if (expected_length != (Int128)actual_length)
            {
                error = "烘焙包读取失败 ｜ 数据体长度不符 ｜ 期望=" + expected_length.ToString() + " ｜ 实际=" + actual_length.ToString();
                return K3D_Pack_Read_Result.Read_Fail_Length;
            }
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                if (rows[i].Ball_Count > Ball_Count_Max)
                {
                    error = "烘焙包读取失败 ｜ 球数越界 ｜ group=" + rows[i].Group_Key + " ｜ ball_count=" + rows[i].Ball_Count.ToString();
                    return K3D_Pack_Read_Result.Read_Fail_Value;
                }
            }
            // [段7] 读取二进制体并构造（语义校验唯一校验点 = 构造）
            K3D_Group_Type[] group_types = new K3D_Group_Type[rows.Count];
            int cursor = body_start;
            for (int i = 0; i < rows.Count; i = i + 1)
            {
                Group_Row row = rows[i];
                long[] radii = new long[row.Ball_Count];
                for (int b = 0; b < radii.Length; b = b + 1)
                {
                    radii[b] = Read_I32(data, cursor);
                    cursor = cursor + 4;
                }
                K3D_Capsule_Def[] capsules = new K3D_Capsule_Def[row.Capsule_Count];
                for (int c = 0; c < capsules.Length; c = c + 1)
                {
                    int ball_a = Read_U16(data, cursor);
                    int ball_b = Read_U16(data, cursor + 2);
                    cursor = cursor + 4;
                    capsules[c] = new K3D_Capsule_Def(ball_a, ball_b);
                }
                int value_count = row.Frame_Count * row.Ball_Count * 3;
                long[] positions = new long[value_count];
                for (int v = 0; v < positions.Length; v = v + 1)
                {
                    positions[v] = Read_I32(data, cursor);
                    cursor = cursor + 4;
                }
                try
                {
                    group_types[i] = new K3D_Group_Type(
                        row.Group_Key,
                        row.Kind,
                        row.Volume_Collide,
                        row.Collide_Destroy,
                        row.Frame_Count,
                        row.Loop,
                        row.Active_Start_Frame,
                        row.Active_End_Frame,
                        radii,
                        positions,
                        capsules,
                        0);
                }
                catch (Exception ex)
                {
                    error = "烘焙包读取失败 ｜ 构造校验拒绝 ｜ " + ex.Message;
                    return K3D_Pack_Read_Result.Read_Fail_Semantic;
                }
            }
            try
            {
                pack = new K3D_Pack(pack_key, group_types);
            }
            catch (Exception ex)
            {
                error = "烘焙包读取失败 ｜ 构造校验拒绝 ｜ " + ex.Message;
                return K3D_Pack_Read_Result.Read_Fail_Semantic;
            }
            return K3D_Pack_Read_Result.Read_OK;
        }

        /// <summary>
        /// 解析一行组表——序号不连续记 `Read_Fail_Header`，列数 / 数值解析失败记 `Read_Fail_Groups`。
        /// </summary>
        /// <param name="key">行键（组序号）。</param>
        /// <param name="value">行值（| 分隔十段）。</param>
        /// <param name="rows">解析结果集。</param>
        /// <param name="scan_error">首个扫描错误码（仅首次写入）。</param>
        /// <param name="scan_error_text">首个扫描错误文本。</param>
        /// <param name="line_number">行号（1 起，报错用）。</param>
        private static void Parse_Group_Row(string key, string value, List<Group_Row> rows, ref K3D_Pack_Read_Result scan_error, ref string scan_error_text, int line_number)
        {
            int serial;
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out serial) == false || serial < 1)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Header, "组序号不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            if (serial != rows.Count + 1)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Header, "组序号必须从 1 连续 ｜ line=" + line_number.ToString());
                return;
            }
            string[] cells = KRT_Text.Split_Values(value);
            if (cells.Length != Group_Row_Cells)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "组表行应为十段 ｜ line=" + line_number.ToString());
                return;
            }
            Group_Row row = new Group_Row();
            row.Group_Key = cells[0];
            row.Kind = cells[1];
            bool volume_collide;
            if (Try_Parse_Bool(cells[2], out volume_collide) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "体积碰撞标记应为 true/false ｜ line=" + line_number.ToString());
                return;
            }
            row.Volume_Collide = volume_collide;
            bool collide_destroy;
            if (Try_Parse_Bool(cells[3], out collide_destroy) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "碰撞即毁标记应为 true/false ｜ line=" + line_number.ToString());
                return;
            }
            row.Collide_Destroy = collide_destroy;
            if (int.TryParse(cells[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Frame_Count) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "帧数不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            bool loop;
            if (Try_Parse_Bool(cells[5], out loop) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "循环标记应为 true/false ｜ line=" + line_number.ToString());
                return;
            }
            row.Loop = loop;
            if (int.TryParse(cells[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Active_Start_Frame) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "活跃起帧不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            if (int.TryParse(cells[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Active_End_Frame) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "活跃止帧不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            if (int.TryParse(cells[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Ball_Count) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "球数不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            if (int.TryParse(cells[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out row.Capsule_Count) == false)
            {
                Record_Error(ref scan_error, ref scan_error_text, K3D_Pack_Read_Result.Read_Fail_Groups, "胶囊数不可解析 ｜ line=" + line_number.ToString());
                return;
            }
            rows.Add(row);
        }

        /// <summary>
        /// 记录首个扫描错误——后续错误不覆盖（首败即返）。
        /// </summary>
        /// <param name="error_code">首个错误码（当前值）。</param>
        /// <param name="error_text">首个错误文本（当前值）。</param>
        /// <param name="code">本次错误码。</param>
        /// <param name="text">本次错误文本（不带「烘焙包读取失败」前缀）。</param>
        private static void Record_Error(ref K3D_Pack_Read_Result error_code, ref string error_text, K3D_Pack_Read_Result code, string text)
        {
            if (error_code != K3D_Pack_Read_Result.Read_OK)
            {
                return;
            }
            error_code = code;
            error_text = "烘焙包读取失败 ｜ " + text;
        }

        /// <summary>
        /// 标识文本合法性——非空，禁保留字符（`:` `|` `#` ＜ ＞）与空白。
        /// </summary>
        /// <param name="text">待判定文本。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Valid_Key_Text(string text)
        {
            if (string.IsNullOrEmpty(text) == true)
            {
                return false;
            }
            for (int i = 0; i < text.Length; i = i + 1)
            {
                char c = text[i];
                if (c == Format_Keys.Key_Value_Separator)
                {
                    return false;
                }
                if (c == Format_Keys.Value_Separator)
                {
                    return false;
                }
                if (c == Format_Keys.Title_Mark)
                {
                    return false;
                }
                if (c == '<' || c == '>')
                {
                    return false;
                }
                if (char.IsWhiteSpace(c) == true)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 解析布尔文本——只认 `true` / `false`（序数比较）。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="value">输出——解析结果。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Try_Parse_Bool(string text, out bool value)
        {
            value = false;
            if (string.Equals(text, "true", StringComparison.Ordinal) == true)
            {
                value = true;
                return true;
            }
            if (string.Equals(text, "false", StringComparison.Ordinal) == true)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 定位二进制体起点——语义与 `KRT_Map.Find_Binary_Body_Start` 等价。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="header_length">输出——头部文本字节长度（不含标记行）。</param>
        /// <returns>数据体起始偏移；未找到标记返回 −1。</returns>
        private static int Find_Binary_Body_Start(byte[] data, out int header_length)
        {
            header_length = 0;
            for (int i = 0; i + Binary_Tag_Length <= data.Length; i = i + 1)
            {
                if (i > 0 && data[i - 1] != 0x0A)
                {
                    continue;
                }
                if (Match_Binary_Tag(data, i) == false)
                {
                    continue;
                }
                int cursor = i + Binary_Tag_Length;
                if (cursor < data.Length && data[cursor] == 0x0D)
                {
                    cursor = cursor + 1;
                }
                if (cursor < data.Length && data[cursor] == 0x0A)
                {
                    header_length = i;
                    return cursor + 1;
                }
                if (cursor >= data.Length)
                {
                    header_length = i;
                    return cursor;
                }
            }
            return -1;
        }

        /// <summary>
        /// 比较 `#Binary` 标记字节序列。
        /// </summary>
        /// <param name="data">文件全部字节。</param>
        /// <param name="offset">起始偏移。</param>
        /// <returns>命中返回 true。</returns>
        private static bool Match_Binary_Tag(byte[] data, int offset)
        {
            for (int k = 0; k < Binary_Tag_Length; k = k + 1)
            {
                if (data[offset + k] != Binary_Tag[k])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 读 16 位无符号整数（小端）。
        /// </summary>
        /// <param name="data">字节。</param>
        /// <param name="offset">偏移。</param>
        /// <returns>数值。</returns>
        private static int Read_U16(byte[] data, int offset)
        {
            int low = data[offset];
            int high = data[offset + 1];
            return low | (high << 8);
        }

        /// <summary>
        /// 读 32 位有符号整数（小端）。
        /// </summary>
        /// <param name="data">字节。</param>
        /// <param name="offset">偏移。</param>
        /// <returns>数值。</returns>
        private static int Read_I32(byte[] data, int offset)
        {
            int b0 = data[offset];
            int b1 = data[offset + 1];
            int b2 = data[offset + 2];
            int b3 = data[offset + 3];
            return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
        }
    }
}
