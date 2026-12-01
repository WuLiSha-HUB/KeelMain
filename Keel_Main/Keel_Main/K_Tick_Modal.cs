using System.Collections.Generic;
using System.Text;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// modal 栈——栈顶独占执行、按序压入弹出。
    /// 运行期压弹在帧末应用（本帧仍执行旧栈顶）；启动阶段（内核未启动）立即生效。
    /// 指令面只认栈顶：被压住的 modal 的指令码不进注册表，等它重新活跃再说。
    /// </summary>
    internal sealed class K_Tick_Modal
    {
        /// <summary>
        /// 当前生效栈（自底向顶）。
        /// </summary>
        private readonly List<I_Modal_Unit> _stack;

        /// <summary>
        /// 影子栈——承接运行期压弹，帧末整体替换生效栈。
        /// </summary>
        private readonly List<I_Modal_Unit> _next_stack;

        /// <summary>
        /// 待办表互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 构造空栈。
        /// </summary>
        public K_Tick_Modal()
        {
            _stack = new List<I_Modal_Unit>();
            _next_stack = new List<I_Modal_Unit>();
            _lock = new object();
        }

        /// <summary>
        /// 当前生效栈是否为空（dogs 阻塞判定与 Exclusive 分支判据）。
        /// </summary>
        /// <returns>空返回 true。</returns>
        public bool Is_Empty()
        {
            return _stack.Count == 0;
        }
        /// <summary>
        /// 当前生效栈的层数。
        /// </summary>
        public int Count
        {
            get
            {
                lock (_lock)
                {
                    return _stack.Count;
                }
            }
        }

        /// <summary>
        /// 当前生效栈的单元清单（自底向顶的副本）——快照输出用。
        /// </summary>
        public IReadOnlyList<I_Modal_Unit> Units
        {
            get
            {
                lock (_lock)
                {
                    return new List<I_Modal_Unit>(_stack);
                }
            }
        }

        /// <summary>
        /// 当前生效栈顶——无栈返回 null；指令注册表同步与画面帧聚合用。
        /// </summary>
        public I_Modal_Unit? Top
        {
            get
            {
                lock (_lock)
                {
                    if (_stack.Count == 0)
                    {
                        return null;
                    }
                    return _stack[_stack.Count - 1];
                }
            }
        }

        /// <summary>
        /// 压栈——启动阶段立即生效，运行期写入影子栈等帧末应用。
        /// </summary>
        /// <param name="unit">modal 单元。</param>
        /// <param name="immediate">是否立即生效。</param>
        public void Push(I_Modal_Unit unit, bool immediate)
        {
            lock (_lock)
            {
                _next_stack.Add(unit);
                if (immediate == true)
                {
                    _stack.Add(unit);
                }
            }
        }

        /// <summary>
        /// 弹栈顶——弹的是影子栈顶（含本帧已压入的）；影子栈空即失败。
        /// </summary>
        /// <returns>被弹出的 modal 单元；影子栈空返回 null。</returns>
        public I_Modal_Unit? Pop()
        {
            lock (_lock)
            {
                int count = _next_stack.Count;
                if (count == 0)
                {
                    return null;
                }
                I_Modal_Unit unit = _next_stack[count - 1];
                _next_stack.RemoveAt(count - 1);
                return unit;
            }
        }

        /// <summary>
        /// 帧末应用——影子栈整体替换生效栈。
        /// </summary>
        /// <returns>生效栈内容发生变化返回 true。</returns>
        public bool Apply_Pending()
        {
            lock (_lock)
            {
                if (Is_Same_Stack(_stack, _next_stack) == true)
                {
                    return false;
                }
                _stack.Clear();
                for (int i = 0; i < _next_stack.Count; i = i + 1)
                {
                    _stack.Add(_next_stack[i]);
                }
                return true;
            }
        }

        /// <summary>
        /// 推进栈顶——只在核线程执行；栈空即空转。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            I_Modal_Unit? unit;
            lock (_lock)
            {
                if (_stack.Count == 0)
                {
                    return;
                }
                unit = _stack[_stack.Count - 1];
            }
            unit.Tick(span);
        }

        /// <summary>
        /// 追加栈内全部 modal 的 View 串——自底向顶，被压住的也输出（暂停不等于消失）。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        public void Append_Views(StringBuilder builder)
        {
            List<I_Modal_Unit> snapshot;
            lock (_lock)
            {
                snapshot = new List<I_Modal_Unit>(_stack);
            }
            for (int i = 0; i < snapshot.Count; i = i + 1)
            {
                builder.Append(snapshot[i].Get_View());
            }
        }

        /// <summary>
        /// 比较两栈是否逐项同引用——避免内容未变时的无谓替换。
        /// </summary>
        /// <param name="left">左栈。</param>
        /// <param name="right">右栈。</param>
        /// <returns>逐项同引用返回 true。</returns>
        private static bool Is_Same_Stack(List<I_Modal_Unit> left, List<I_Modal_Unit> right)
        {
            if (left.Count != right.Count)
            {
                return false;
            }
            for (int i = 0; i < left.Count; i = i + 1)
            {
                if (object.ReferenceEquals(left[i], right[i]) == false)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
