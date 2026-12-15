using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 测试实体模板表——静态配置，装配期交给实体服务。
    /// 半径的唯一来源是模板（<see cref="TG_Dogs_Entity.Entity_Radius"/>），槽位里不再存副本。
    /// </summary>
    public static class TG_Entity_Templates
    {
        /// <summary>
        /// 测试实体键——生成装置按它创建实体。
        /// </summary>
        public const string Entity_Test = "tg.entity.test";

        /// <summary>
        /// 数据集类型号——测试实体锚定的实体集类型（`footman` · pawn）；点击盒三参数按它取。
        /// </summary>
        public const int Test_Type_Id = 4;

        /// <summary>
        /// 模板表——本游戏全部可创建实体。
        /// </summary>
        private static readonly KE_Entity_Template[] _all = Build();

        /// <summary>
        /// 取模板表。
        /// </summary>
        /// <returns>模板数组。</returns>
        public static KE_Entity_Template[] All
        {
            get
            {
                return _all;
            }
        }

        /// <summary>
        /// 构造模板表。
        /// </summary>
        /// <returns>模板数组。</returns>
        private static KE_Entity_Template[] Build()
        {
            KE_Entity_Template[] templates = new KE_Entity_Template[1];
            templates[0] = new KE_Entity_Template(Entity_Test, TG_Dogs_Entity.Key, TG_Dogs_Entity.Entity_Radius);
            return templates;
        }
    }
}
