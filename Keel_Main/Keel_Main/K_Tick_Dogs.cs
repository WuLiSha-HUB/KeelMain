using System.Collections.Generic;
using System.Text;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// dogs 表——单元的登记、待办变更收集与帧末应用、逐帧遍历调用。
    /// 与 cats 同形，差异是受暂停影响：modal 栈非空时整类跳过 Tick，但 View 照常输出。
    /// 单元身份（Unit_ID）由内核创建路径写入实例，本表按它记账。
    /// </summary>
    internal sealed class K_Tick_Dogs
    {
        /// <summary>
        /// 主表单元（按登记顺序——帧内执行顺序即此顺序）。
        /// </summary>
        private readonly List<I_Dogs_Unit> _units;

        /// <summary>
        /// 待办新增单元。
        /// </summary>
        private readonly List<I_Dogs_Unit> _pending_units;

        /// <summary>
        /// 待办注销实例号。
        /// </summary>
        private readonly List<int> _pending_remove;

        /// <summary>
        /// 待办表互斥锁。
        /// </summary>
        private readonly object _lock;

        /// <summary>
        /// 构造空表。
        /// </summary>
        public K_Tick_Dogs()
        {
            _units = new List<I_Dogs_Unit>();
            _pending_units = new List<I_Dogs_Unit>();
            _pending_remove = new List<int>();
            _lock = new object();
        }

        /// <summary>
        /// 主表单元清单——指令注册表同步用（按登记顺序）。
        /// </summary>
        public IReadOnlyList<I_Dogs_Unit> Units
        {
            get
            {
                return _units;
            }
        }

        /// <summary>
        /// 主表单元数。
        /// </summary>
        public int Count
        {
            get
            {
                return _units.Count;
            }
        }

        /// <summary>
        /// 登记单元——启动阶段直接进主表，运行期进待办表等帧末应用。
        /// 实例身份已由内核创建路径写入，本方法不再分配。
        /// </summary>
        /// <param name="unit">dogs 单元。</param>
        /// <param name="immediate">是否立即生效（内核未启动时的启动阶段创建）。</param>
        public void Add(I_Dogs_Unit unit, bool immediate)
        {
            lock (_lock)
            {
                if (immediate == true)
                {
                    _units.Add(unit);
                }
                else
                {
                    _pending_units.Add(unit);
                }
            }
        }

        /// <summary>
        /// 排队注销——实例在主表或待办新增表中存在即入注销队列。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>找到并已排队返回 true；实例不存在或已在注销队列返回 false。</returns>
        public bool Remove(int unit_id)
        {
            lock (_lock)
            {
                bool exists = Contains_Unit_Id(_units, unit_id);
                if (exists == false)
                {
                    exists = Contains_Unit_Id(_pending_units, unit_id);
                }
                if (exists == false)
                {
                    return false;
                }
                if (_pending_remove.Contains(unit_id) == true)
                {
                    return false;
                }
                _pending_remove.Add(unit_id);
                return true;
            }
        }

        /// <summary>
        /// 按实例号查主表单元。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>单元实例；不存在返回 null。</returns>
        public I_Dogs_Unit? Get_By_Id(int unit_id)
        {
            lock (_lock)
            {
                for (int i = 0; i < _units.Count; i = i + 1)
                {
                    if (_units[i].Unit_ID == unit_id)
                    {
                        return _units[i];
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// 帧末应用待办变更——先注销、再新增（同帧内注销与新增互不干扰）。
        /// </summary>
        /// <returns>主表内容发生变化返回 true。</returns>
        public bool Apply_Pending()
        {
            lock (_lock)
            {
                bool changed = false;
                for (int i = 0; i < _pending_remove.Count; i = i + 1)
                {
                    int unit_id = _pending_remove[i];
                    if (Remove_From_Pending(unit_id) == true)
                    {
                        changed = true;
                        continue;
                    }
                    if (Remove_From_Main(unit_id) == true)
                    {
                        changed = true;
                    }
                }
                _pending_remove.Clear();
                for (int i = 0; i < _pending_units.Count; i = i + 1)
                {
                    _units.Add(_pending_units[i]);
                    changed = true;
                }
                _pending_units.Clear();
                return changed;
            }
        }

        /// <summary>
        /// 遍历调用本帧 Tick——只在核线程执行，主表结构在此刻不变。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="blocked">是否被 modal 阻塞（阻塞时不 Tick）。</param>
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
        /// 追加全部 dogs 的 View 串——按登记顺序；被 modal 阻塞时依然输出。
        /// </summary>
        /// <param name="builder">目标缓冲。</param>
        public void Append_Views(StringBuilder builder)
        {
            for (int i = 0; i < _units.Count; i = i + 1)
            {
                builder.Append(_units[i].Get_View());
            }
        }

        /// <summary>
        /// 从单元清单中按实例号查找。
        /// </summary>
        /// <param name="units">单元清单。</param>
        /// <param name="unit_id">实例号。</param>
        /// <returns>存在返回 true。</returns>
        private static bool Contains_Unit_Id(List<I_Dogs_Unit> units, int unit_id)
        {
            for (int i = 0; i < units.Count; i = i + 1)
            {
                if (units[i].Unit_ID == unit_id)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 从待办新增表中按实例号移除——注销与创建同帧发生时，新增尚未进主表。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>移除成功返回 true。</returns>
        private bool Remove_From_Pending(int unit_id)
        {
            for (int i = 0; i < _pending_units.Count; i = i + 1)
            {
                if (_pending_units[i].Unit_ID == unit_id)
                {
                    _pending_units.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 从主表按实例号移除（下标同步移除，保持顺序）。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <returns>移除成功返回 true。</returns>
        private bool Remove_From_Main(int unit_id)
        {
            for (int i = 0; i < _units.Count; i = i + 1)
            {
                if (_units[i].Unit_ID == unit_id)
                {
                    _units.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }
    }
}
