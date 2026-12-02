using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 帧回读实现——把录像的 frames.txt 还原成帧序列，供复原与回放使用。
    /// 与帧落盘共用同一份格式规范（禁双份规则）；稀疏规则的逆运算：跳空的帧号按空帧补齐。
    /// 只读不写；路径经 I_File_IO（IO 单点），不直引 System.IO 的文件族。
    /// </summary>
    public sealed class K_Frame_Reader : I_Frame_Reader
    {
        /// <summary>
        /// 帧数据文件名——与落盘侧同源常量名。
        /// </summary>
        private const string Frame_File_Name = "frames.txt";

        /// <summary>
        /// 文件 IO。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 构造帧回读器——生产用真实 IO。
        /// </summary>
        public K_Frame_Reader() : this(new KRT_File_IO())
        {
        }

        /// <summary>
        /// 构造帧回读器（IO 注入版）——测试用，注入内存替身。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        internal K_Frame_Reader(I_File_IO file_io)
        {
            _file_io = file_io;
        }

        /// <summary>
        /// 读取录像的帧序列——自第 0 帧起，缺失的帧号按空帧补齐。
        /// </summary>
        /// <param name="dir_path">运行目录（含 frames.txt）。</param>
        /// <param name="rows">帧序列；下标即帧号，长度为「终帧号 + 1」。</param>
        /// <returns>读取结果；失败时不写出 rows。</returns>
        public Frame_Read_Result Read_Frames(string dir_path, out Frame_Row[] rows)
        {
            rows = Array.Empty<Frame_Row>();
            if (string.IsNullOrEmpty(dir_path) == true)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            string path = Path.Combine(dir_path, Frame_File_Name);
            if (_file_io.Exists(path) == false)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            string text;
            try
            {
                text = _file_io.Read_Text(path);
            }
            catch (Exception)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            if (string.IsNullOrEmpty(text) == true)
            {
                return Frame_Read_Result.Read_Fail_Format;
            }
            List<Frame_Row> frames = new List<Frame_Row>();
            List<int> frame_numbers = new List<int>();
            string[] lines = text.Split(Format_Keys.Line_End);
            string section = string.Empty;
            string protocol = string.Empty;
            int last_frame = -1;
            Frame_Row current = default(Frame_Row);
            bool in_frame = false;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == Format_Keys.Title_Mark)
                {
                    string title = line.Substring(1);
                    int frame_no;
                    if (int.TryParse(title, NumberStyles.Integer, CultureInfo.InvariantCulture, out frame_no) == true)
                    {
                        if (in_frame == true)
                        {
                            frames.Add(current);
                            frame_numbers.Add(last_frame);
                        }
                        if (frame_no <= last_frame)
                        {
                            return Frame_Read_Result.Read_Fail_Order;
                        }
                        last_frame = frame_no;
                        current = default(Frame_Row);
                        in_frame = true;
                        section = string.Empty;
                        continue;
                    }
                    section = title;
                    continue;
                }
                int separator = line.IndexOf(Format_Keys.Key_Value_Separator);
                if (separator <= 0)
                {
                    return Frame_Read_Result.Read_Fail_Format;
                }
                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == true)
                {
                    if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                    {
                        protocol = value;
                    }
                    continue;
                }
                if (in_frame == false)
                {
                    continue;
                }
                if (string.Equals(key, Format_Keys.Slot_Key, StringComparison.Ordinal) == true)
                {
                    if (Try_Fill_Slot(ref current, value) == false)
                    {
                        return Frame_Read_Result.Read_Fail_Format;
                    }
                    continue;
                }
                if (string.Equals(key, Format_Keys.Axis_Key, StringComparison.Ordinal) == true)
                {
                    if (Try_Fill_Axis(ref current, value) == false)
                    {
                        return Frame_Read_Result.Read_Fail_Format;
                    }
                    continue;
                }
            }
            if (in_frame == true)
            {
                frames.Add(current);
                frame_numbers.Add(last_frame);
            }
            if (protocol.Length == 0)
            {
                return Frame_Read_Result.Read_Fail_Format;
            }
            if (string.Equals(KRT_Text.Get_Major(protocol), KRT_Text.Get_Major(KRT_Text.Protocol_Text), StringComparison.Ordinal) == false)
            {
                return Frame_Read_Result.Read_Fail_Protocol;
            }
            if (last_frame < 0)
            {
                rows = Array.Empty<Frame_Row>();
                return Frame_Read_Result.Read_OK;
            }
            Frame_Row[] result = new Frame_Row[last_frame + 1];
            for (int i = 0; i < frames.Count; i = i + 1)
            {
                result[frame_numbers[i]] = frames[i];
            }
            rows = result;
            return Frame_Read_Result.Read_OK;
        }

        /// <summary>
        /// 把一条槽行填进当前帧——形态「下标|Owner|Op|Arg_1|Arg_2」。
        /// </summary>
        /// <param name="row">目标帧。</param>
        /// <param name="value">槽行值面。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Fill_Slot(ref Frame_Row row, string value)
        {
            string[] parts = value.Split(Format_Keys.Value_Separator);
            if (parts.Length != 5)
            {
                return false;
            }
            int index;
            int owner;
            int op;
            int arg_1;
            int arg_2;
            if (Try_Parse_Int(parts[0], out index) == false || Try_Parse_Int(parts[1], out owner) == false
                || Try_Parse_Int(parts[2], out op) == false || Try_Parse_Int(parts[3], out arg_1) == false
                || Try_Parse_Int(parts[4], out arg_2) == false)
            {
                return false;
            }
            if (index < 0 || index >= Frame_Row.Slot_Max)
            {
                return false;
            }
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = owner;
            slot.Op = op;
            slot.Arg_1 = arg_1;
            slot.Arg_2 = arg_2;
            row.Slots[index] = slot;
            if (row.Slot_Count < index + 1)
            {
                row.Slot_Count = index + 1;
            }
            return true;
        }

        /// <summary>
        /// 把一条轴行填进当前帧——形态「下标|值」。
        /// </summary>
        /// <param name="row">目标帧。</param>
        /// <param name="value">轴行值面。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Fill_Axis(ref Frame_Row row, string value)
        {
            string[] parts = value.Split(Format_Keys.Value_Separator);
            if (parts.Length != 2)
            {
                return false;
            }
            int index;
            int axis_value;
            if (Try_Parse_Int(parts[0], out index) == false || Try_Parse_Int(parts[1], out axis_value) == false)
            {
                return false;
            }
            if (index < 0 || index >= Frame_Row.Axis_Slot_Count)
            {
                return false;
            }
            row.Axis[index] = axis_value;
            return true;
        }

        /// <summary>
        /// 按不变文化解析整数。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <param name="value">输出值。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Parse_Int(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
        /// <summary>
        /// 读取一份状态快照文件——按帧号定位 snapshot_&lt;帧号&gt;.txt，返回文件全文。
        /// 起点包（装配完成态）的帧号为 -1。
        /// </summary>
        /// <param name="dir_path">运行目录。</param>
        /// <param name="frame_index">快照帧号。</param>
        /// <param name="snapshot_text">快照文件全文；失败时不写出。</param>
        /// <returns>读取结果（缺失 / 格式非法 / 成功）。</returns>
        public Frame_Read_Result Read_Snapshot(string dir_path, int frame_index, out string snapshot_text)
        {
            snapshot_text = string.Empty;
            if (string.IsNullOrEmpty(dir_path) == true)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            string path = Path.Combine(dir_path, Snapshot_File_Name(frame_index));
            if (_file_io.Exists(path) == false)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            try
            {
                snapshot_text = _file_io.Read_Text(path);
            }
            catch (Exception)
            {
                return Frame_Read_Result.Read_Fail_Missing;
            }
            if (string.IsNullOrEmpty(snapshot_text) == true)
            {
                return Frame_Read_Result.Read_Fail_Format;
            }
            return Frame_Read_Result.Read_OK;
        }
        /// <summary>
        /// 快照文件名——snapshot_&lt;帧号&gt;.txt。
        /// </summary>
        /// <param name="frame_index">帧号。</param>
        /// <returns>文件名。</returns>
        private static string Snapshot_File_Name(int frame_index)
        {
            return "snapshot_" + frame_index.ToString(CultureInfo.InvariantCulture) + ".txt";
        }
    }
}
