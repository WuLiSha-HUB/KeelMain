using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 测试实体壳——薄身份：只负责对外表现，不持有任何演进状态。
    /// 位置与半径住在空间地图的槽池里（槽号 = 实体槽号）；本类每帧按槽号读回，组出自己的 View 片段。
    /// 槽号由实体服务反查（单元实例号 → 实体槽号），首帧一次并缓存；世界变更不在这里发生。
    /// </summary>
    public sealed class TG_Dogs_Entity : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.entity";

        /// <summary>
        /// 实体半径（千分位定点）——半个最小格，即 16 厘米；模板表的半径来源。
        /// </summary>
        public const long Entity_Radius = 16000;

        /// <summary>
        /// 空间地图系统——位置与占位的唯一入口。
        /// </summary>
        private readonly KSM_SpaceMap _space;

        /// <summary>
        /// 实体服务——单元实例号与实体槽号的双向映射。
        /// </summary>
        private readonly KE_Entity_Service _entities;

        /// <summary>
        /// 本实体的槽号——首次 Tick 反查后固定（由单元实例号决定，不是演进状态）。
        /// </summary>
        private int _entity_id;

        /// <summary>
        /// 画面片段——每帧从槽池重算的派生展示值，不参与确定性演进。
        /// </summary>
        private string _view;

        /// <summary>
        /// 构造实体壳。
        /// </summary>
        /// <param name="space">空间地图系统。</param>
        /// <param name="entities">实体服务。</param>
        public TG_Dogs_Entity(KSM_SpaceMap space, KE_Entity_Service entities)
        {
            _space = space;
            _entities = entities;
            _entity_id = 0;
            _view = string.Empty;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public override string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "TG_Dogs_Entity";
            }
        }

        /// <summary>
        /// 每帧推进——首帧反查槽号，此后按槽号读回位置并组出 View；无槽（已销毁）输出空串。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_entity_id == 0)
            {
                _entity_id = _entities.Get_Entity_Id(Unit_ID);
            }
            if (_entity_id == 0 || _space.Has_Entity(_entity_id) == false)
            {
                _view = string.Empty;
                return;
            }
            KSM_Point position = _space.Get_Position(_entity_id);
            int radius = _space.Get_Radius(_entity_id);
            _view = "#tg.dogs.entity\nEntity:" + _entity_id.ToString()
                + "|" + Unit_ID.ToString()
                + "|" + position.X.ToString()
                + "|" + position.Y.ToString()
                + "|" + position.Z.ToString()
                + "|" + radius.ToString()
                + "|" + TG_Entity_Templates.Test_Type_Id.ToString()
                + "\n";
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#dogs.entity\nRole:测试实体\n";
        }

        /// <summary>
        /// 画面片段——本实体在空间里的槽号、单元号、位置、半径与数据集类型号。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return _view;
        }
    }
}
