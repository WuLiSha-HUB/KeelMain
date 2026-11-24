namespace Keel_Tree
{
    /// <summary>
    /// Tick 单元公共基接口——四类 Unit（state / modal / dogs / cats）均继承本接口。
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
    }
}
