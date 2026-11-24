using System.Collections.Generic;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// modal 栈——栈顶独占执行、按序压入弹出。
    /// 运行期压弹在帧末应用（本帧仍执行旧栈顶）；装配期（内核未启动）立即生效。
    /// 影子栈承接运行期变更，弹空判断在调用时刻即完成（失败立即可见）。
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
        /// 压栈——装配期立即生效，运行期写入影子栈等帧末应用。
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
        /// <returns>弹出成功返回 true；影子栈空返回 false。</returns>
        public bool Pop()
        {
            lock (_lock)
            {
                int count = _next_stack.Count;
                if (count == 0)
                {
                    return false;
                }
                _next_stack.RemoveAt(count - 1);
                return true;
            }
        }

        /// <summary>
        /// 帧末应用——影子栈整体替换生效栈。
        /// </summary>
        public void Apply_Pending()
        {
            lock (_lock)
            {
                _stack.Clear();
                for (int i = 0; i < _next_stack.Count; i = i + 1)
                {
                    _stack.Add(_next_stack[i]);
                }
            }
        }

        /// <summary>
        /// 推进栈顶——只在核线程执行；栈空即空转。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            int count = _stack.Count;
            if (count == 0)
            {
                return;
            }
            _stack[count - 1].Tick(span);
        }

        /// <summary>
        /// 追加栈内全部 modal 的 View 串——自底向顶，被压住的也输出（暂停不等于消失）。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        public void Append_Views(System.Text.StringBuilder builder)
        {
            for (int i = 0; i < _stack.Count; i = i + 1)
            {
                builder.Append(_stack[i].Get_View());
            }
        }
    }
}
