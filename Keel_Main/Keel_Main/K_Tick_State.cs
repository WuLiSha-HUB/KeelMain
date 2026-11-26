using System.Text;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// state 表——当前态的单值持有与切换。
    /// 运行期切换在帧末应用（本帧仍完整执行旧态）；启动阶段（内核未启动）立即生效。
    /// state 没有销毁入口：替换即退出，「同一时刻有且只有一个 state」由接口面保证。
    /// </summary>
    internal sealed class K_Tick_State
    {
        /// <summary>
        /// 当前生效的 state 单元——null 表示无态。
        /// </summary>
        private I_State_Unit? _current;

        /// <summary>
        /// 待生效的 state 单元（影子态，帧末整体替换）。
        /// </summary>
        private I_State_Unit? _next;

        /// <summary>
        /// 待办表互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 构造空表（无当前态）。
        /// </summary>
        public K_Tick_State()
        {
            _lock = new object();
        }

        /// <summary>
        /// 当前生效的 state 单元——指令注册表同步用。
        /// </summary>
        public I_State_Unit? Current
        {
            get
            {
                lock (_lock)
                {
                    return _current;
                }
            }
        }

        /// <summary>
        /// 设当前态——启动阶段立即生效，运行期写入影子态等帧末应用。
        /// </summary>
        /// <param name="unit">state 单元。</param>
        /// <param name="immediate">是否立即生效。</param>
        public void Set(I_State_Unit unit, bool immediate)
        {
            lock (_lock)
            {
                _next = unit;
                if (immediate == true)
                {
                    _current = unit;
                }
            }
        }

        /// <summary>
        /// 帧末应用——把影子态换到当前态。
        /// </summary>
        /// <returns>当前态引用发生变化返回 true。</returns>
        public bool Apply_Pending()
        {
            lock (_lock)
            {
                if (object.ReferenceEquals(_current, _next) == true)
                {
                    return false;
                }
                _current = _next;
                return true;
            }
        }

        /// <summary>
        /// 推进当前态——无态即空转；只在核线程执行。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            I_State_Unit? unit;
            lock (_lock)
            {
                unit = _current;
            }
            if (unit == null)
            {
                return;
            }
            unit.Tick(span);
        }

        /// <summary>
        /// 追加当前态的 View 串——画面帧聚合用；无当前态即不输出。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        public void Append_Views(StringBuilder builder)
        {
            I_State_Unit? unit;
            lock (_lock)
            {
                unit = _current;
            }
            if (unit == null)
            {
                return;
            }
            builder.Append(unit.Get_View());
        }
    }
}
