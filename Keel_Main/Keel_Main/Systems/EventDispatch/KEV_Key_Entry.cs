using System;

namespace Keel_Main
{
    /// <summary>
    /// 事件 Key 表条目——一条「Key → 效果方法」的装配清单元素。
    /// </summary>
    public readonly struct KEV_Key_Entry
    {
        /// <summary>
        /// 寻路键——函数库内唯一，比较走 <see cref="StringComparison.Ordinal"/>。
        /// </summary>
        public string Key
        {
            get;
        }

        /// <summary>
        /// 效果方法——Key 命中后带槽位请求调用。
        /// </summary>
        public KEV_Effect_Delegate Effect
        {
            get;
        }

        /// <summary>
        /// 构造一条 Key 表条目——Key 空或效果为 null 即抛异常拒装。
        /// </summary>
        /// <param name="key">寻路键（不可为空）。</param>
        /// <param name="effect">效果方法（不可为 null）。</param>
        public KEV_Key_Entry(string key, KEV_Effect_Delegate effect)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                throw new ArgumentNullException("key", "Key 不可为空");
            }
            if (effect == null)
            {
                throw new ArgumentNullException("effect", "效果方法不可为 null");
            }
            Key = key;
            Effect = effect;
        }
    }
}
