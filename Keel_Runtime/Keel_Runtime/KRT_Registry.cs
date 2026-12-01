using System.Collections.Generic;
using Keel_Tree;

namespace Keel_Runtime
{
    /// <summary>
    /// 单元类型注册表——key（序列化名）→ 构造配方。一个类别一份（cats / dogs / state / modal）。
    /// 类别隔离由会话的四条登记口保证——不存在把 cats 配方登进 state 表的入口。
    /// </summary>
    internal sealed class KRT_Registry
    {
        /// <summary>
        /// 出声出口。
        /// </summary>
        private readonly I_Log _log;

        /// <summary>
        /// 类别名——出声用。
        /// </summary>
        private readonly string _category;

        /// <summary>
        /// 键 → 工厂。
        /// </summary>
        private readonly Dictionary<string, Unit_Factory> _map;

        /// <summary>
        /// 构造注册表。
        /// </summary>
        /// <param name="log">出声出口。</param>
        /// <param name="category">类别名。</param>
        public KRT_Registry(I_Log log, string category)
        {
            _log = log;
            _category = category;
            _map = new Dictionary<string, Unit_Factory>();
        }

        /// <summary>
        /// 登记一条配方——空 key / 重复 key / 空配方一律拒绝并出声。
        /// </summary>
        /// <param name="key">单元类型键（序列化名）。</param>
        /// <param name="factory">构造配方。</param>
        /// <returns>登记成功返回 true。</returns>
        public bool Add(string key, Unit_Factory factory)
        {
            if (string.IsNullOrEmpty(key) == true || factory == null)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "KRT_Registry", "单元登记被拒 ｜ category=" + _category + " ｜ key=" + key + " ｜ 原因=空 key 或空配方");
                return false;
            }
            if (_map.ContainsKey(key) == true)
            {
                _log.Log_Write(Log_Levels.Log_Level_Err, "KRT_Registry", "单元登记被拒 ｜ category=" + _category + " ｜ key=" + key + " ｜ 原因=键重复");
                return false;
            }
            _map.Add(key, factory);
            return true;
        }

        /// <summary>
        /// 按 key 查配方——未登记返回 null。
        /// </summary>
        /// <param name="key">单元类型键。</param>
        /// <returns>配方；未登记为 null。</returns>
        public Unit_Factory? Find(string key)
        {
            if (string.IsNullOrEmpty(key) == true)
            {
                return null;
            }
            Unit_Factory? factory;
            if (_map.TryGetValue(key, out factory) == false)
            {
                return null;
            }
            return factory;
        }
    }
}
