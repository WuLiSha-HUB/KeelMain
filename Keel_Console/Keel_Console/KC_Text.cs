using System;

namespace Keel_Console
{
    /// <summary>
    /// console 侧序列化格式常量与行解析助手。
    /// console 不引 Keel 工程，故按既有先例在本侧复述一份——格式本体 → design-persist.md。
    /// </summary>
    internal static class KC_Text
    {
        /// <summary>
        /// 标题标识符——行首为该字符即标题行（整行一个 Key）。
        /// </summary>
        public const char Title_Mark = '#';

        /// <summary>
        /// KV 边界——首个该字符切分键与值。
        /// </summary>
        public const char Key_Value_Separator = ':';

        /// <summary>
        /// 多值分隔——一个字段承载多值时的分隔符。
        /// </summary>
        public const char Value_Separator = '|';

        /// <summary>
        /// 版本头标题名。
        /// </summary>
        public const string Version_Head = "Keel";

        /// <summary>
        /// 版本头键：协议版本。
        /// </summary>
        public const string Protocol_Key = "Protocol";

        /// <summary>
        /// 版本头键：载体种类。
        /// </summary>
        public const string Kind_Key = "Kind";
        /// <summary>
        /// 协议版本值——console 侧复述（不引 Keel 工程）；**Tree 协议升版时须同步本值**。
        /// </summary>
        public const string Protocol_Value = "0.20";
        /// <summary>
        /// 载体种类：console 配置。
        /// </summary>
        public const string Kind_Console_Config = "Console_Config";
        /// <summary>
        /// 标题名：console 配置段。
        /// </summary>
        public const string Title_Config = "Config";

        /// <summary>
        /// 标题名：观测实例卡。
        /// </summary>
        public const string Title_Card = "Card";

        /// <summary>
        /// 标题名：日志段。
        /// </summary>
        public const string Title_Log = "Log";

        /// <summary>
        /// 标题名：指令注册表段（Core Info 第三段）。
        /// </summary>
        public const string Title_Commands = "Commands";

        /// <summary>
        /// 键名：指令注册表条目数。
        /// </summary>
        public const string Cmd_Count_Key = "Cmd_Count";

        /// <summary>
        /// 键名：指令注册表条目行（`Op|Unit_ID|Unit_Name`）。
        /// </summary>
        public const string Cmd_Key = "Cmd";

        /// <summary>
        /// 标题名：画面帧头段。
        /// </summary>
        public const string Title_Frame = "Frame";

        /// <summary>
        /// 键名：画面帧头段的帧号。
        /// </summary>
        public const string Frame_Index_Key = "Frame_Index";

        /// <summary>
        /// 标题名：状态段。
        /// </summary>
        public const string Title_Status = "Status";

        /// <summary>
        /// 标题名：结果回执段。
        /// </summary>
        public const string Title_Result = "Result";

        /// <summary>
        /// 标题名：应答结束哨兵。
        /// </summary>
        public const string Title_End = "End";

        /// <summary>
        /// 键名：进程 ID。
        /// </summary>
        public const string Pid_Key = "Pid";

        /// <summary>
        /// 键名：进程名。
        /// </summary>
        public const string Process_Name_Key = "Process_Name";

        /// <summary>
        /// 键名：进程启动时刻（Unix 毫秒）。
        /// </summary>
        public const string Start_Time_Ms_Key = "Start_Time_Ms";

        /// <summary>
        /// 键名：通道地址。
        /// </summary>
        public const string Pipe_Name_Key = "Pipe_Name";

        /// <summary>
        /// 键名：日志条目数（日志段）。
        /// </summary>
        public const string Entry_Count_Key = "Entry_Count";

        /// <summary>
        /// 键名：详细模式开关（状态段）。
        /// </summary>
        public const string Debug_Key = "Debug";

        /// <summary>
        /// 键名：结果状态（结果段）。
        /// </summary>
        public const string Status_Key = "Status";

        /// <summary>
        /// 键名：结果细节（结果段）。
        /// </summary>
        public const string Detail_Key = "Detail";

        /// <summary>
        /// 判断一行是否为标题行——行首为标题标识符。
        /// </summary>
        /// <param name="line">原始行（未剪裁）。</param>
        /// <returns>是标题行返回 true。</returns>
        public static bool Is_Title(string line)
        {
            if (string.IsNullOrEmpty(line) == true)
            {
                return false;
            }
            return line[0] == Title_Mark;
        }

        /// <summary>
        /// 取标题行的标题名——去掉行首全部标题标识符后剪裁。
        /// </summary>
        /// <param name="line">标题行（未剪裁）。</param>
        /// <returns>标题名。</returns>
        public static string Title_Name(string line)
        {
            if (string.IsNullOrEmpty(line) == true)
            {
                return string.Empty;
            }
            int index = 0;
            int length = line.Length;
            while (index < length && line[index] == Title_Mark)
            {
                index = index + 1;
            }
            return line.Substring(index).Trim();
        }

        /// <summary>
        /// 切分一条 KV 行——按首个 KV 边界切分；非 KV 行（标题行 / 空行 / 无分隔符）返回 false。
        /// </summary>
        /// <param name="line">原始行。</param>
        /// <param name="key">键（剪裁后）。</param>
        /// <param name="value">值（剪裁后）。</param>
        /// <returns>解析成功返回 true。</returns>
        public static bool Try_Parse_Kv(string line, out string key, out string value)
        {
            key = string.Empty;
            value = string.Empty;
            if (string.IsNullOrEmpty(line) == true)
            {
                return false;
            }
            if (line[0] == Title_Mark)
            {
                return false;
            }
            int index = line.IndexOf(Key_Value_Separator);
            if (index <= 0)
            {
                return false;
            }
            key = line.Substring(0, index).Trim();
            value = line.Substring(index + 1).Trim();
            return key.Length > 0;
        }

        /// <summary>
        /// 解析布尔值——<c>true</c> / <c>false</c>（不区分大小写）有效。
        /// </summary>
        /// <param name="value">原值。</param>
        /// <param name="result">解析结果。</param>
        /// <returns>解析成功返回 true。</returns>
        public static bool Try_Parse_Bool(string value, out bool result)
        {
            result = false;
            if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) == true)
            {
                result = true;
                return true;
            }
            if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) == true)
            {
                result = false;
                return true;
            }
            return false;
        }
    }
}
