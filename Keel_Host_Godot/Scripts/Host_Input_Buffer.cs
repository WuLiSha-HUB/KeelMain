using System.Threading;
using Keel_Tree;

namespace Keel_Host_Godot
{
    /// <summary>
    /// 输入暂存——AB 双缓冲：输入随时写入后缓冲，帧泵组装时交换引用再读前缓冲。
    /// 同一玩家同帧多次输入保留最后一条（后者覆盖前者）；参与人数上限等于槽数。
    /// 交换后后缓冲立即清空，上一轮残留不会被当成新指令再发一次。
    /// </summary>
    public sealed class Host_Input_Buffer
    {
        /// <summary>
        /// 每帧最大槽数——与 Frame_Row 结构一致。
        /// </summary>
        private const int Max_Slot_Count = 3;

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
        /// 因玩家序号越界被丢弃的指令数。
        /// </summary>
        private int _dropped;

        /// <summary>
        /// 因同帧重复输入被覆盖的指令数（保留最后一条）。
        /// </summary>
        private int _overwritten;

        /// <summary>
        /// 构造空缓冲。
        /// </summary>
        public Host_Input_Buffer()
        {
            _front = new Slot_Set(Max_Slot_Count);
            _back = new Slot_Set(Max_Slot_Count);
            _lock = new object();
        }

        /// <summary>
        /// 因玩家序号越界被丢弃的指令数。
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
        /// 因同帧重复输入被覆盖的指令数。
        /// </summary>
        public int Overwritten_Count
        {
            get
            {
                lock (_lock)
                {
                    return _overwritten;
                }
            }
        }

        /// <summary>
        /// 暂存一条输入——写入后缓冲的对应玩家位置。
        /// </summary>
        /// <param name="slot">指令槽；Owner 必须是 1..槽数。</param>
        /// <returns>已暂存返回 true；玩家序号越界被丢弃返回 false。</returns>
        public bool Stash(Frame_Slot slot)
        {
            lock (_lock)
            {
                int index = slot.Owner - 1;
                if (index < 0 || index >= Max_Slot_Count)
                {
                    _dropped = _dropped + 1;
                    return false;
                }
                if (_back.Filled[index] == true)
                {
                    _overwritten = _overwritten + 1;
                }
                _back.Slots[index] = slot;
                _back.Filled[index] = true;
                return true;
            }
        }

        /// <summary>
        /// 交换前后缓冲——交换后新的后缓冲立即清空。
        /// </summary>
        public void Swap()
        {
            lock (_lock)
            {
                Slot_Set previous_front = _front;
                _front = _back;
                _back = previous_front;
                _back.Clear();
            }
        }

        /// <summary>
        /// 读出前缓冲并组装成帧——按 Owner 序号升序填入槽位，未用槽不计数。
        /// </summary>
        /// <returns>本帧指令集。</returns>
        public Frame_Row Take()
        {
            Frame_Row row = new Frame_Row();
            int count = 0;
            lock (_lock)
            {
                for (int i = 0; i < Max_Slot_Count; i = i + 1)
                {
                    if (_front.Filled[i] == false)
                    {
                        continue;
                    }
                    row = Put_Slot(row, count, _front.Slots[i]);
                    count = count + 1;
                }
            }
            row.Slot_Count = count;
            return row;
        }

        /// <summary>
        /// 把一条槽写入帧结构的指定位置。
        /// </summary>
        /// <param name="row">目标帧。</param>
        /// <param name="index">槽序（0..2）。</param>
        /// <param name="slot">槽内容。</param>
        /// <returns>写入后的帧。</returns>
        private static Frame_Row Put_Slot(Frame_Row row, int index, Frame_Slot slot)
        {
            if (index == 0)
            {
                row.Slot_0 = slot;
            }
            else if (index == 1)
            {
                row.Slot_1 = slot;
            }
            else
            {
                row.Slot_2 = slot;
            }
            return row;
        }

        /// <summary>
        /// 一组槽位——每个玩家一个位置，Filled 标记是否本批有指令。
        /// </summary>
        private sealed class Slot_Set
        {
            /// <summary>
            /// 槽内容。
            /// </summary>
            public readonly Frame_Slot[] Slots;

            /// <summary>
            /// 是否已填充。
            /// </summary>
            public readonly bool[] Filled;

            /// <summary>
            /// 构造指定容量的槽位集合。
            /// </summary>
            /// <param name="capacity">容量。</param>
            public Slot_Set(int capacity)
            {
                Slots = new Frame_Slot[capacity];
                Filled = new bool[capacity];
            }

            /// <summary>
            /// 清空全部槽位。
            /// </summary>
            public void Clear()
            {
                for (int i = 0; i < Slots.Length; i = i + 1)
                {
                    Slots[i] = default(Frame_Slot);
                    Filled[i] = false;
                }
            }
        }
    }
}
