using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 实体生成装置——读数据区里的生成意图并按数量创建实体，创建后立即落位。
    /// 按分工线：命令装置只写意图，世界结构变更（创建实体）由本装置的 Tick 发起。
    /// 创建走实体服务、落位走空间地图；落位失败即销毁该实体并出声，不留「存在但不在世界」的半成品。
    /// </summary>
    public sealed class TG_Dogs_Spawner : TG_Unit_Base, I_Dogs_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.dogs.spawner";

        /// <summary>
        /// 单次生成上限——防一条指令把槽池一次占满，同时给测试留出可控步长。
        /// </summary>
        public const int Spawn_Limit = 8;

        /// <summary>
        /// 内核入口——只为出声（日志出口在 <c>I_Core.Log</c>），不直接创建单元。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 空间地图系统——新实体落位的唯一入口。
        /// </summary>
        private readonly KSM_SpaceMap _space;

        /// <summary>
        /// 实体服务——创建与销毁实体的唯一入口。
        /// </summary>
        private readonly KE_Entity_Service _entities;

        /// <summary>
        /// 构造生成装置。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="space">空间地图系统。</param>
        /// <param name="entities">实体服务。</param>
        public TG_Dogs_Spawner(I_Core core, KSM_SpaceMap space, KE_Entity_Service entities)
        {
            _core = core;
            _space = space;
            _entities = entities;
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
                int entity_id = 0;
                int unit_id = 0;
                KE_Create_Result result = _entities.Create_Entity(TG_Entity_Templates.Entity_Test, out entity_id, out unit_id);
                if (result != KE_Create_Result.Create_OK)
                {
                    _core.Log.Log_Write(Log_Levels.Log_Level_Warn, "tg.spawner", "创建实体失败 ｜ " + result.ToString());
                    continue;
                }
                Place(span, entity_id);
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
        /// 落位失败即销毁该实体并出声：半成品（有实体、无槽位）不留在世界里。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="entity_id">新实体槽号。</param>
        private void Place(Frame_Span span, int entity_id)
        {
            long extent_x = _space.Get_World_Extent_X();
            long extent_y = _space.Get_World_Extent_Y();
            int radius = _space.Get_Radius(entity_id);
            int min_x = radius;
            int max_x = (int)(extent_x - radius);
            int min_y = radius;
            int max_y = (int)(extent_y - radius);
            long x = span.Random.Next_Int(min_x, max_x);
            long y = span.Random.Next_Int(min_y, max_y);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Slot_Result result = _space.Place(entity_id, new KSM_Point(x, y, 0), out placed);
            if (result == KSM_Slot_Result.Slot_OK)
            {
                return;
            }
            _core.Log.Log_Write(Log_Levels.Log_Level_Warn, "tg.spawner", "落位失败已回滚实体 #" + entity_id.ToString() + " ｜ " + result.ToString());
            _entities.Destroy_Entity(entity_id);
        }
    }
}
