namespace Keel_Main
{
    /// <summary>
    /// 运行环境契约——进程级服务宿主（宿主拉起 · 与宿主同寿）。
    /// 职责：会话工厂 · 运行目录 ID 分配 · 观测目录 · IO 实现（→ design-runtime.md）。
    /// </summary>
    public interface I_Runtime
    {
        /// <summary>
        /// 开一个会话——每内核实例一个；宿主在构造内核前调用。
        /// 关闭会话 = 对会话调用 `Dispose()`。
        /// </summary>
        /// <returns>会话。</returns>
        I_Session Open_Session();
    }
}
