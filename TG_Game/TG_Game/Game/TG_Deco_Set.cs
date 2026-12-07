using System.Collections.Generic;

namespace TG_Game
{
    /// <summary>
    /// 装饰物集合——纯粹的表现层数据：类型表 + 实例表，逻辑层不消费、不进快照。
    /// 导出侧（本侧）负责生成与落盘，外观层自持解析器读取并渲染。
    /// </summary>
    public sealed class TG_Deco_Set
    {
        /// <summary>
        /// 集合名——仅标识，不参与语义。
        /// </summary>
        public string Name
        {
            get;
        }

        /// <summary>
        /// 类型表——下标 = 类型编号 − 1。
        /// </summary>
        public List<TG_Deco_Type> Types
        {
            get;
        }

        /// <summary>
        /// 实例表——每条一个摆放位置。
        /// </summary>
        public List<TG_Deco_Instance> Instances
        {
            get;
        }

        /// <summary>
        /// 建一份空集合。
        /// </summary>
        /// <param name="name">集合名。</param>
        public TG_Deco_Set(string name)
        {
            Name = name;
            Types = new List<TG_Deco_Type>();
            Instances = new List<TG_Deco_Instance>();
        }
    }
}
