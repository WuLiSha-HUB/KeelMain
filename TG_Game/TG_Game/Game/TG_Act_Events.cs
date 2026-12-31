using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D ACT 测试态的事件 Key 表——函数库的 Key 与命名权归游戏项目，Keel 只按 Key 寻路。
    /// </summary>
    public static class TG_Act_Events
    {
        /// <summary>
        /// 事件 Key：靶子被命中（挂在靶子组实体的碰撞时槽位）。
        /// </summary>
        public const string Hit_Target = "tg.act.hit.target";

        /// <summary>
        /// 构造事件派发用 Key 表条目——命中效果挂到 <see cref="Hit_Target"/>。
        /// 效果集实例由装配层持有（装配期注入实体服务用），此处只绑内核入口。
        /// </summary>
        /// <param name="core">内核入口（效果写数据区用）。</param>
        /// <param name="effects">事件效果集（装配层持有的同一实例）。</param>
        /// <returns>Key 表条目数组。</returns>
        public static KEV_Key_Entry[] Build_Entries(I_Core core, TG_Act_Effects effects)
        {
            effects.Bind_Core(core);
            KEV_Key_Entry[] entries = new KEV_Key_Entry[1];
            entries[0] = new KEV_Key_Entry(Hit_Target, effects.On_Hit);
            return entries;
        }
    }
}
