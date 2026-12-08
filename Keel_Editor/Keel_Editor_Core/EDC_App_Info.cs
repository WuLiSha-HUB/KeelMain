using System;

namespace Keel_Editor_Core
{
    /// <summary>
    /// 编辑器数据面的身份信息——版本唯一真相是本程序集版本，不手写副本。
    /// </summary>
    public static class EDC_App_Info
    {
        /// <summary>
        /// 程序集名——CLI 与 GUI 摘要行统一引用。
        /// </summary>
        public const string Assembly_Name = "Keel_Editor_Core";

        /// <summary>
        /// 取数据面程序集版本串。
        /// </summary>
        /// <returns>版本串（形如 0.1.0）；取不到时为 0.0.0。</returns>
        public static string Get_Version()
        {
            Version? version = typeof(EDC_App_Info).Assembly.GetName().Version;
            if (version == null)
            {
                return "0.0.0";
            }
            return version.ToString(3);
        }
    }
}
