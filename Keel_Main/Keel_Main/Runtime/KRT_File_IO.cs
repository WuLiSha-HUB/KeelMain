using System;
using System.IO;
using System.Text;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 内核文件 IO 实现——对用户数据目录的读写，含原子替换、坏档隔离与副本恢复。
    /// 文本编码统一 UTF-8 无 BOM、换行 LF；权限位在 Unix 上保真，Windows 为空操作。
    /// </summary>
    public sealed class KRT_File_IO : I_File_IO
    {
        /// <summary>
        /// 最后一致副本后缀。
        /// </summary>
        private const string Last_Suffix_Value = ".last";

        /// <summary>
        /// 普通权限位掩码——user / group / other 三段 rwx，不含 setuid / setgid / sticky。
        /// </summary>
        private const UnixFileMode Ordinary_Mask =
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
            | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

        /// <summary>
        /// 用户数据目录绝对路径。
        /// </summary>
        private readonly string _user_data_dir;

        /// <summary>
        /// 出声出口——装配后注入；未注入时保真失败静默（仅存在于装配窗口内）。
        /// </summary>
        private I_Log? _log;

        /// <summary>
        /// 构造文件 IO——服务根取操作系统用户数据目录。
        /// </summary>
        public KRT_File_IO()
        {
            _user_data_dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _log = null;
        }

        /// <summary>
        /// 最后一致副本后缀。
        /// </summary>
        public string Last_Suffix
        {
            get
            {
                return Last_Suffix_Value;
            }
        }

        /// <summary>
        /// 用户数据目录绝对路径。
        /// </summary>
        public string User_Data_Dir
        {
            get
            {
                return _user_data_dir;
            }
        }

        /// <summary>
        /// 注入出声出口——装配时由内核调用；注入前的保真失败无法出声。
        /// </summary>
        /// <param name="log">出声出口。</param>
        public void Set_Log(I_Log log)
        {
            _log = log;
        }
        /// <summary>
        /// 出声一次警告——未注入出口时静默回落（仅存在于装配窗口内）。
        /// </summary>
        /// <param name="context">告警内容。</param>
        private void Log_Warn(string context)
        {
            if (_log != null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Warn, "KRT_File_IO", context);
            }
        }

        /// <summary>
        /// 建立目录——已存在即无操作。
        /// </summary>
        /// <param name="path">目录路径。</param>
        public void Create_Directory(string path)
        {
            Directory.CreateDirectory(path);
        }

        /// <summary>
        /// 判断文件是否存在。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>存在返回 true。</returns>
        public bool Exists(string path)
        {
            return File.Exists(path);
        }
        /// <summary>
        /// 判断目录是否存在。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>存在返回 true。</returns>
        public bool Directory_Exists(string path)
        {
            return Directory.Exists(path);
        }
        /// <summary>
        /// 删除目录——整棵子树，不存在即无操作。
        /// </summary>
        /// <param name="path">目录路径。</param>
        public void Delete_Directory(string path)
        {
            if (Directory.Exists(path) == true)
            {
                Directory.Delete(path, true);
            }
        }

        /// <summary>
        /// 建立并耐久刷新一个新文件——写入后强制落盘。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="bytes">文件内容。</param>
        public void Write_Durable(string path, byte[] bytes)
        {
            using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        /// <summary>
        /// 覆盖复制文件。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        public void Copy(string source, string destination)
        {
            File.Copy(source, destination, true);
        }

        /// <summary>
        /// 以源文件覆盖移动到目标——Unix 上先把目标的普通权限位复制到源，避免 rename 后权限退化。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        public void Move_Replace(string source, string destination)
        {
            Preserve_Mode(destination, source);
            File.Move(source, destination, true);
        }

        /// <summary>
        /// 删除文件——不存在即无操作。
        /// </summary>
        /// <param name="path">文件路径。</param>
        public void Delete(string path)
        {
            if (File.Exists(path) == true)
            {
                File.Delete(path);
            }
        }

        /// <summary>
        /// 原子覆写文本——同目录临时文件写入后替换正式文件，并保留上一版副本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">正文。</param>
        public void Write_Text(string path, string content)
        {
            string full_path = Path.GetFullPath(path);
            string? directory = Path.GetDirectoryName(full_path);
            if (directory == null)
            {
                throw new InvalidOperationException("原子写目标目录不可解析：" + path);
            }
            Create_Directory(directory);
            string temporary = full_path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(content);
                Write_Durable(temporary, bytes);
                if (Exists(full_path) == true)
                {
                    Copy(full_path, full_path + Last_Suffix_Value);
                }
                Move_Replace(temporary, full_path);
            }
            finally
            {
                if (Exists(temporary) == true)
                {
                    Delete(temporary);
                }
            }
        }

        /// <summary>
        /// 读取文本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>正文；读取失败即抛异常。</returns>
        public string Read_Text(string path)
        {
            return File.ReadAllText(path, Encoding.UTF8);
        }

        /// <summary>
        /// 读取原始字节——二进制落盘面的读入口，不做编码转换。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>文件全部字节；读取失败即抛异常。</returns>
        public byte[] Read_Bytes(string path)
        {
            return File.ReadAllBytes(path);
        }

        /// <summary>
        /// 读取文本并验证——验证失败时隔离坏原文并回退最后一致副本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="validator">结构验证函数（只验结构，无业务副作用）。</param>
        /// <param name="recovered">输出——是否发生了副本恢复。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>通过验证的正文；无法恢复时为空串。</returns>
        public string Read_With_Recovery(string path, Func<string, bool> validator, out bool recovered, out string error)
        {
            recovered = false;
            error = string.Empty;
            string full_path;
            try
            {
                full_path = Path.GetFullPath(path);
            }
            catch (Exception ex)
            {
                error = "路径非法：" + ex.Message;
                return string.Empty;
            }
            string primary;
            try
            {
                primary = File.ReadAllText(full_path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                error = "读取失败：" + ex.Message;
                return string.Empty;
            }
            if (Is_Valid(primary, validator) == true)
            {
                return primary;
            }
            // 正文无效——先隔离坏原文（隔离失败不影响后续降级）
            string stamp = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff");
            try
            {
                File.Copy(full_path, full_path + ".broken-" + stamp, false);
            }
            catch (Exception ex)
            {
                Log_Warn("坏档隔离失败 ｜ " + ex.GetType().Name + ": " + ex.Message);
            }
            string backup_path = full_path + Last_Suffix_Value;
            if (File.Exists(backup_path) == false)
            {
                error = "正文无效且无副本";
                return string.Empty;
            }
            string backup;
            try
            {
                backup = File.ReadAllText(backup_path, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                error = "副本读取失败：" + ex.Message;
                return string.Empty;
            }
            if (Is_Valid(backup, validator) == false)
            {
                error = "正文与副本均无效";
                return string.Empty;
            }
            string recovery_path = full_path + "." + Guid.NewGuid().ToString("N") + ".recover";
            try
            {
                byte[] recovery_bytes = new UTF8Encoding(false).GetBytes(backup);
                using (FileStream stream = new FileStream(recovery_path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(recovery_bytes, 0, recovery_bytes.Length);
                    stream.Flush(true);
                }
                File.Move(recovery_path, full_path, true);
            }
            catch (Exception ex)
            {
                error = "副本回写失败：" + ex.Message;
                return string.Empty;
            }
            finally
            {
                if (File.Exists(recovery_path) == true)
                {
                    try
                    {
                        File.Delete(recovery_path);
                    }
                    catch (Exception ex)
                    {
                        Log_Warn("临时文件清理失败 ｜ " + ex.GetType().Name + ": " + ex.Message);
                    }
                }
            }
            recovered = true;
            return backup;
        }

        /// <summary>
        /// 追加文本——文件不存在则新建，父目录不存在则建立。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">追加正文。</param>
        public void Append_Text(string path, string content)
        {
            string? directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) == false)
            {
                Create_Directory(directory);
            }
            File.AppendAllText(path, content, new UTF8Encoding(false));
        }

        /// <summary>
        /// 列举直接子目录名——不递归；目录不存在返回空数组。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>子目录名数组。</returns>
        public string[] List_Directories(string path)
        {
            if (Directory.Exists(path) == false)
            {
                return new string[0];
            }
            string[] full_paths = Directory.GetDirectories(path);
            string[] names = new string[full_paths.Length];
            for (int i = 0; i < full_paths.Length; i = i + 1)
            {
                names[i] = Path.GetFileName(full_paths[i]);
            }
            return names;
        }

        /// <summary>
        /// 把验证器异常统一视为结构无效。
        /// </summary>
        /// <param name="content">待验正文。</param>
        /// <param name="validator">结构验证函数。</param>
        /// <returns>通过返回 true。</returns>
        private bool Is_Valid(string content, Func<string, bool> validator)
        {
            try
            {
                return validator(content);
            }
            catch (Exception ex)
            {
                Report("结构验证器异常（按无效处理）：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 替换前保权限——目标存在时把其普通权限位设到待替换的临时文件上；失败出声，不阻断写入。
        /// </summary>
        /// <param name="target_path">将被替换的目标文件（不存在则为新建语义）。</param>
        /// <param name="temp_path">即将改名为目标的临时文件。</param>
        private void Preserve_Mode(string target_path, string temp_path)
        {
            if (OperatingSystem.IsWindows())
            {
                return;
            }
            try
            {
                if (File.Exists(target_path) == false)
                {
                    return;
                }
                UnixFileMode mode = File.GetUnixFileMode(target_path) & Ordinary_Mask;
                File.SetUnixFileMode(temp_path, mode);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                Report("权限位保真失败（按默认权限落盘）：" + temp_path + " ｜ " + ex.Message);
            }
        }

        /// <summary>
        /// 出声——注入出口后可用；未注入时静默。
        /// </summary>
        /// <param name="message">消息全文。</param>
        private void Report(string message)
        {
            I_Log? log = _log;
            if (log != null)
            {
                log.Log_Write(Log_Levels.Log_Level_Warn, "KRT_File_IO", message);
            }
        }
    }
}
