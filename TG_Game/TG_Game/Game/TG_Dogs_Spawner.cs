using Keel_SpaceMap;
using Keel_Tree;

namespace TG_Game
{
    /// <summary>
    /// 实体生成装置——读数据区里的生成意图并按数量创建实体，创建后立即落位。
    /// 按分工线：命令装置只写意图，世界结构变更（创建实体）由本装置的 Tick 发起。
    /// 落位放在创建处而非实体的首帧 Tick：这样「销毁 → 清槽」之后实体不会因读到空槽而自行重生。
    /// </summary>
    public sealed class TG_Dogs_Spawner : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.spawner";

        /// <summary>
        /// 单次生成上限——防一条指令把 64 个槽一次占满，同时给测试留出可控步长。
        /// </summary>
        public const int Spawn_Limit = 8;

        /// <summary>
        /// 内核入口——创建实体走它（世界结构变更只由 Unit 的 Tick 发起）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 空间地图系统——新实体落位的唯一入口。
        /// </summary>
        private readonly KSM_SpaceMap _space;

        /// <summary>
        /// 构造生成装置。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="space">空间地图系统。</param>
        public TG_Dogs_Spawner(I_Core core, KSM_SpaceMap space)
        {
            _core = core;
            _space = space;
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
                return "TG_Dogs_Spawner";
            }
        }

        /// <summary>
        /// 每帧推进——取出待生成数量并创建实体（逐个立即落位），随后把计数清零。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            int wanted = span.Data.Get_Int(TG_Data_Ids.Block_Spawn_Count)[0];
            if (wanted <= 0)
            {
                return;
            }
            span.Data.Get_Int(TG_Data_Ids.Block_Spawn_Count)[0] = 0;
            if (wanted > Spawn_Limit)
            {
                wanted = Spawn_Limit;
            }
            for (int i = 0; i < wanted; i = i + 1)
            {
                I_Dogs_Unit? created = _core.Create_Dogs(TG_Dogs_Entity.Key);
                if (created == null)
                {
                    continue;
                }
                Place(span, created.Unit_ID);
            }
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#tg.dogs.spawner\nRole:实体生成\n";
        }

        /// <summary>
        /// 画面片段——生成装置不呈现业务内容。
        /// </summary>
        /// <returns>空串。</returns>
        public override string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 给新实体随机选一个位置并落位——随机源取自帧入参，同种子 + 同帧序 = 同位置。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="unit_id">新实体实例号。</param>
        private void Place(Frame_Span span, int unit_id)
        {
            long radius = TG_Dogs_Entity.Entity_Radius;
            long extent = _space.Get_World_Extent();
            int min = (int)radius;
            int max = (int)(extent - radius);
            long x = span.Random.Next_Int(min, max);
            long y = span.Random.Next_Int(min, max);
            KSM_Point placed = KSM_Point.Zero;
            _space.Allocate(unit_id, new KSM_Point(x, y, 0), radius, out placed);
        }
    }
}
