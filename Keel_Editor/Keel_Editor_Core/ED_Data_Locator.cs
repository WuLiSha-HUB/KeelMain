using System;
using System.IO;
using Keel_Main;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 数据目录定位器——自可执行目录上溯查找仓库 `Data/`，规则与 TG 侧一致（最多 10 层）。
    /// 编辑器三个入口（CLI / GUI / 测试）共用本定位，不各写一份上溯逻辑。
    /// </summary>
    public static class ED_Data_Locator
    {
        /// <summary>
        /// 数据目录名——仓库根的 `Data/`。
        /// </summary>
        public const string Data_Dir_Name = "Data";

        /// <summary>
        /// 本工程文件名——上溯定位门禁扫描的源码目录用。
        /// </summary>
        public const string Core_Project_File_Name = "Keel_Editor_Core.csproj";

        /// <summary>
        /// 本工程目录名——CLI 与 Core 是兄弟工程，源码目录只出现在上溯链的兄弟位置。
        /// </summary>
        private const string Core_Dir_Name = "Keel_Editor_Core";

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
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <returns>目录绝对路径；未找到为 null。</returns>
        public static string? Find_Data_Dir(I_File_IO io)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, Data_Dir_Name);
                if (io.Directory_Exists(candidate) == true)
                {
                    return candidate;
                }
                string? parent = Path.GetDirectoryName(dir);
                if (parent == null)
                {
                    break;
                }
                dir = parent;
            }
            return null;
        }

        /// <summary>
        /// 按文件名查找数据文件。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <param name="file_name">文件名（数据目录下）。</param>
        /// <returns>文件绝对路径；数据目录或文件缺失时为 null。</returns>
        public static string? Find_File(I_File_IO io, string file_name)
        {
            string? data_dir = Find_Data_Dir(io);
            if (data_dir == null)
            {
                return null;
            }
            string path = Path.Combine(data_dir, file_name);
            if (io.Exists(path) == false)
            {
                return null;
            }
            return path;
        }

        /// <summary>
        /// 查找 Core 源码目录——门禁扫描的输入面。
        /// 自可执行目录上溯，每层探测两种落点：本层即工程目录，或本层的子目录 `Keel_Editor_Core`
        /// （CLI 与 Core 是兄弟工程——可执行目录在 CLI 的 bin 下，源码目录只出现在上溯链的兄弟位置）。
        /// </summary>
        /// <param name="io">文件 IO 服务（经 `I_Runtime.File_IO`）。</param>
        /// <returns>目录绝对路径；dll 形态或上溯超限时为 null。</returns>
        public static string? Find_Core_Source_Dir(I_File_IO io)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, Core_Project_File_Name);
                if (io.Exists(candidate) == true)
                {
                    return dir;
                }
                candidate = Path.Combine(dir, Core_Dir_Name, Core_Project_File_Name);
                if (io.Exists(candidate) == true)
                {
                    return Path.Combine(dir, Core_Dir_Name);
                }
                string? parent = Path.GetDirectoryName(dir);
                if (parent == null)
                {
                    break;
                }
                dir = parent;
            }
            return null;
        }

        /// <summary>
        /// 查找地形图集目录——仓库根的 `Keel_Editor/Keel_Editor/Assets/Terrain`（CLI 地形渲染 K99 读地形色用）。
        /// 以数据目录为锚（数据目录的同级即仓库根）。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <returns>目录绝对路径；未找到为 null。</returns>
        public static string? Find_Terrain_Assets_Dir(I_File_IO io)
        {
            string? data_dir = Find_Data_Dir(io);
            if (data_dir == null)
            {
                return null;
            }
            string? root = Path.GetDirectoryName(data_dir);
            if (root == null)
            {
                return null;
            }
            string candidate = Path.Combine(root, "Keel_Editor", "Keel_Editor", "Assets", "Terrain");
            if (io.Directory_Exists(candidate) == true)
            {
                return candidate;
            }
            return null;
        }
    }
}
