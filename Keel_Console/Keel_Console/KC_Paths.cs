using System;
using System.IO;

namespace Keel_Console
{
    /// <summary>
    /// 路径单点——Keel 系列用户目录下的各根与文件，避免多处各拼一份。
    /// </summary>
    internal static class KC_Paths
    {
        /// <summary>
        /// Keel 系列用户目录主根名。
        /// </summary>
        private const string Root_Name = "KeelGames";

        /// <summary>
        /// 观测目录名。
        /// </summary>
        private const string Obs_Dir_Name = "keel_obs";

        /// <summary>
        /// console 目录名。
        /// </summary>
        private const string Console_Dir_Name = "keel_console";

        /// <summary>
        /// 配置文件文件名。
        /// </summary>
        private const string Config_File_Name = "config.txt";

        /// <summary>
        /// Keel 系列用户目录主根绝对路径。
        /// </summary>
        public static string Root_Dir
        {
            get
            {
                string base_dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(base_dir, Root_Name);
            }
        }

        /// <summary>
        /// 观测目录绝对路径——实例卡所在。
        /// </summary>
        public static string Obs_Dir
        {
            get
            {
                return Path.Combine(Root_Dir, Obs_Dir_Name);
            }
        }

        /// <summary>
        /// console 目录绝对路径——console 自身数据所在。
        /// </summary>
        public static string Console_Dir
        {
            get
            {
                return Path.Combine(Root_Dir, Console_Dir_Name);
            }
        }

        /// <summary>
        /// 配置文件绝对路径。
        /// </summary>
        public static string Config_File
        {
            get
            {
                return Path.Combine(Console_Dir, Config_File_Name);
            }
        }
    }
}
