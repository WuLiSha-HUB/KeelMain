using Keel_SpaceMap;
using Keel_Tree;

namespace TG_Game
{
    /// <summary>
    /// 测试实体壳——薄身份：只负责首次落位与对外表现，不持有任何演进状态。
    /// 位置与半径住在空间地图的槽池里；本类每帧从池读回，组出自己的 View 片段（派生展示值，不进快照）。
    /// 世界变更（创建 / 销毁）不在这里发生——那是生成装置的事。
    /// </summary>
    public sealed class TG_Dogs_Entity : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.entity";

        /// <summary>
        /// 实体半径（千分位定点）——半个最小格，即 16 厘米。
        /// </summary>
        public const long Entity_Radius = 16000;

        /// <summary>
        /// 空间地图系统——位置与占位的唯一入口。
        /// </summary>
        private readonly KSM_SpaceMap _space;

        /// <summary>
        /// 半径（千分位定点）——装配期给定，不参与演进。
        /// </summary>
        private readonly long _radius;

        /// <summary>
        /// 画面片段——每帧从槽池重算的派生展示值，不参与确定性演进。
        /// </summary>
        private string _view;

        /// <summary>
        /// 构造实体壳。
        /// </summary>
        /// <param name="space">空间地图系统。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        public TG_Dogs_Entity(KSM_SpaceMap space, long radius)
        {
            _space = space;
            _radius = radius;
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
        /// 每帧推进——从槽池读回位置并组出 View；无槽（已被销毁）输出空串。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_space.Has_Slot(Unit_ID) == false)
            {
                _view = string.Empty;
                return;
            }
            KSM_Point position = _space.Get_Position(Unit_ID);
            long radius = _space.Get_Radius(Unit_ID);
            _view = "#tg.dogs.entity\nEntity:" + Unit_ID.ToString()
                + "|" + position.X.ToString()
                + "|" + position.Y.ToString()
                + "|" + position.Z.ToString()
                + "|" + radius.ToString()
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
        /// 画面片段——本实体在空间里的位置与半径。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return _view;
        }
    }
}
