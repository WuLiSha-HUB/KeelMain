using System;
using System.Collections.Generic;
using System.IO;
using Keel_Main;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 文件 IO 替身——内存文件系统，供日志模块用例在零磁盘副作用下验证落盘行为。
    /// </summary>
    internal sealed class File_IO_Fake : I_File_IO
    {
        /// <summary>
        /// 内存文件表——路径 → 内容。
        /// </summary>
        private readonly Dictionary<string, string> _files;

        /// <summary>
        /// 内存目录集合。
        /// </summary>
        private readonly HashSet<string> _dirs;
        /// <summary>
        /// 原始字节表——二进制落盘面（地图）用，保证字节保真。
        /// </summary>
        private readonly Dictionary<string, byte[]> _raw;

        /// <summary>
        /// 构造空文件系统替身。
        /// </summary>
        public File_IO_Fake()
        {
            _files = new Dictionary<string, string>();
            _dirs = new HashSet<string>();
            _raw = new Dictionary<string, byte[]>();
        }

        /// <summary>
        /// 最后一致副本后缀。
        /// </summary>
        public string Last_Suffix
        {
            get
            {
                return ".last";
            }
        }

        /// <summary>
        /// 用户数据目录——替身用固定内存根。
        /// </summary>
        public string User_Data_Dir
        {
            get
            {
                return "MEM";
            }
        }

        /// <summary>
        /// 绑定日志出口——替身不触磁盘，无需出声，故空实现。
        /// </summary>
        /// <param name="log">日志出口。</param>
        public void Set_Log(I_Log log)
        {
        }

        /// <summary>
        /// 建立目录——内存登记。
        /// </summary>
        /// <param name="path">目录路径。</param>
        public void Create_Directory(string path)
        {
            _dirs.Add(path);
        }

        /// <summary>
        /// 判断文件是否存在。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>存在返回 true。</returns>
        public bool Exists(string path)
        {
            return _files.ContainsKey(path);
        }

        /// <summary>
        /// 判断目录是否存在。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>存在返回 true。</returns>
        public bool Directory_Exists(string path)
        {
            return _dirs.Contains(path);
        }

        /// <summary>
        /// 删除目录——整棵子树。
        /// </summary>
        /// <param name="path">目录路径。</param>
        public void Delete_Directory(string path)
        {
            _dirs.Remove(path);
            List<string> removed = new List<string>();
            foreach (string file in _files.Keys)
            {
                if (file.StartsWith(path, StringComparison.Ordinal) == true)
                {
                    removed.Add(file);
                }
            }
            for (int i = 0; i < removed.Count; i = i + 1)
            {
                _files.Remove(removed[i]);
            }
        }

        /// <summary>
        /// 建立并耐久刷新一个新文件。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="bytes">文件内容。</param>
        public void Write_Durable(string path, byte[] bytes)
        {
            _raw[path] = bytes;
            _files[path] = System.Text.Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// 覆盖复制文件。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        public void Copy(string source, string destination)
        {
            _files[destination] = Read_Text(source);
        }

        /// <summary>
        /// 以源文件覆盖移动到目标。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        public void Move_Replace(string source, string destination)
        {
            _files[destination] = Read_Text(source);
            _files.Remove(source);
        }

        /// <summary>
        /// 删除文件。
        /// </summary>
        /// <param name="path">文件路径。</param>
        public void Delete(string path)
        {
            _files.Remove(path);
        }

        /// <summary>
        /// 原子覆写文本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">正文。</param>
        public void Write_Text(string path, string content)
        {
            _files[path] = content;
            _raw[path] = System.Text.Encoding.UTF8.GetBytes(content);
        }

        /// <summary>
        /// 读取文本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>正文。</returns>
        public string Read_Text(string path)
        {
            string? found;
            if (_files.TryGetValue(path, out found) == false || found == null)
            {
                throw new FileNotFoundException("替身文件不存在：" + path);
            }
            return found;
        }
        /// <summary>
        /// 读取原始字节——二进制落盘面用；字节保真，不做编码转换。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>文件全部字节。</returns>
        public byte[] Read_Bytes(string path)
        {
            byte[]? found;
            if (_raw.TryGetValue(path, out found) == false || found == null)
            {
                throw new FileNotFoundException("替身文件不存在：" + path);
            }
            byte[] copy = new byte[found.Length];
            Array.Copy(found, copy, found.Length);
            return copy;
        }

        /// <summary>
        /// 读取文本并验证——替身不模拟副本恢复。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="validator">结构验证函数。</param>
        /// <param name="recovered">输出——是否发生恢复。</param>
        /// <param name="error">输出——失败原因。</param>
        /// <returns>正文。</returns>
        public string Read_With_Recovery(string path, Func<string, bool> validator, out bool recovered, out string error)
        {
            recovered = false;
            error = string.Empty;
            return Read_Text(path);
        }

        /// <summary>
        /// 追加文本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">追加正文。</param>
        public void Append_Text(string path, string content)
        {
            string? current;
            if (_files.TryGetValue(path, out current) == false || current == null)
            {
                _files[path] = content;
                return;
            }
            _files[path] = current + content;
        }

        /// <summary>
        /// 列举直接子目录名。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>子目录名数组。</returns>
        public string[] List_Directories(string path)
        {
            List<string> names = new List<string>();
            foreach (string dir in _dirs)
            {
                string? parent = Path.GetDirectoryName(dir);
                if (parent == null)
                {
                    continue;
                }
                if (string.Equals(parent, path, StringComparison.Ordinal) == true)
                {
                    names.Add(Path.GetFileName(dir));
                }
            }
            return names.ToArray();
        }
    }
}
