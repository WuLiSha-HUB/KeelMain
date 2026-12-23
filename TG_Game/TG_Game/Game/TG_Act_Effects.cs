using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D ACT 测试态的事件效果——由事件派发（KEV）按 Key 寻路后带参执行。
    /// 只写数据区（命中计数），不做世界结构变更。
    /// </summary>
    public sealed class TG_Act_Effects
    {
        /// <summary>
        /// 内核入口——写数据区用（注入依赖，不是演进状态）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 构造事件效果集。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public TG_Act_Effects(I_Core core)
        {
            _core = core;
        }

        /// <summary>
        /// 命中效果——靶子被命中一次：命中计数 +1 · 靶生命 -1 · 顿帧置数。
        /// 只认攻击胶囊撞出的命中（碰撞方槽号 == 当前攻击胶囊槽号）；角色胶囊撞靶不计。
        /// </summary>
        /// <param name="request">槽位请求（命中槽 · 组槽号 · 碰撞方组槽号 · Key）。</param>
        public void On_Hit(K3D_Slot_Request request)
        {
            ReadOnlySpan<int> attack_slot = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Act_Attack_Slot);
            if (attack_slot[0] == 0 || attack_slot[0] != request.Other_Slot)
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
        }
    }
}
