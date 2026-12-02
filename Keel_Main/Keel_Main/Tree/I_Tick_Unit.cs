using System.Collections.Generic;

namespace Keel_Main
{
    /// <summary>
    /// Tick 单元公共基接口——四类 Unit（state / modal / dogs / cats）均继承本接口。
    /// 实例身份（<see cref="Unit_ID"/> / <see cref="Type_ID"/>）由内核创建路径写入，创建后不变。
    /// </summary>
    public interface I_Tick_Unit
    {
        /// <summary>
        /// 单元名——用于日志与台账识别，不承载调度语义。
        /// </summary>
        string Unit_Name
        {
            get;
        }

        /// <summary>
        /// 单元类型键——注册表登记的序列化名，也是快照 `#Units` 段识别本单元的唯一凭据。
        /// 实现侧以类型上的 `public const string Key` 为单点，本属性原样返回它。
        /// </summary>
        string Unit_Key
        {
            get;
        }

        /// <summary>
        /// 实例号——全局唯一；一次内核实例内单调递增，从 1 起；四类单元共用同一序列。
        /// 由内核创建路径写入，创建后不变；0 表示尚未写入（无效）。
        /// </summary>
        int Unit_ID
        {
            get;
        }

        /// <summary>
        /// 类型号——本局该类型第几个实例；按 CLR 类型各自计数，从 1 起；单调累计，销毁不回退。
        /// 由内核创建路径写入，创建后不变；0 表示尚未写入（无效）。
        /// </summary>
        int Type_ID
        {
            get;
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径可调；实现侧须保证只写入一次，重复调用即出声拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        void Init_ID(int unit_id, int type_id);

        /// <summary>
        /// 本单元响应的指令码清单——空列表即「不接指令」的合法声明。
        /// 内核创建时读取一次并登记，销毁时撤销。
        /// </summary>
        /// <returns>指令码清单。</returns>
        IReadOnlyList<int> Get_Command_Codes();

        /// <summary>
        /// 取指定指令码的处理委托——未登记的码返回 null。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        Unit_Command_Delegate? Get_Command_Delegate(int op);
    }
}
