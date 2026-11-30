using System;

namespace Keel_Tree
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
        /// 构造起点。
        /// </summary>
        /// <param name="kind">起点种类。</param>
        /// <param name="seed">随机数种子。</param>
        /// <param name="snapshot">状态快照。</param>
        private Core_Start(Core_Start_Kind kind, string? seed, Core_Snapshot snapshot)
        {
            Kind = kind;
            Seed = seed;
            Snapshot = snapshot;
        }

        /// <summary>
        /// 新局起点——由种子派生初始状态。
        /// </summary>
        /// <param name="seed">随机数种子；空串 / null 映射为固定串 unset。</param>
        /// <returns>起点。</returns>
        public static Core_Start New_Game(string? seed)
        {
            return new Core_Start(Core_Start_Kind.New_Game, seed, default(Core_Snapshot));
        }

        /// <summary>
        /// 复原起点——由快照覆盖数据区，自快照帧号之后继续推进。
        /// </summary>
        /// <param name="snapshot">状态快照。</param>
        /// <returns>起点。</returns>
        public static Core_Start From_Snapshot(Core_Snapshot snapshot)
        {
            return new Core_Start(Core_Start_Kind.From_Snapshot, null, snapshot);
        }
    }
}
