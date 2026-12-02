using System;

namespace Keel_Main
{
    /// <summary>
    /// 启动起点——内核构造的启动参数：新局（种子）或复原（快照）。
    /// 「复原」不是独立入口，而是启动方式的一种取值——内核实例始终是一次计算的载体，可随时替换重建。
    /// </summary>
    public readonly struct Core_Start
    {
        /// <summary>
        /// 起点种类。
        /// </summary>
        public Core_Start_Kind Kind
        {
            get;
        }

        /// <summary>
        /// 随机数种子——新局使用；空串 / null 由内核映射为固定串 unset。
        /// </summary>
        public string? Seed
        {
            get;
        }

        /// <summary>
        /// 状态快照——复原使用；新局时为 default。
        /// </summary>
        public Core_Snapshot Snapshot
        {
            get;
        }

        /// <summary>
        /// 启动首态的 key——新局使用（首态按 key 从会话注册表构造）；复原时为 null
        /// （首态由快照的 `#Units` 段重建）。
        /// </summary>
        public string? State_Key
        {
            get;
        }

        /// <summary>
        /// 启动期创建的 cats 单元类型键清单——内核不认识成员，清单由装配侧给定，按序创建。
        /// 空 / null 表示无。
        /// </summary>
        public string[]? Cats_Keys
        {
            get;
        }

        /// <summary>
        /// 启动期创建的 dogs 单元类型键清单——实体壳一类同属此项；空 / null 表示无。
        /// </summary>
        public string[]? Dogs_Keys
        {
            get;
        }

        /// <summary>
        /// 构造起点。
        /// </summary>
        /// <param name="kind">起点种类。</param>
        /// <param name="seed">随机数种子。</param>
        /// <param name="state_key">启动首态的 key。</param>
        /// <param name="snapshot">状态快照。</param>
        /// <param name="cats_keys">启动期创建的 cats 单元类型键清单。</param>
        /// <param name="dogs_keys">启动期创建的 dogs 单元类型键清单。</param>
        private Core_Start(Core_Start_Kind kind, string? seed, string? state_key, Core_Snapshot snapshot, string[]? cats_keys, string[]? dogs_keys)
        {
            Kind = kind;
            Seed = seed;
            State_Key = state_key;
            Snapshot = snapshot;
            Cats_Keys = cats_keys;
            Dogs_Keys = dogs_keys;
        }

        /// <summary>
        /// 新局起点——由种子派生初始状态，首态按 key 从会话注册表构造。
        /// </summary>
        /// <param name="seed">随机数种子；空串 / null 映射为固定串 unset。</param>
        /// <param name="state_key">启动首态的 key（注册表登记的序列化名）。</param>
        /// <returns>起点。</returns>
        public static Core_Start New_Game(string? seed, string state_key)
        {
            return new Core_Start(Core_Start_Kind.New_Game, seed, state_key, default(Core_Snapshot), null, null);
        }

        /// <summary>
        /// 新局起点（带装配清单）——启动链第一段按清单创建系统与实体，第二段交由首态完成世界摆放。
        /// </summary>
        /// <param name="seed">随机数种子；空串 / null 映射为固定串 unset。</param>
        /// <param name="state_key">启动首态的 key（注册表登记的序列化名）。</param>
        /// <param name="cats_keys">启动期创建的 cats 单元类型键清单；null 表示无。</param>
        /// <param name="dogs_keys">启动期创建的 dogs 单元类型键清单；null 表示无。</param>
        /// <returns>起点。</returns>
        public static Core_Start New_Game(string? seed, string state_key, string[]? cats_keys, string[]? dogs_keys)
        {
            return new Core_Start(Core_Start_Kind.New_Game, seed, state_key, default(Core_Snapshot), cats_keys, dogs_keys);
        }

        /// <summary>
        /// 新局起点（无首态 key）——过渡形态，迁移期保留；首态将由内核按空 key 处理。
        /// </summary>
        /// <param name="seed">随机数种子。</param>
        /// <returns>起点。</returns>
        public static Core_Start New_Game(string? seed)
        {
            return new Core_Start(Core_Start_Kind.New_Game, seed, null, default(Core_Snapshot), null, null);
        }

        /// <summary>
        /// 复原起点——由快照覆盖数据区，自快照帧号之后继续推进。
        /// </summary>
        /// <param name="snapshot">状态快照。</param>
        /// <returns>起点。</returns>
        public static Core_Start From_Snapshot(Core_Snapshot snapshot)
        {
            return new Core_Start(Core_Start_Kind.From_Snapshot, null, null, snapshot, null, null);
        }
    }
}
