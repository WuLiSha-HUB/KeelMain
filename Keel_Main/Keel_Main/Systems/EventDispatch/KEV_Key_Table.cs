using System;
using System.Collections.Generic;

namespace Keel_Main
{
    /// <summary>
    /// 事件 Key 寻路表——Key → 效果方法；装配期一次构造，运行期只读。
    /// 空条目 / 空 Key / 空效果 / 重复 Key 即抛异常拒装；查找按 <see cref="StringComparer.Ordinal"/>。
    /// </summary>
    public sealed class KEV_Key_Table
    {
        /// <summary>
        /// 寻路表——Key → 效果方法（静态配置，不是演进状态，不进快照）。
        /// </summary>
        private readonly Dictionary<string, KEV_Effect_Delegate> _effects;

        /// <summary>
        /// 构造 Key 寻路表——装配期校验条目集（非空、Key 非空、效果非空、Key 唯一），非法即抛异常拒装。
        /// </summary>
        /// <param name="entries">Key 表条目集；null 即抛异常。</param>
        public KEV_Key_Table(KEV_Key_Entry[] entries)
        {
            if (entries == null)
            {
                throw new ArgumentNullException("entries", "Key 表条目集不可为 null");
            }
            _effects = new Dictionary<string, KEV_Effect_Delegate>(entries.Length, StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i = i + 1)
            {
                KEV_Key_Entry entry = entries[i];
                if (string.IsNullOrEmpty(entry.Key) == true)
                {
                    throw new ArgumentException("Key 表条目 Key 为空；下标 " + i.ToString(), "entries");
                }
                if (entry.Effect == null)
                {
                    throw new ArgumentException("Key 表条目效果为 null；Key " + entry.Key, "entries");
                }
                if (_effects.ContainsKey(entry.Key) == true)
                {
                    throw new ArgumentException("Key 表重复 Key：" + entry.Key, "entries");
                }
                _effects.Add(entry.Key, entry.Effect);
            }
        }

        /// <summary>
        /// 取 Key 对应的效果方法——未注册 Key 返回 null（出声归调用方）。
        /// </summary>
        /// <param name="key">寻路键。</param>
        /// <returns>效果方法；未命中返回 null。</returns>
        public KEV_Effect_Delegate? Get_Effect(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return null;
            }
            KEV_Effect_Delegate? found = null;
            if (_effects.TryGetValue(key, out found) == true)
            {
                return found;
            }
            return null;
        }

        /// <summary>
        /// 表内 Key 条目数。
        /// </summary>
        /// <returns>条目数。</returns>
        public int Get_Key_Count()
        {
            return _effects.Count;
        }
    }
}
