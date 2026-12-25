using System.Threading;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 输入暂存——AB 双缓冲：输入随时写入后缓冲，帧泵组装时交换引用再读前缓冲。
    /// 事件槽按到达序填入 0..Slot_Max-1（单玩家可占多槽）；超容量或玩家序号越界即丢弃并计数。
    /// 轴值是状态不是事件——按玩家序号 × 2 定位覆盖写入，交换时继承当前值，直到被下次写入覆盖。
    /// 交换后事件槽立即清空，上一轮残留不会被当成新指令再发一次。
    /// </summary>
    public sealed class TG_Input_Buffer
    {
        /// <summary>
        /// 前缓冲——帧泵读取侧。
        /// </summary>
        private Slot_Set _front;

        /// <summary>
        /// 后缓冲——输入写入侧。
        /// </summary>
        private Slot_Set _back;

        /// <summary>
        /// 缓冲访问锁——输入与组装可能不同线程。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 因玩家序号越界或槽位已满被丢弃的输入数。
        /// </summary>
        private int _dropped;

        /// <summary>
        /// 构造空缓冲。
        /// </summary>
        public TG_Input_Buffer()
        {
            _front = new Slot_Set();
            _back = new Slot_Set();
            _lock = new object();
        }

        /// <summary>
        /// 因玩家序号越界或槽位已满被丢弃的输入数。
        /// </summary>
        public int Dropped_Count
        {
            get
            {
                lock (_lock)
                {
                    return _dropped;
                }
            }
        }

        /// <summary>
        /// 暂存一条事件指令——写入后缓冲的下一个空槽。
        /// </summary>
        /// <param name="slot">指令槽；Owner 必须是 -1（内核）或 0..Player_Max-1（玩家）。</param>
        /// <returns>已暂存返回 true；越界或槽满被丢弃返回 false。</returns>
        public bool Stash(Frame_Slot slot)
        {
            lock (_lock)
            {
                if (Is_Owner_Valid(slot.Owner) == false)
                {
                    _dropped = _dropped + 1;
                    return false;
                }
                if (_back.Slot_Count >= Frame_Row.Slot_Max)
                {
                    _dropped = _dropped + 1;
                    return false;
                }
                _back.Slots[_back.Slot_Count] = slot;
                _back.Slot_Count = _back.Slot_Count + 1;
                return true;
            }
        }

        /// <summary>
        /// 暂存一个玩家的两轴输入——按玩家序号 × 2 定位覆盖写入。
        /// </summary>
        /// <param name="owner">玩家序号（0..Player_Max-1）。</param>
        /// <param name="axis_a">首轴值（千分位定点）。</param>
        /// <param name="axis_b">次轴值（千分位定点）。</param>
        /// <returns>已暂存返回 true；玩家序号越界被丢弃返回 false。</returns>
        public bool Stash_Axis(int owner, int axis_a, int axis_b)
        {
            lock (_lock)
            {
                if (owner < 0 || owner >= Frame_Row.Player_Max)
                {
                    _dropped = _dropped + 1;
                    return false;
                }
                int index = owner * 2;
                _back.Axes[index] = axis_a;
                _back.Axes[index + 1] = axis_b;
                return true;
            }
        }

        /// <summary>
        /// 交换前后缓冲——事件槽清空，轴值继承当前值（轴是状态不是事件）。
        /// </summary>
        public void Swap()
        {
            lock (_lock)
            {
                Slot_Set previous_front = _front;
                _front = _back;
                _back = previous_front;
                _back.Clear();
                for (int i = 0; i < _back.Axes.Length; i = i + 1)
                {
                    _back.Axes[i] = _front.Axes[i];
                }
            }
        }

        /// <summary>
        /// 读出前缓冲并组装成帧——事件槽按到达序填入，轴值按玩家序填入。
        /// </summary>
        /// <returns>本帧指令集。</returns>
        public Frame_Row Take()
        {
            Frame_Row row = new Frame_Row();
            lock (_lock)
            {
                int count = _front.Slot_Count;
                if (count > Frame_Row.Slot_Max)
                {
                    count = Frame_Row.Slot_Max;
                }
                for (int i = 0; i < count; i = i + 1)
                {
                    row.Slots[i] = _front.Slots[i];
                }
                for (int i = 0; i < Frame_Row.Axis_Slot_Count; i = i + 1)
                {
                    row.Axis[i] = _front.Axes[i];
                }
                row.Slot_Count = count;
            }
            return row;
        }

        /// <summary>
        /// 判断指令发出方编号是否合法——-1 为内核，0..Player_Max-1 为玩家。
        /// </summary>
        /// <param name="owner">待判编号。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_Owner_Valid(int owner)
        {
            if (owner == -1)
            {
                return true;
            }
            if (owner >= 0 && owner < Frame_Row.Player_Max)
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// 一批输入——事件槽按到达序紧凑存放，轴值按玩家序号 × 2 定位。
        /// </summary>
        private sealed class Slot_Set
        {
            /// <summary>
            /// 事件槽内容。
            /// </summary>
            public readonly Frame_Slot[] Slots;

            /// <summary>
            /// 轴值——长度 Player_Max × 2。
            /// </summary>
            public readonly int[] Axes;

            /// <summary>
            /// 本批已填入的事件槽数。
            /// </summary>
            public int Slot_Count;

            /// <summary>
            /// 构造定长集合。
            /// </summary>
            public Slot_Set()
            {
                Slots = new Frame_Slot[Frame_Row.Slot_Max];
                Axes = new int[Frame_Row.Axis_Slot_Count];
                Slot_Count = 0;
            }

            /// <summary>
            /// 清空全部槽位与轴值。
            /// </summary>
            public void Clear()
            {
                for (int i = 0; i < Slots.Length; i = i + 1)
                {
                    Slots[i] = default(Frame_Slot);
                }
                for (int i = 0; i < Axes.Length; i = i + 1)
                {
                    Axes[i] = 0;
                }
                Slot_Count = 0;
            }
        }
    }
}
