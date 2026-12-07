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

        /// <summary>
        /// 加载一个数据集文件——可多次调用实现多包叠加；后加载的包覆盖先包同名项（冲突出声）。
        /// 任一校验失败即整包不加载并出声，已加载的其他包不受影响。
        /// </summary>
        /// <param name="path">数据集文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        bool Load_Data_Set(string path);

        /// <summary>
        /// 数据集查询面——始终可用（未加载任何包时为空集）。
        /// </summary>
        I_Data_Set Data_Set
        {
            get;
        }

        /// <summary>
        /// 加载一张地图——宿主启动时调用；再次调用替换当前地图，失败时保留原图。
        /// </summary>
        /// <param name="path">地图文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        bool Load_Map(string path);

        /// <summary>
        /// 地图查询面——始终可用（未加载时为空图，尺寸为 0）。
        /// </summary>
        I_Map Map
        {
            get;
        }

        /// <summary>
        /// 最近一次地图加载的失败原因——成功时为空串。
        /// </summary>
        string Map_Last_Error
        {
            get;
        }
    }
}
