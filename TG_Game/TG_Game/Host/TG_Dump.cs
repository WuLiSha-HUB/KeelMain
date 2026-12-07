using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 终态包落盘——录制与回放同口径产物的唯一写出点（K56）。
    /// IO 复用运行环境实现（<see cref="KRT_File_IO"/>），不另开文件通道；失败出声、不静默回落。
    /// </summary>
    public static class TG_Dump
    {
        /// <summary>
        /// 把终态包写进指定路径——父目录不存在即建立，原子覆写。
        /// </summary>
        /// <param name="path">目标文件路径（绝对路径）。</param>
        /// <param name="pack">数据区整区文本。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>成功返回 true。</returns>
        public static bool Write_Pack(string path, string pack, out string error)
        {
            error = string.Empty;
            if (path.Length == 0)
            {
                error = "落盘路径为空";
                return false;
            }
            if (pack.Length == 0)
            {
                error = "终态包为空（内核未产出数据区文本）";
                return false;
            }
            try
            {
                I_File_IO io = new KRT_File_IO();
                string? dir = System.IO.Path.GetDirectoryName(path);
                if (dir != null && dir.Length > 0)
                {
                    io.Create_Directory(dir);
                }
                io.Write_Text(path, pack);
                return true;
            }
            catch (System.Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }
    }
}
