using System.Collections.Generic;

namespace Keel_Editor_Core
{
    /// <summary>模式注册表——上缘模式条与功能窗的唯一数据源（口径 → docs/editor-ui.md §五）。
    /// 加模式 = 注册表加一条，骨架不动；本期登记「实体编辑」「RTS」「地形刷」三条。</summary>
    public sealed class ED_Mode_Registry
    {
        /// <summary>
        /// 全部已登记模式——按登记顺序，模式条按此顺序列按钮。
        /// </summary>
        private readonly List<ED_Mode> _modes = new List<ED_Mode>();

        /// <summary>造默认注册表——本期三条：「实体编辑」（`entity_change` / 实体编辑 / `entity_change`）·「RTS」（`rts` / RTS / `rts`）·「地形刷」（`brush` / 地形刷 / `brush`）。</summary>
        /// <returns>注册表。</returns>
        public static ED_Mode_Registry Create_Default()
        {
            ED_Mode_Registry registry = new ED_Mode_Registry();
            ED_Mode camera = new ED_Mode();
            camera.Key = "entity_change";
            camera.Name = "实体编辑";
            camera.Input_Key = "entity_change";
            registry._modes.Add(camera);
            ED_Mode rts = new ED_Mode();
            rts.Key = "rts";
            rts.Name = "RTS";
            rts.Input_Key = "rts";
            registry._modes.Add(rts);
            ED_Mode brush = new ED_Mode();
            brush.Key = "brush";
            brush.Name = "地形刷";
            brush.Input_Key = "brush";
            registry._modes.Add(brush);
            return registry;
        }

        /// <summary>
        /// 全部模式——模式条按此列按钮。
        /// </summary>
        /// <returns>模式数组（副本语义，外部改不动注册表）。</returns>
        public ED_Mode[] Get_All()
        {
            return _modes.ToArray();
        }

        /// <summary>
        /// 按模式键查条目——未命中返回 null（查空即出声由调用方做）。
        /// </summary>
        /// <param name="key">模式键。</param>
        /// <returns>模式条目；未命中为 null。</returns>
        public ED_Mode? Find(string key)
        {
            for (int i = 0; i < _modes.Count; i = i + 1)
            {
                if (string.Equals(_modes[i].Key, key, System.StringComparison.Ordinal) == true)
                {
                    return _modes[i];
                }
            }
            return null;
        }

        /// <summary>
        /// 已登记模式数。
        /// </summary>
        public int Count
        {
            get { return _modes.Count; }
        }
    }
}
