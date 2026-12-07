using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TG_View
{
    /// <summary>
    /// 装饰物类型——一条类型行的解析结果。资产键本期留位、不加载，渲染按半径 / 高度画虚影圆柱。
    /// </summary>
    public sealed class TG_View_Deco_Type
    {
        /// <summary>
        /// 类型编号——实例行按它引用类型。
        /// </summary>
        public int Type_Id;

        /// <summary>
        /// 类型键——语义标识。
        /// </summary>
        public string Key = string.Empty;

        /// <summary>
        /// 资产键——本期留位，真实美术接入时据此换模型。
        /// </summary>
        public string Asset = string.Empty;

        /// <summary>
        /// 半径（千分位定点）——虚影圆柱的粗细。
        /// </summary>
        public int Radius;

        /// <summary>
        /// 高度（千分位定点）——虚影圆柱的高。
        /// </summary>
        public int Height;

        /// <summary>
        /// 配色编号——占位渲染用，真实资产接入后不再使用。
        /// </summary>
        public int Color_Id;
    }

    /// <summary>
    /// 装饰物实例——一条实例行的解析结果，坐标一律世界坐标千分位定点。
    /// </summary>
    public sealed class TG_View_Deco_Instance
    {
        /// <summary>
        /// 类型编号。
        /// </summary>
        public int Type_Id;

        /// <summary>
        /// 世界 X（千分位定点）。
        /// </summary>
        public int X;

        /// <summary>
        /// 世界 Y（千分位定点）。
        /// </summary>
        public int Y;

        /// <summary>
        /// 世界 Z（千分位定点）。
        /// </summary>
        public int Z;

        /// <summary>
        /// 朝向（千分位定点，弧度制）。
        /// </summary>
        public int Yaw;

        /// <summary>
        /// 缩放（千分位定点，1000 = 原尺寸）。
        /// </summary>
        public int Scale;
    }

    /// <summary>
    /// 装饰物集合——类型表 + 实例表；仅外观层消费，逻辑层不认识它。
    /// </summary>
    public sealed class TG_View_Deco_Set
    {
        /// <summary>
        /// 类型表——下标即列表序号，按类型编号查。
        /// </summary>
        public List<TG_View_Deco_Type> Types = new List<TG_View_Deco_Type>();

        /// <summary>
        /// 实例表——文件内顺序即绘制顺序。
        /// </summary>
        public List<TG_View_Deco_Instance> Instances = new List<TG_View_Deco_Instance>();

        /// <summary>
        /// 按类型编号取类型——未命中返回 null。
        /// </summary>
        /// <param name="type_id">类型编号。</param>
        /// <returns>类型；未命中为 null。</returns>
        public TG_View_Deco_Type? Find_Type(int type_id)
        {
            for (int i = 0; i < Types.Count; i = i + 1)
            {
                if (Types[i].Type_Id == type_id)
                {
                    return Types[i];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// 装饰物读取器——`Kind:Deco_Set` 文件的外观层解析器。
    /// 本类自持解析，不引 Keel、不借逻辑层的加载链：装饰物是纯外观数据，逻辑层不知道它存在。
    /// 文件形态与 `TG_Deco_Export` 一一对应：ASCII 头（版本头 / `#Deco` / `#Deco_Types`）+ `#Binary` 行 + 18 字节定长实例体。
    /// </summary>
    public static class TG_View_Deco_Reader
    {
        /// <summary>
        /// 单条实例的字节数——文件体长度必须被它整除。
        /// </summary>
        public const int Instance_Bytes = 18;

        /// <summary>
        /// 装饰物文件名——与逻辑层导出侧同值（装配期由宿主生成）。
        /// </summary>
        public const string Deco_File_Name = "deco_base.bin";

        /// <summary>
        /// 数据目录名——仓库根下的 `Data/`。
        /// </summary>
        public const string Data_Dir_Name = "Data";

        /// <summary>
        /// 自可执行目录向上溯的层数上限。
        /// </summary>
        public const int Upward_Limit = 10;

        /// <summary>
        /// 二进制段标记。
        /// </summary>
        private const string Binary_Tag = "#Binary\n";

        /// <summary>
        /// 段标题。
        /// </summary>
        private const string Types_Head = "#Deco_Types";

        /// <summary>
        /// 读默认位置的装饰物文件——文件不存在返回空集合（场景仍可跑，只是没有装饰物）。
        /// </summary>
        /// <returns>装饰物集合。</returns>
        public static TG_View_Deco_Set Load_Default()
        {
            string path = Get_Default_Path();
            return Load(path);
        }

        /// <summary>
        /// 默认装饰物文件绝对路径——自可执行目录上溯找 `Data/`。
        /// </summary>
        /// <returns>绝对路径。</returns>
        public static string Get_Default_Path()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, Data_Dir_Name);
                if (Directory.Exists(candidate) == true)
                {
                    return Path.Combine(candidate, Deco_File_Name);
                }
                string parent = Get_Parent(dir);
                if (parent.Length == 0)
                {
                    break;
                }
                dir = parent;
            }
            return Path.Combine(AppContext.BaseDirectory, Data_Dir_Name, Deco_File_Name);
        }

        /// <summary>
        /// 读一个装饰物文件——任一形态不合法即返回已解析到的部分并跳过坏行，不抛异常。
        /// </summary>
        /// <param name="path">文件绝对路径。</param>
        /// <returns>装饰物集合（可能为空）。</returns>
        public static TG_View_Deco_Set Load(string path)
        {
            TG_View_Deco_Set set = new TG_View_Deco_Set();
            if (File.Exists(path) == false)
            {
                return set;
            }
            byte[] data = File.ReadAllBytes(path);
            int header_length = Find_Binary_Tag(data);
            if (header_length < 0)
            {
                return set;
            }
            string header = Encoding.UTF8.GetString(data, 0, header_length);
            Parse_Header(header, set);
            Parse_Body(data, header_length + Binary_Tag.Length, set);
            return set;
        }

        /// <summary>
        /// 找二进制段标记的结束偏移——返回标记起点；未找到返回 -1。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <returns>标记起点偏移。</returns>
        private static int Find_Binary_Tag(byte[] data)
        {
            byte[] tag = Encoding.UTF8.GetBytes(Binary_Tag);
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
        /// 解析头文本——只取 `#Deco_Types` 段；其它段一律忽略。
        /// </summary>
        /// <param name="header">头文本。</param>
        /// <param name="set">输出集合。</param>
        private static void Parse_Header(string header, TG_View_Deco_Set set)
        {
            string[] lines = header.Split('\n');
            bool in_types = false;
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                if (line[0] == '#')
                {
                    in_types = string.Equals(line, Types_Head, StringComparison.Ordinal);
                    continue;
                }
                if (in_types == false)
                {
                    continue;
                }
                TG_View_Deco_Type? type = Parse_Type_Line(line);
                if (type != null)
                {
                    set.Types.Add(type);
                }
            }
        }

        /// <summary>
        /// 解析一条类型行——形态 `<编号>:<键>|<资产>|<半径>|<高度>|<配色>`。
        /// </summary>
        /// <param name="line">行文本。</param>
        /// <returns>类型；形态不合法为 null。</returns>
        private static TG_View_Deco_Type? Parse_Type_Line(string line)
        {
            int colon = line.IndexOf(':');
            if (colon <= 0)
            {
                return null;
            }
            string[] parts = line.Substring(colon + 1).Split('|');
            if (parts.Length < 5)
            {
                return null;
            }
            int type_id = 0;
            if (int.TryParse(line.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out type_id) == false)
            {
                return null;
            }
            TG_View_Deco_Type type = new TG_View_Deco_Type();
            type.Type_Id = type_id;
            type.Key = parts[0];
            type.Asset = parts[1];
            type.Radius = Parse_Int(parts[2]);
            type.Height = Parse_Int(parts[3]);
            type.Color_Id = Parse_Int(parts[4]);
            return type;
        }

        /// <summary>
        /// 解析实例体——每 18 字节一条，尾部不足一条即丢弃。
        /// </summary>
        /// <param name="data">文件字节。</param>
        /// <param name="offset">实例体起点。</param>
        /// <param name="set">输出集合。</param>
        private static void Parse_Body(byte[] data, int offset, TG_View_Deco_Set set)
        {
            int count = (data.Length - offset) / Instance_Bytes;
            for (int i = 0; i < count; i = i + 1)
            {
                int at = offset + i * Instance_Bytes;
                TG_View_Deco_Instance instance = new TG_View_Deco_Instance();
                instance.Type_Id = Read_U16(data, at);
                instance.X = Read_I32(data, at + 2);
                instance.Y = Read_I32(data, at + 6);
                instance.Z = Read_I32(data, at + 10);
                instance.Yaw = Read_U16(data, at + 14);
                instance.Scale = Read_U16(data, at + 16);
                set.Instances.Add(instance);
            }
        }

        /// <summary>
        /// 取上层目录——纯字符串运算。
        /// </summary>
        /// <param name="dir">目录路径。</param>
        /// <returns>上层目录；已在根或为空时返回空串。</returns>
        private static string Get_Parent(string dir)
        {
            int index = dir.LastIndexOfAny(new char[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar });
            if (index <= 0)
            {
                return string.Empty;
            }
            return dir.Substring(0, index);
        }

        /// <summary>
        /// 解析整数——解析失败按 0 处理。
        /// </summary>
        /// <param name="text">文本。</param>
        /// <returns>数值。</returns>
        private static int Parse_Int(string text)
        {
            int value = 0;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) == false)
            {
                return 0;
            }
            return value;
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
