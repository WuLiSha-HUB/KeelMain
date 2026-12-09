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

        /// <summary>
        /// 装载一组装饰物实例——宿主启动时调用；再次调用替换当前集合，失败时保留原集合。
        /// 装饰物是纯外观数据（类别 `deco`）：逻辑层零消费，由外观层与编辑器读取。
        /// </summary>
        /// <param name="path">装饰物文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        bool Load_Deco_Set(string path);

        /// <summary>
        /// 装饰物查询面——始终可用（未装载时为空集）。
        /// </summary>
        I_Deco_Set Deco_Set
        {
            get;
        }

        /// <summary>
        /// 最近一次装饰物装载的失败原因——成功时为空串。
        /// </summary>
        string Deco_Last_Error
        {
            get;
        }

        /// <summary>
        /// 装载一份实体数据集——七类共用类型表；可多次调用实现多包叠加（后包覆盖同名项）。
        /// 校验失败即整包不加载并出声，已加载的包不受影响。
        /// </summary>
        /// <param name="path">数据集文件绝对路径。</param>
        /// <returns>加载成功返回 true。</returns>
        bool Load_Entity_Set(string path);

        /// <summary>
        /// 实体数据集查询面——始终可用（未装载时为空集）。
        /// </summary>
        I_Entity_Set Entity_Set
        {
            get;
        }

        /// <summary>
        /// 最近一次实体数据集装载的失败原因——成功时为空串。
        /// </summary>
        string Entity_Last_Error
        {
            get;
        }

        /// <summary>
        /// 文件 IO 服务——数据文件读写与存在判定的唯一出口（IO 单点，`L2/Job/Keel` exp §九）。
        /// 外部消费方（编辑器等）不自行 `System.IO`，一律经本属性；服务根为用户数据目录，
        /// 各方法接绝对路径，调用方按自己的数据目录派生。
        /// </summary>
        I_File_IO File_IO
        {
            get;
        }
    }
}
