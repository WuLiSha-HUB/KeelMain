using Keel_Main;
using Keel_Runtime;
using Keel_Tree;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 内核装配替身——测试专用：开一个内存会话（文件 IO 替身），并把会话生命周期绑到内核上。
    /// 生产路径由宿主开会话（内核只管自己）；测试里内核 Dispose 即顺带关闭会话，日志 flush 与实例卡清理照常发生。
    /// </summary>
    internal static class Test_Core_Factory
    {
        /// <summary>
        /// 装配一个内核实例——内存文件系统、不接观测。
        /// </summary>
        /// <param name="observation">是否接入观测网络。</param>
        /// <param name="start">启动起点。</param>
        /// <returns>内核实例。</returns>
        internal static K_Core New_Core(bool observation, Core_Start start)
        {
            return New_Core(observation, start, new File_IO_Fake());
        }

        /// <summary>
        /// 装配一个内核实例——可注入文件 IO 替身。
        /// </summary>
        /// <param name="observation">是否接入观测网络。</param>
        /// <param name="start">启动起点。</param>
        /// <param name="file_io">文件 IO 替身。</param>
        /// <returns>内核实例。</returns>
        internal static K_Core New_Core(bool observation, Core_Start start, I_File_IO file_io)
        {
            return New_Core(observation, start, file_io, null);
        }

        /// <summary>
        /// 装配一个内核实例——先登记单元类型，再构造内核（首态按 key 从注册表构造）。
        /// </summary>
        /// <param name="observation">是否接入观测网络。</param>
        /// <param name="start">启动起点。</param>
        /// <param name="register">注册表登记动作；可为 null。</param>
        /// <returns>内核实例。</returns>
        internal static K_Core New_Core(bool observation, Core_Start start, System.Action<KRT_Session> register)
        {
            return New_Core(observation, start, new File_IO_Fake(), register);
        }

        /// <summary>
        /// 装配一个内核实例——文件 IO 替身 + 注册表登记动作。
        /// </summary>
        /// <param name="observation">是否接入观测网络。</param>
        /// <param name="start">启动起点。</param>
        /// <param name="file_io">文件 IO 替身。</param>
        /// <param name="register">注册表登记动作；可为 null。</param>
        /// <returns>内核实例。</returns>
        internal static K_Core New_Core(bool observation, Core_Start start, I_File_IO file_io, System.Action<KRT_Session>? register)
        {
            KRT_Runtime runtime = new KRT_Runtime(file_io, observation);
            KRT_Session session = (KRT_Session)runtime.Open_Session();
            if (register != null)
            {
                register(session);
            }
            return new K_Core(session, start, true);
        }
    }
}
