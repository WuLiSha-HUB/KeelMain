namespace Keel_Main
{
    /// <summary>
    /// 会话契约——内核对运行环境的唯一窗口（运行环境层 → design-runtime.md）。
    /// 每内核实例一个，生命周期长于内核；内核构造时把自身注册进来（双向引用）。
    /// 🔴 规范（2026-11-30 立）：**运行环境的服务一律并进本接口**——不再为单个服务新立契约。
    /// </summary>
    public interface I_Session : System.IDisposable
    {
        /// <summary>
        /// 数据集查询面——进程级共享的只读静态数据；未加载任何包时为空集。
        /// </summary>
        I_Data_Set Data_Set
        {
            get;
        }

        /// <summary>
        /// 地图查询面——进程级共享的只读静态底图；未装载时为空图（尺寸 0）。
        /// </summary>
        I_Map Map
        {
            get;
        }

        /// <summary>
        /// 内核统一出声出口。
        /// </summary>
        I_Log Log
        {
            get;
        }

        /// <summary>
        /// 本会话是否接入观测网络——内核据它决定退场时是否留宽限期给消费端拉取。
        /// </summary>
        bool Observation_Enabled
        {
            get;
        }

        /// <summary>
        /// 注册内核实例——内核构造期调用一次；会话据此向观测面提供内核数据。
        /// </summary>
        /// <param name="core">内核实例。</param>
        void Register_Core(I_Core core);

        /// <summary>
        /// 帧末信号——内核每帧末调用一次；会话转分发（观测采样 / 日志转发）。
        /// 内核不认识观测层，全部外部依赖收缩为本接口一个。
        /// </summary>
        void On_Frame_End();

        /// <summary>
        /// 置当前正在执行的帧号——内核帧内调用、帧外清 null；日志条目据此填帧号槽位。
        /// </summary>
        /// <param name="frame_index">事实帧号；帧外为 null。</param>
        void Set_Log_Frame(int? frame_index);

        /// <summary>
        /// 提交一帧到帧落盘——接入关时为空操作。
        /// </summary>
        /// <param name="frame_index">事实帧号。</param>
        /// <param name="row">帧内容。</param>
        void Append_Frame(int frame_index, Frame_Row row);

        /// <summary>
        /// 写录像头——启动参数与结构常量，只写一次。
        /// </summary>
        /// <param name="seed">实际使用的随机数种子。</param>
        /// <param name="step_ms">逻辑步长（毫秒）。</param>
        /// <param name="pool_watermark">内存保留上限帧数。</param>
        /// <param name="pool_reclaim_count">单次回收帧数。</param>
        void Write_Frame_Head(string seed, int step_ms, int pool_watermark, int pool_reclaim_count);

        /// <summary>
        /// 写一份状态快照——帧号 + 单元结构清单 + 数据区整区文本。
        /// </summary>
        /// <param name="frame_index">取快照时的帧号。</param>
        /// <param name="units_text">单元结构段全文（含 `#Units` 标题行）；复原时按它重建单元。</param>
        /// <param name="pack_text">数据区整区文本。</param>
        void Write_Snapshot(int frame_index, string units_text, string pack_text);

        /// <summary>
        /// 按 key 查 cats 单元的构造配方——未登记返回 null。
        /// </summary>
        /// <param name="key">单元类型键（序列化名）。</param>
        /// <returns>工厂；未登记为 null。</returns>
        Unit_Factory? Find_Cats(string key);

        /// <summary>
        /// 按 key 查 dogs 单元的构造配方——未登记返回 null。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>工厂；未登记为 null。</returns>
        Unit_Factory? Find_Dogs(string key);

        /// <summary>
        /// 按 key 查 state 单元的构造配方——未登记返回 null。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>工厂；未登记为 null。</returns>
        Unit_Factory? Find_State(string key);

        /// <summary>
        /// 按 key 查 modal 单元的构造配方——未登记返回 null。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>工厂；未登记为 null。</returns>
        Unit_Factory? Find_Modal(string key);
    }
}
