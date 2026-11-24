using System.Collections.Generic;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// dogs 表——单元与句柄的登记、待办变更收集与帧末应用、逐帧遍历调用。
    /// 与 cats 同形，差异是受暂停影响：modal 栈非空时整类跳过。
    /// </summary>
    internal sealed class K_Tick_Dogs
    {
        /// <summary>
        /// 主表单元（按登记顺序——帧内执行顺序即此顺序）。
        /// </summary>
        private readonly List<I_Dogs_Unit> _units;

        /// <summary>
        /// 主表句柄（与主表单元同下标对应）。
        /// </summary>
        private readonly List<Tick_Handle> _unit_handles;

        /// <summary>
        /// 待办新增单元。
        /// </summary>
        private readonly List<I_Dogs_Unit> _pending_units;

        /// <summary>
        /// 待办新增句柄（与待办单元同下标对应）。
        /// </summary>
        private readonly List<Tick_Handle> _pending_handles;

        /// <summary>
        /// 待办注销句柄。
        /// </summary>
        private readonly List<Tick_Handle> _pending_remove;

        /// <summary>
        /// 待办表互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 下一个待分配的句柄编号。
        /// </summary>
        private int _next_handle_id;

        /// <summary>
        /// 构造空表。
        /// </summary>
        public K_Tick_Dogs()
        {
            _units = new List<I_Dogs_Unit>();
            _unit_handles = new List<Tick_Handle>();
            _pending_units = new List<I_Dogs_Unit>();
            _pending_handles = new List<Tick_Handle>();
            _pending_remove = new List<Tick_Handle>();
            _lock = new object();
            _next_handle_id = 1;
        }

        /// <summary>
        /// 登记单元——装配期（immediate = true）直接进主表，运行期进待办表等帧末应用。
        /// </summary>
        /// <param name="unit">dogs 单元。</param>
        /// <param name="immediate">是否立即生效（内核未启动时的装配期注册）。</param>
        /// <returns>单元句柄。</returns>
        public Tick_Handle Add(I_Dogs_Unit unit, bool immediate)
        {
            lock (_lock)
            {
                Tick_Handle handle = new Tick_Handle(_next_handle_id);
                _next_handle_id = _next_handle_id + 1;
                if (immediate == true)
                {
                    _units.Add(unit);
                    _unit_handles.Add(handle);
                }
                else
                {
                    _pending_units.Add(unit);
                    _pending_handles.Add(handle);
                }
                return handle;
            }
        }

        /// <summary>
        /// 排队注销——句柄在主表或待办新增表中存在即入注销队列。
        /// </summary>
        /// <param name="handle">单元句柄。</param>
        /// <returns>找到并已排队返回 true；句柄不存在返回 false。</returns>
        public bool Remove(Tick_Handle handle)
        {
            lock (_lock)
            {
                bool exists = Contains_Handle(_unit_handles, handle);
                if (exists == false)
                {
                    exists = Contains_Handle(_pending_handles, handle);
                }
                if (exists == false)
                {
                    return false;
                }
                if (Contains_Handle(_pending_remove, handle) == true)
                {
                    return false;
                }
                _pending_remove.Add(handle);
                return true;
            }
        }

        /// <summary>
        /// 帧末应用待办变更——先注销、再新增（同帧内注销与新增互不干扰）。
        /// </summary>
        public void Apply_Pending()
        {
            lock (_lock)
            {
                for (int i = 0; i < _pending_remove.Count; i = i + 1)
                {
                    Remove_From_Pending(_pending_remove[i]);
                    Remove_From_Main(_pending_remove[i]);
                }
                _pending_remove.Clear();
                for (int i = 0; i < _pending_units.Count; i = i + 1)
                {
                    _units.Add(_pending_units[i]);
                    _unit_handles.Add(_pending_handles[i]);
                }
                _pending_units.Clear();
                _pending_handles.Clear();
            }
        }

        /// <summary>
        /// 遍历调用本帧 Tick——只在核线程执行，主表结构在此刻不变。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="blocked">是否被阻塞（modal 栈非空即整类跳过）。</param>
        public void Tick(Frame_Span span, bool blocked)
        {
            if (blocked == true)
            {
                return;
            }
            for (int i = 0; i < _units.Count; i = i + 1)
            {
                _units[i].Tick(span);
            }
        }

        /// <summary>
        /// 追加全部 dogs 的 View 串——按注册顺序；被 modal 阻塞时依然输出。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        public void Append_Views(System.Text.StringBuilder builder)
        {
            for (int i = 0; i < _units.Count; i = i + 1)
            {
                builder.Append(_units[i].Get_View());
            }
        }

        /// <summary>
        /// 从句柄表按编号查找是否已登记。
        /// </summary>
        /// <param name="handles">句柄表。</param>
        /// <param name="handle">待查句柄。</param>
        /// <returns>存在返回 true。</returns>
        private bool Contains_Handle(List<Tick_Handle> handles, Tick_Handle handle)
        {
            for (int i = 0; i < handles.Count; i = i + 1)
            {
                if (handles[i].Handle_Id == handle.Handle_Id)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 从待办新增表中按句柄移除——注销与注册同帧发生时，新增尚未进主表。
        /// </summary>
        /// <param name="handle">待移除句柄。</param>
        private void Remove_From_Pending(Tick_Handle handle)
        {
            for (int i = 0; i < _pending_handles.Count; i = i + 1)
            {
                if (_pending_handles[i].Handle_Id == handle.Handle_Id)
                {
                    _pending_handles.RemoveAt(i);
                    _pending_units.RemoveAt(i);
                    return;
                }
            }
        }

        /// <summary>
        /// 从主表按句柄移除（下标同步移除，保持顺序）。
        /// </summary>
        /// <param name="handle">待移除句柄。</param>
        private void Remove_From_Main(Tick_Handle handle)
        {
            for (int i = 0; i < _unit_handles.Count; i = i + 1)
            {
                if (_unit_handles[i].Handle_Id == handle.Handle_Id)
                {
                    _unit_handles.RemoveAt(i);
                    _units.RemoveAt(i);
                    return;
                }
            }
        }
    }
}
