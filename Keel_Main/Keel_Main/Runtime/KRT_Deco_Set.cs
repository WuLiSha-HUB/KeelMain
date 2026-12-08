using System;
using System.Collections.Generic;
using System.Text;

namespace Keel_Main
{
    /// <summary>
    /// 装饰物集合实现——`Kind:Deco_Set` 文件的解析结果（数据三类划分的「静态」层）。
    /// 逻辑层零消费：不进快照、不参与碰撞与任何判定；由外观层与编辑器经运行环境读取。
    /// 类型表不在此文件——deco 类型住在实体数据集的统一类型表（`docs/entity-set.md` §七）。
    /// 🔴 解析严格：任一校验失败整包拒绝（不跳过坏行、不猜不补），失败原因记 `Last_Error` 并出声。
    /// </summary>
    public sealed class KRT_Deco_Set : I_Deco_Set
    {
        /// <summary>
        /// 单条实例的字节数——文件体长度必须被它整除。
        /// </summary>
        public const int Instance_Bytes = 18;

        /// <summary>
        /// 二进制段标记的字节长度（`#Binary` + 换行）。
        /// </summary>
        private const int Binary_Tag_Length = 8;

        /// <summary>
        /// 实例表——文件内顺序即绘制顺序。
        /// </summary>
        private readonly List<Deco_Instance> _instances;

        /// <summary>
        /// 最近一次失败原因——未绑定日志时供调用方读取。
        /// </summary>
        private string _last_error;

        /// <summary>
        /// 出声出口——延迟绑定：会话建立后由运行环境注入。
        /// </summary>
        private I_Log? _log;

        /// <summary>
        /// 构造一份已解析的集合——只允许 <see cref="Load"/> 走通校验后调用。
        /// </summary>
        /// <param name="instances">实例表。</param>
        private KRT_Deco_Set(List<Deco_Instance> instances)
        {
            _instances = instances;
            _last_error = string.Empty;
            _log = null;
        }

        /// <summary>
        /// 建立空集合——未装载装饰物时的占位（场景仍可跑，只是没有装饰物）。
        /// </summary>
        /// <returns>空集合。</returns>
        public static KRT_Deco_Set Create_Empty()
        {
            return new KRT_Deco_Set(new List<Deco_Instance>());
        }

        /// <summary>
        /// 解析一份装饰物文件内容——全量校验通过才返回集合。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <param name="path">文件路径（仅用于出声）。</param>
        /// <param name="log">日志出口；可为 null。</param>
        /// <param name="error">失败原因（成功时为空串）。</param>
        /// <returns>集合；失败返回 null。</returns>
        public static KRT_Deco_Set? Load(byte[] data, string path, I_Log? log, out string error)
        {
            KRT_Deco_Set probe = new KRT_Deco_Set(new List<Deco_Instance>());
            probe._log = log;
            KRT_Deco_Set? result = probe.Parse(data, path);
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
        /// 实例数。
        /// </summary>
        public int Count
        {
            get
            {
                return _instances.Count;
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
        /// 按序号取实例——越界返回 null。
        /// </summary>
        /// <param name="index">实例序号（0 起）。</param>
        /// <returns>实例；越界为 null。</returns>
        public Deco_Instance? Get_Instance(int index)
        {
            if (index < 0 || index >= _instances.Count)
            {
                return null;
            }
            return _instances[index];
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
                _log.Log_Write(level, "KRT_Deco_Set", message);
            }
        }

        /// <summary>
        /// 解析实现——借用实例承载出声出口，成功时构造真正的实例返回。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <param name="path">文件路径。</param>
        /// <returns>集合；失败为 null。</returns>
        private KRT_Deco_Set? Parse(byte[] data, string path)
        {
            int tag_start = Find_Binary_Tag(data);
            if (tag_start < 0)
            {
                Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 缺少二进制段标记 ｜ path=" + path);
                return null;
            }
            string header;
            try
            {
                header = Encoding.UTF8.GetString(data, 0, tag_start);
            }
            catch (Exception ex)
            {
                Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 头部解码异常 ｜ path=" + path + " ｜ " + ex.Message);
                return null;
            }
            string protocol = string.Empty;
            string kind = string.Empty;
            bool legacy_types = false;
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
                    if (string.Equals(title, Format_Keys.Title_Deco_Types, StringComparison.Ordinal) == true)
                    {
                        legacy_types = true;
                    }
                    continue;
                }
                string key;
                string value;
                if (KRT_Text.Try_Split_Key_Value(line, out key, out value) == false)
                {
                    Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 行无键值分隔 ｜ path=" + path + " ｜ line=" + (i + 1));
                    return null;
                }
                if (string.Equals(section, Format_Keys.Version_Head, StringComparison.Ordinal) == false)
                {
                    continue;
                }
                if (string.Equals(key, Format_Keys.Protocol_Key, StringComparison.Ordinal) == true)
                {
                    protocol = value;
                }
                if (string.Equals(key, Format_Keys.Kind_Key, StringComparison.Ordinal) == true)
                {
                    kind = value;
                }
            }
            if (string.Equals(kind, Format_Keys.Kind_Deco_Set, StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 载体种类不符 ｜ path=" + path + " ｜ kind=" + kind);
                return null;
            }
            string expected_major = KRT_Text.Get_Major(KRT_Text.Protocol_Text);
            string actual_major = KRT_Text.Get_Major(protocol);
            if (string.Equals(expected_major, actual_major, StringComparison.Ordinal) == false)
            {
                Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 协议不兼容 ｜ path=" + path + " ｜ 期望=" + expected_major + " ｜ 实得=" + actual_major);
                return null;
            }
            if (legacy_types == true)
            {
                Report(Log_Levels.Log_Level_Warn, "装饰物类型段已迁移 ｜ 文件仍含 #Deco_Types（按忽略处理）｜ path=" + path + " ｜ 类型表见实体数据集");
            }
            int body_start = tag_start + Binary_Tag_Length;
            int body_length = data.Length - body_start;
            if (body_length < 0 || (body_length % Instance_Bytes) != 0)
            {
                Report(Log_Levels.Log_Level_Err, "装饰物加载失败 ｜ 实例体长度不是 " + Instance_Bytes + " 的整数倍 ｜ path=" + path + " ｜ 长度=" + body_length);
                return null;
            }
            int count = body_length / Instance_Bytes;
            List<Deco_Instance> instances = new List<Deco_Instance>(count);
            for (int i = 0; i < count; i = i + 1)
            {
                int at = body_start + i * Instance_Bytes;
                Deco_Instance instance = new Deco_Instance(
                    Read_U16(data, at),
                    Read_I32(data, at + 2),
                    Read_I32(data, at + 6),
                    Read_I32(data, at + 10),
                    Read_U16(data, at + 14),
                    Read_U16(data, at + 16));
                instances.Add(instance);
            }
            KRT_Deco_Set result = new KRT_Deco_Set(instances);
            result._log = _log;
            result._last_error = _last_error;
            return result;
        }

        /// <summary>
        /// 定位二进制段标记的起点——未找到返回 -1。
        /// 语义与 `KRT_Map.Find_Binary_Body_Start` 等价；两处合并到 `KRT_Text` 的时机
        /// = 下一次改 `KRT_Map` 时（届时一并回归地图装载测试）。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点偏移；未找到为 -1。</returns>
        private static int Find_Binary_Tag(byte[] data)
        {
            byte[] tag = Encoding.UTF8.GetBytes(Format_Keys.Title_Mark + Format_Keys.Title_Binary + Format_Keys.Line_End);
            int limit = data.Length - tag.Length;
            for (int i = 0; i <= limit; i = i + 1)
            {
                bool hit = true;
                for (int k = 0; k < tag.Length; k = k + 1)
                {
                    if (data[i + k] != tag[k])
                    {
                        hit = false;
                        break;
                    }
                }
                if (hit == true)
                {
                    return i;
                }
            }
            return -1;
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
