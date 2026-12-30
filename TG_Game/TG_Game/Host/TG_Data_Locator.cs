using System;
using System.IO;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 数据目录定位器——自可执行目录上溯查找仓库 `Data/`（最多 10 层），与编辑器 `ED_Data_Locator` 同规则。
    /// 宿主启动装载用（地图文件等）。
    /// </summary>
    public static class TG_Data_Locator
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
        /// 按文件名查找数据文件。
        /// </summary>
        /// <param name="io">文件 IO 服务。</param>
        /// <param name="file_name">文件名（数据目录下）。</param>
        /// <returns>文件绝对路径；数据目录或文件缺失时为 null。</returns>
        public static string? Find_File(I_File_IO io, string file_name)
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < Upward_Limit; i = i + 1)
            {
                string candidate = Path.Combine(dir, Data_Dir_Name, file_name);
                if (io.Exists(candidate) == true)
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
    }
}
