using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 编辑器配置——窗口位置尺寸的持久化面（落 `User_Data_Dir/KeelGames/keel_editor/config.txt`，与 keel_console 并列）。
    /// 格式：版本头 + `#Config` 说明段 + 每窗口一段 `#Window`（`Key` / `X` / `Y` / `Width` / `Height`）。
    /// 损坏时出声（<see cref="Last_Error"/>）并按默认位形重建，不静默回落到零坐标。
    /// 🔴 全部文件访问经 `I_File_IO`（IO 单点），本类不出现 `System.IO` 的类型。
    /// </summary>
    public sealed class ED_Editor_Config
    {
        /// <summary>
        /// 编辑器目录名——`KeelGames` 根下的子目录。
        /// </summary>
        private const string Editor_Dir_Name = "keel_editor";

        /// <summary>
        /// 配置文件名。
        /// </summary>
        private const string Config_File_Name = "config.txt";

        /// <summary>
        /// 窗口段键：窗口键。
        /// </summary>
        private const string Key_Field = "Key";

        /// <summary>
        /// 窗口段键：位置 X。
        /// </summary>
        private const string X_Field = "X";

        /// <summary>
        /// 窗口段键：位置 Y。
        /// </summary>
        private const string Y_Field = "Y";

        /// <summary>
        /// 窗口段键：宽度。
        /// </summary>
        private const string Width_Field = "Width";

        /// <summary>
        /// 窗口段键：高度。
        /// </summary>
        private const string Height_Field = "Height";

        /// <summary>
        /// 已记录的窗口位置尺寸——按窗口键索引。
        /// </summary>
        private readonly Dictionary<string, ED_Window_Rect> _window_rects;

        /// <summary>
        /// 最近一次读写的诊断——成功时为空串。
        /// </summary>
        private string _last_error;

        /// <summary>
        /// 配置绑定的文件路径——null 表示默认单点；Load 显式给路径后绑定该路径。
        /// </summary>
        private string? _path;

        /// <summary>
        /// 建立空配置——由 <see cref="Load"/> 读入内容。
        /// </summary>
        public ED_Editor_Config()
        {
            _window_rects = new Dictionary<string, ED_Window_Rect>(StringComparer.Ordinal);
            _last_error = string.Empty;
        }

        /// <summary>
        /// 已记录窗口位置尺寸的条数——全集自证。
        /// </summary>
        public int Window_Rect_Count
        {
            get
            {
                return _window_rects.Count;
            }
        }

        /// <summary>
        /// 最近一次读写的诊断——成功时为空串。
        /// </summary>
        public string Last_Error
        {
            get
            {
                return _last_error;
            }
        }

        /// <summary>
        /// 默认配置路径——`{User_Data_Dir}/KeelGames/keel_editor/config.txt`。
        /// </summary>
        /// <param name="io">文件 IO 服务（用户目录取它的 <see cref="I_File_IO.User_Data_Dir"/>）。</param>
        /// <returns>配置文件绝对路径。</returns>
        public static string Get_Default_Path(I_File_IO io)
        {
            string root = System.IO.Path.Combine(io.User_Data_Dir, Keel_Dirs.Keel_Dir_Root);
            string dir = System.IO.Path.Combine(root, Editor_Dir_Name);
            return System.IO.Path.Combine(dir, Config_File_Name);
        }

        /// <summary>
        /// 查一个窗口的位置尺寸——未记录返回 false。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <param name="rect">输出——位置尺寸；未命中为全零值。</param>
        /// <returns>命中返回 true。</returns>
        public bool Try_Get_Window_Rect(string key, out ED_Window_Rect rect)
        {
            return _window_rects.TryGetValue(key, out rect);
        }

        /// <summary>
        /// 记一个窗口的位置尺寸——同键覆盖。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <param name="rect">位置尺寸。</param>
        public void Set_Window_Rect(string key, ED_Window_Rect rect)
        {
            _window_rects[key] = rect;
        }

        /// <summary>
        /// 读配置——文件不存在即空配置（不算损坏）；内容损坏出声并清空重来。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO` 取得）。</param>
        /// <param name="path">配置文件路径；null 走默认单点（并把绑定路径清零）。</param>
        public void Load(I_File_IO io, string? path = null)
        {
            _last_error = string.Empty;
            _window_rects.Clear();
            _path = path;
            string target;
            if (_path == null)
            {
                target = Get_Default_Path(io);
            }
            else
            {
                target = _path;
            }
            if (io.Exists(target) == false)
            {
                return;
            }
            // [段1] 读取原文——读取失败出声，不留半截配置
            string text;
            try
            {
                text = io.Read_Text(target);
            }
            catch (Exception ex)
            {
                _last_error = "配置读取失败 ｜ " + target + " ｜ " + ex.Message;
                return;
            }
            // [段2] 解析并校验——损坏即清空重来并出声
            string error;
            if (Parse(text, out error) == false)
            {
                _window_rects.Clear();
                _last_error = "配置损坏 ｜ " + target + " ｜ " + error;
            }
        }

        /// <summary>
        /// 写配置——原子覆写，目录不存在即建；写入失败记 <see cref="Last_Error"/>。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="path">配置文件路径；null 用已绑定路径（未绑定走默认单点）。</param>
        public void Save(I_File_IO io, string? path = null)
        {
            if (path != null)
            {
                _path = path;
            }
            string target;
            if (_path == null)
            {
                target = Get_Default_Path(io);
            }
            else
            {
                target = _path;
            }
            string content = Render();
            try
            {
                io.Write_Text(target, content);
            }
            catch (Exception ex)
            {
                _last_error = "配置写入失败 ｜ " + target + " ｜ " + ex.Message;
            }
        }

        /// <summary>
        /// 越界钳回屏内——整窗必须落在屏幕内；屏幕尺寸非正（未知）时跳过并返回 false。
        /// </summary>
        /// <param name="rect">位置尺寸（就地改写）。</param>
        /// <param name="screen_width">屏幕可用宽度。</param>
        /// <param name="screen_height">屏幕可用高度。</param>
        /// <returns>发生了钳制返回 true（出声由调用方做）。</returns>
        public static bool Clamp_Rect(ref ED_Window_Rect rect, int screen_width, int screen_height)
        {
            if (screen_width <= 0 || screen_height <= 0)
            {
                return false;
            }
            bool clamped = false;
            if (rect.Width < 1)
            {
                rect.Width = 1;
                clamped = true;
            }
            if (rect.Height < 1)
            {
                rect.Height = 1;
                clamped = true;
            }
            if (rect.Width > screen_width)
            {
                rect.Width = screen_width;
                clamped = true;
            }
            if (rect.Height > screen_height)
            {
                rect.Height = screen_height;
                clamped = true;
            }
            if (rect.X < 0)
            {
                rect.X = 0;
                clamped = true;
            }
            if (rect.Y < 0)
            {
                rect.Y = 0;
                clamped = true;
            }
            int max_x = screen_width - rect.Width;
            int max_y = screen_height - rect.Height;
            if (rect.X > max_x)
            {
                rect.X = max_x;
                clamped = true;
            }
            if (rect.Y > max_y)
            {
                rect.Y = max_y;
                clamped = true;
            }
            return clamped;
        }

        /// <summary>
        /// 解析配置全文——一个窗口一段 `#Window`，段内 KV 逐键赋值；任一结构错误即整份判损。
        /// </summary>
        /// <param name="text">配置正文。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>解析成功返回 true。</returns>
        private bool Parse(string text, out string error)
        {
            error = string.Empty;
            string[] lines = text.Split('\n');
            bool in_window = false;
            string key = string.Empty;
            int x = 0;
            int y = 0;
            int width = 0;
            int height = 0;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0)
                {
                    continue;
                }
                // [段1] 段边界——先结算在途窗口，再判是否进入窗口段
                if (line[0] == Format_Keys.Title_Mark)
                {
                    if (in_window == true)
                    {
                        if (Close_Window_Record(key, x, y, width, height, out error) == false)
                        {
                            return false;
                        }
                    }
                    string section = line.Substring(1).Trim();
                    in_window = string.Equals(section, Format_Keys.Title_Window, StringComparison.Ordinal);
                    key = string.Empty;
                    x = 0;
                    y = 0;
                    width = 0;
                    height = 0;
                    continue;
                }
                int separator = line.IndexOf(Format_Keys.Key_Value_Separator);
                if (separator <= 0)
                {
                    error = "第 " + (i + 1).ToString(CultureInfo.InvariantCulture) + " 行不是 KV 行 ｜ " + line;
                    return false;
                }
                string field = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                if (in_window == false)
                {
                    continue;
                }
                // [段2] 窗口段内逐键赋值——数值非法即整份判损
                if (string.Equals(field, Key_Field, StringComparison.Ordinal) == true)
                {
                    key = value;
                }
                else if (string.Equals(field, X_Field, StringComparison.Ordinal) == true)
                {
                    if (Try_Parse_Int(value, out x) == false)
                    {
                        error = "窗口 " + key + " 的 X 非法 ｜ " + value;
                        return false;
                    }
                }
                else if (string.Equals(field, Y_Field, StringComparison.Ordinal) == true)
                {
                    if (Try_Parse_Int(value, out y) == false)
                    {
                        error = "窗口 " + key + " 的 Y 非法 ｜ " + value;
                        return false;
                    }
                }
                else if (string.Equals(field, Width_Field, StringComparison.Ordinal) == true)
                {
                    if (Try_Parse_Int(value, out width) == false)
                    {
                        error = "窗口 " + key + " 的 Width 非法 ｜ " + value;
                        return false;
                    }
                }
                else if (string.Equals(field, Height_Field, StringComparison.Ordinal) == true)
                {
                    if (Try_Parse_Int(value, out height) == false)
                    {
                        error = "窗口 " + key + " 的 Height 非法 ｜ " + value;
                        return false;
                    }
                }
            }
            if (in_window == true)
            {
                if (Close_Window_Record(key, x, y, width, height, out error) == false)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// 结算一个窗口段——键非空且尺寸为正才收，否则判损。
        /// </summary>
        /// <param name="key">窗口键。</param>
        /// <param name="x">位置 X。</param>
        /// <param name="y">位置 Y。</param>
        /// <param name="width">宽度。</param>
        /// <param name="height">高度。</param>
        /// <param name="error">失败原因；成功时为空串。</param>
        /// <returns>合法返回 true。</returns>
        private bool Close_Window_Record(string key, int x, int y, int width, int height, out string error)
        {
            error = string.Empty;
            if (key.Length == 0)
            {
                error = "窗口段缺 Key";
                return false;
            }
            if (width <= 0 || height <= 0)
            {
                error = "窗口尺寸非法 ｜ " + key;
                return false;
            }
            ED_Window_Rect rect = new ED_Window_Rect();
            rect.X = x;
            rect.Y = y;
            rect.Width = width;
            rect.Height = height;
            _window_rects[key] = rect;
            return true;
        }

        /// <summary>
        /// 解析整数——严格十进制，非数字返回 false。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="parsed">输出——解析结果；失败为 0。</param>
        /// <returns>解析成功返回 true。</returns>
        private static bool Try_Parse_Int(string value, out int parsed)
        {
            parsed = 0;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
        }

        /// <summary>
        /// 渲染配置全文——窗口条目按键升序，输出确定（同内容同文本）。
        /// </summary>
        /// <returns>配置正文。</returns>
        private string Render()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Format_Keys.Title_Mark).Append(Format_Keys.Version_Head).Append(Format_Keys.Line_End);
            builder.Append(Format_Keys.Protocol_Key).Append(Format_Keys.Key_Value_Separator).Append(KRT_Text.Protocol_Text).Append(Format_Keys.Line_End);
            builder.Append(Format_Keys.Kind_Key).Append(Format_Keys.Key_Value_Separator).Append(Format_Keys.Kind_Editor_Config).Append(Format_Keys.Line_End);
            builder.Append(Format_Keys.Title_Mark).Append(Format_Keys.Title_Config).Append(Format_Keys.Line_End);
            builder.Append(Format_Keys.Note_Key).Append(Format_Keys.Key_Value_Separator).Append("本文件由 editor 读写，手工修改后重启 GUI 生效").Append(Format_Keys.Line_End);
            List<string> keys = new List<string>(_window_rects.Keys);
            keys.Sort(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i = i + 1)
            {
                ED_Window_Rect rect = _window_rects[keys[i]];
                builder.Append(Format_Keys.Title_Mark).Append(Format_Keys.Title_Window).Append(Format_Keys.Line_End);
                builder.Append(Key_Field).Append(Format_Keys.Key_Value_Separator).Append(keys[i]).Append(Format_Keys.Line_End);
                builder.Append(X_Field).Append(Format_Keys.Key_Value_Separator).Append(rect.X.ToString(CultureInfo.InvariantCulture)).Append(Format_Keys.Line_End);
                builder.Append(Y_Field).Append(Format_Keys.Key_Value_Separator).Append(rect.Y.ToString(CultureInfo.InvariantCulture)).Append(Format_Keys.Line_End);
                builder.Append(Width_Field).Append(Format_Keys.Key_Value_Separator).Append(rect.Width.ToString(CultureInfo.InvariantCulture)).Append(Format_Keys.Line_End);
                builder.Append(Height_Field).Append(Format_Keys.Key_Value_Separator).Append(rect.Height.ToString(CultureInfo.InvariantCulture)).Append(Format_Keys.Line_End);
            }
            return builder.ToString();
        }
    }
}
