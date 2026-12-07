using System;

namespace Keel_Main
{
    /// <summary>
    /// 内核文件 IO 契约——对用户数据目录的读写出口，供日志、配置、存档等模块复用。
    /// 实现方负责编码与健壮性（临时文件原子替换 / 坏档隔离与副本恢复）；调用方只提交路径与内容。
    /// </summary>
    public interface I_File_IO
    {
        /// <summary>
        /// 最后一致副本后缀——原子覆写时保留的上一版文件后缀。
        /// </summary>
        string Last_Suffix
        {
            get;
        }

        /// <summary>
        /// 用户数据目录绝对路径——本 IO 实例的服务根，各模块的路径一律由它派生。
        /// </summary>
        string User_Data_Dir
        {
            get;
        }

        /// <summary>
        /// 绑定日志出口——IO 实现报告失败（耐久写 / 恢复降级）经它出声。
        /// 构造顺序上日志模块依赖本 IO，故出口后绑定；未绑定时实现静默降级。
        /// </summary>
        /// <param name="log">日志出口。</param>
        void Set_Log(I_Log log);

        /// <summary>
        /// 建立目录——已存在即无操作。
        /// </summary>
        /// <param name="path">目录路径。</param>
        void Create_Directory(string path);

        /// <summary>
        /// 判断文件是否存在。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>存在返回 true。</returns>
        bool Exists(string path);

        /// <summary>
        /// 判断目录是否存在。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>存在返回 true。</returns>
        bool Directory_Exists(string path);

        /// <summary>
        /// 删除目录——整棵子树，不存在即无操作。
        /// </summary>
        /// <param name="path">目录路径。</param>
        void Delete_Directory(string path);

        /// <summary>
        /// 建立并耐久刷新一个新文件——写入后强制落盘。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="bytes">文件内容。</param>
        void Write_Durable(string path, byte[] bytes);

        /// <summary>
        /// 覆盖复制文件。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        void Copy(string source, string destination);

        /// <summary>
        /// 以源文件覆盖移动到目标。
        /// </summary>
        /// <param name="source">源路径。</param>
        /// <param name="destination">目标路径。</param>
        void Move_Replace(string source, string destination);

        /// <summary>
        /// 删除文件——不存在即无操作。
        /// </summary>
        /// <param name="path">文件路径。</param>
        void Delete(string path);

        /// <summary>
        /// 原子覆写文本——同目录临时文件写入后替换正式文件，并保留上一版副本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">正文。</param>
        void Write_Text(string path, string content);

        /// <summary>
        /// 读取文本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>正文；读取失败即抛异常。</returns>
        string Read_Text(string path);

        /// <summary>
        /// 读取原始字节——二进制落盘面（地图 / 装饰物）的读入口，不做编码转换。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <returns>文件全部字节；读取失败即抛异常。</returns>
        byte[] Read_Bytes(string path);

        /// <summary>
        /// 读取文本并验证——验证失败时隔离坏原文并回退最后一致副本。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="validator">结构验证函数（只验结构，无业务副作用）。</param>
        /// <param name="recovered">输出——是否发生了副本恢复。</param>
        /// <param name="error">输出——失败原因；成功为空串。</param>
        /// <returns>通过验证的正文；无法恢复时为空串。</returns>
        string Read_With_Recovery(string path, Func<string, bool> validator, out bool recovered, out string error);

        /// <summary>
        /// 追加文本——文件不存在则新建，父目录不存在则建立。
        /// </summary>
        /// <param name="path">文件路径。</param>
        /// <param name="content">追加正文。</param>
        void Append_Text(string path, string content);

        /// <summary>
        /// 列举直接子目录名——不递归；目录不存在返回空数组。
        /// </summary>
        /// <param name="path">目录路径。</param>
        /// <returns>子目录名数组。</returns>
        string[] List_Directories(string path);
    }
}
