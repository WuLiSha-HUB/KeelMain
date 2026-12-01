using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 运行环境——进程级服务宿主（<see cref="I_Runtime"/> 实现）。宿主拉起、与宿主同寿。
    /// 职责：会话工厂 · 文件 IO 的实现持有——每个会话各自经 IO 落地运行目录与观测目录。
    /// </summary>
    public sealed class KRT_Runtime : I_Runtime
    {
        /// <summary>
        /// 文件 IO——各会话共享同一实现（IO 单点）。
        /// </summary>
        private readonly I_File_IO _file_io;

        /// <summary>
        /// 会话默认是否接入观测网络。
        /// </summary>
        private readonly bool _observation;

        /// <summary>
        /// 构造运行环境——取真实文件 IO。
        /// </summary>
        /// <param name="observation">会话默认是否接入观测网络。</param>
        public KRT_Runtime(bool observation) : this(new KRT_File_IO(), observation)
        {
        }

        /// <summary>
        /// 构造运行环境（IO 注入版）——测试用：注入内存替身后不写真实用户目录。
        /// </summary>
        /// <param name="file_io">文件 IO。</param>
        /// <param name="observation">会话默认是否接入观测网络。</param>
        public KRT_Runtime(I_File_IO file_io, bool observation)
        {
            _file_io = file_io;
            _observation = observation;
        }

        /// <summary>
        /// 开一个会话——每内核实例一个；宿主在构造内核前调用。
        /// 关闭会话 = 对会话调用 <c>Dispose()</c>。
        /// </summary>
        /// <returns>会话。</returns>
        public I_Session Open_Session()
        {
            return new KRT_Session(_file_io, _observation);
        }
    }
}
