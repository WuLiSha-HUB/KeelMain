using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 装配引用——工厂创建出的通用系统实例，供装配层在创建后做互绑。
    /// 只在宿主逻辑层存在：注册表工厂不带参数，实例由工厂回填到本容器，装配层据此接线。
    /// </summary>
    internal sealed class TG_Assembly_Refs
    {
        /// <summary>
        /// 空间地图系统——内核启动链按清单创建后由工厂回填。
        /// </summary>
        public KSM_SpaceMap? Space;

        /// <summary>
        /// 实体服务——内核启动链按清单创建后由工厂回填。
        /// </summary>
        public KE_Entity_Service? Entities;
    }
}
