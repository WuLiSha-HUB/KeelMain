using System;
using System.IO;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 数据目录定位器——自可执行目录上溯查找仓库 `Data/`，规则与 TG 侧一致（最多 10 层）。
    /// 编辑器三个入口（CLI / GUI / 测试）共用本定位，不各写一份上溯逻辑。
    /// </summary>
    public static class EDC_Data_Locator
    {
        /// <summary>
        /// 数据目录名——仓库根的 `Data/`。
        /// </summary>
        public const string Data_Dir_Name = "Data";

        /// <summary>
        /// 自可执行目录向上溯的层数上限。
        /// </summary>
        public const int Upward_Limit = 10;

        /// <summary>
        /// 实体数据集文件名。
        /// </summary>
        public const string Entity_File_Name = "entity_base.txt";

        /// <summary>
        /// 地图文件名。
        /// </summary>
        public const string Map_File_Name = "map_base.bin";

        /// <summary>
        /// 装饰物文件名。
        /// </summary>
        public const string Deco_File_Name = "deco_base.bin";

        /// <summary>
        /// 查找数据目录。
        /// </summary>
        /// <returns>目录绝对路径；未找到为 null。</returns>
        public static string? Find_Data_Dir()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, Data_Dir_Name);
                if (Directory.Exists(candidate) == true)
                {
                    return candidate;
                }
                DirectoryInfo? parent = Directory.GetParent(dir);
                if (parent == null)
                {
                    break;
                }
                dir = parent.FullName;
            }
            return null;
        }

        /// <summary>
        /// 按文件名查找数据文件。
        /// </summary>
        /// <param name="file_name">文件名（数据目录下）。</param>
        /// <returns>文件绝对路径；数据目录或文件缺失时为 null。</returns>
        public static string? Find_File(string file_name)
        {
            string? data_dir = Find_Data_Dir();
            if (data_dir == null)
            {
                return null;
            }
            string path = Path.Combine(data_dir, file_name);
            if (File.Exists(path) == false)
            {
                return null;
            }
            return path;
        }
    }
}
