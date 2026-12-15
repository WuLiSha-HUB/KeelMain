using System;
using System.IO;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 地图资产路径——仓库 Data/ 在运行期的定位与两种文件的名字。
    /// 自可执行目录向上溯最多 <see cref="Upward_Limit"/> 层找 Data 目录；找不到即用可执行目录下的 Data
    /// （首次运行由导出器创建，出声一次）。存在性判断一律经 <see cref="I_File_IO"/>，不直接触文件系统。
    /// </summary>
    public static class TG_Map_Paths
    {
        /// <summary>
        /// 地图文件名——`Kind:Map` 二进制。
        /// </summary>
        public const string Map_File_Name = "map_base.bin";

        /// <summary>
        /// 地图伴生摘要文件名——文本，供 diff 与工作台快速识别。
        /// </summary>
        public const string Map_Summary_Name = "map_base.summary.txt";

        /// <summary>
        /// 装饰物文件名——`Kind:Deco_Set`，仅外观层消费。
        /// </summary>
        public const string Deco_File_Name = "deco_base.bin";
        /// <summary>
        /// 装饰物伴生摘要文件名——文本，供 diff 与计数核对。
        /// </summary>
        public const string Deco_Summary_Name = "deco_base.summary.txt";

        /// <summary>
        /// 实体数据集文件名——`Kind:Entity_Set`，类型参数与点击盒三参数的唯一来源。
        /// </summary>
        public const string Entity_File_Name = "entity_base.txt";

        /// <summary>
        /// 自可执行目录向上溯的层数上限。
        /// </summary>
        public const int Upward_Limit = 10;

        /// <summary>
        /// 解析 Data 目录的绝对路径。
        /// </summary>
        /// <param name="io">文件 IO（判目录存在）。</param>
        /// <returns>Data 目录绝对路径。</returns>
        public static string Resolve_Data_Dir(I_File_IO io)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, "Data");
                if (io.Directory_Exists(candidate) == true)
                {
                    return candidate;
                }
                string parent = Get_Parent(dir);
                if (parent.Length == 0)
                {
                    break;
                }
                dir = parent;
            }
            return Path.Combine(AppContext.BaseDirectory, "Data");
        }

        /// <summary>
        /// 地图文件绝对路径。
        /// </summary>
        /// <param name="io">文件 IO。</param>
        /// <returns>地图文件路径。</returns>
        public static string Get_Map_File(I_File_IO io)
        {
            return Path.Combine(Resolve_Data_Dir(io), Map_File_Name);
        }

        /// <summary>
        /// 地图摘要文件绝对路径。
        /// </summary>
        /// <param name="io">文件 IO。</param>
        /// <returns>摘要文件路径。</returns>
        public static string Get_Map_Summary(I_File_IO io)
        {
            return Path.Combine(Resolve_Data_Dir(io), Map_Summary_Name);
        }

        /// <summary>
        /// 装饰物文件绝对路径。
        /// </summary>
        /// <param name="io">文件 IO。</param>
        /// <returns>装饰物文件路径。</returns>
        public static string Get_Deco_File(I_File_IO io)
        {
            return Path.Combine(Resolve_Data_Dir(io), Deco_File_Name);
        }
        /// <summary>
        /// 装饰物摘要文件绝对路径。
        /// </summary>
        /// <param name="io">文件 IO。</param>
        /// <returns>摘要文件路径。</returns>
        public static string Get_Deco_Summary(I_File_IO io)
        {
            return Path.Combine(Resolve_Data_Dir(io), Deco_Summary_Name);
        }

        /// <summary>
        /// 实体数据集文件绝对路径。
        /// </summary>
        /// <param name="io">文件 IO。</param>
        /// <returns>实体数据集文件路径。</returns>
        public static string Get_Entity_File(I_File_IO io)
        {
            return Path.Combine(Resolve_Data_Dir(io), Entity_File_Name);
        }

        /// <summary>
        /// 取上层目录——纯字符串运算，不触文件系统。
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
    }
}
