using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D ACT 测试态的事件效果——由事件派发（KEV）按 Key 寻路后带参执行。
    /// 只写数据区（命中计数）并经实体服务注入动量（击退），不做世界结构变更。
    /// </summary>
    public sealed class TG_Act_Effects
    {
        /// <summary>
        /// 内核入口——写数据区用（注入依赖，不是演进状态）。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 实体服务——注入动量的唯一入口（装配期绑定）。
        /// </summary>
        private KE_Entity_Service? _entity;

        /// <summary>
        /// 绑定内核入口——事件派发单元创建时调用（写数据区用）。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public void Bind_Core(I_Core core)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            _core = core;
        }

        /// <summary>
        /// 绑定实体服务——装配层在建好实体服务后调用（注入动量用）。
        /// </summary>
        /// <param name="entity">实体服务。</param>
        public void Bind_Entity(KE_Entity_Service entity)
        {
            if (entity == null)
            {
                throw new ArgumentNullException("entity", "实体服务不可为 null");
            }
            _entity = entity;
        }

        /// <summary>
        /// 命中效果——靶子被命中一次：命中计数 +1 · 靶生命 -1 · 顿帧置数 · 沿碰撞法线注入动量（击退）。
        /// 只认攻击胶囊撞出的命中（来源归属实体非 0 —— 事件由玻色胶囊承担 · 攻击胶囊归属玩家实体）；角色胶囊撞靶不计（费米 × 费米不发事件）。
        /// </summary>
        /// <param name="e">事件载荷（Key · 来源 / 目标实体 · 接触点 · 方向 · 单位法线）。</param>
        public void On_Hit(KEV_Event e)
        {
            if (e.Source_Entity == 0 || _core == null)
            {
                return;
            }
            Span<int> hits = _core.Data.Get_Int(TG_Data_Ids.Block_Act_Hit_Count);
            hits[0] = hits[0] + 1;
            Span<int> hp = _core.Data.Get_Int(TG_Data_Ids.Block_Act_Target_Hp);
            if (hp[0] > 0)
            {
                hp[0] = hp[0] - 1;
            }
            Span<int> hit_stop = _core.Data.Get_Int(TG_Data_Ids.Block_Act_Hit_Stop);
            hit_stop[0] = TG_Act_Scene.Hit_Stop_Frames;
            if (_entity == null || e.Target_Entity <= 0)
            {
                return;
            }
            long jx = (long)((Int128)e.Normal_X * TG_Act_Scene.Target_Hit_Impulse / 1000);
            long jy = (long)((Int128)e.Normal_Y * TG_Act_Scene.Target_Hit_Impulse / 1000);
            long jz = (long)((Int128)e.Normal_Z * TG_Act_Scene.Target_Hit_Impulse / 1000);
            _entity.Inject_Momentum(e.Target_Entity, jx, jy, jz);
        }
    }
}
