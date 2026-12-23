using System;
using System.Collections.Generic;

namespace Keel_Main
{
    /// <summary>
    /// 事件派发单元——接收槽位事件请求，按 Key 查表 → 带参执行预制效果。
    /// 独立通用系统（一个 Dogs Unit）：无演进状态、无数据块、无指令；效果清单由装配层注入的 Key 表承载。
    /// 未注册 Key 一律出声（经 <c>I_Core.Log</c>），不静默丢弃。
    /// </summary>
    public sealed class KEV_Dispatch_Unit : I_Dogs_Unit, K3D_Slot_Sink
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "event.dispatch";

        /// <summary>
        /// Key 寻路表——装配期注入、只读（静态配置，不是演进状态）。
        /// </summary>
        private readonly KEV_Key_Table _table;

        /// <summary>
        /// 内核入口——只为出声（日志出口在 <c>I_Core.Log</c>）；未绑定时告警无处可写，功能不受影响。
        /// </summary>
        private I_Core? _core;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造事件派发单元——装配期注入 Key 寻路表，null 即抛异常拒装。
        /// </summary>
        /// <param name="table">Key 寻路表。</param>
        public KEV_Dispatch_Unit(KEV_Key_Table table)
        {
            if (table == null)
            {
                throw new ArgumentNullException("table", "Key 寻路表不可为 null");
            }
            _table = table;
        }

        /// <summary>
        /// 绑定内核入口——装配层在双方创建后调用；日志出声经 <c>I_Core.Log</c>。
        /// </summary>
        /// <param name="core">内核入口；null 即抛异常。</param>
        public void Bind_Core(I_Core core)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            _core = core;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "KEV_Dispatch_Unit";
            }
        }

        /// <summary>
        /// 实例号——创建后不变。
        /// </summary>
        public int Unit_ID
        {
            get
            {
                return _unit_id;
            }
        }

        /// <summary>
        /// 类型号——创建后不变。
        /// </summary>
        public int Type_ID
        {
            get
            {
                return _type_id;
            }
        }

        /// <summary>
        /// 写入实例身份——仅内核创建路径调用；重复写入即拒绝。
        /// </summary>
        /// <param name="unit_id">实例号。</param>
        /// <param name="type_id">类型号。</param>
        public void Init_ID(int unit_id, int type_id)
        {
            if (_unit_id != 0 || _type_id != 0)
            {
                return;
            }
            _unit_id = unit_id;
            _type_id = type_id;
        }

        /// <summary>
        /// 本单元响应的指令码清单——事件派发不接指令，全部动作走 Key 表寻路。
        /// </summary>
        /// <returns>空清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——事件派发无指令委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧 Tick——事件派发走槽位同步回调，帧内无自有工作（空转）。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
        }

        /// <summary>
        /// 单元信息串——事件派发不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——对外表现由消费方承担，服务保持内敛，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 接收槽位事件请求——查表 → 命中即带参执行；未注册 Key 出声（不静默丢弃）。
        /// </summary>
        /// <param name="request">槽位请求（槽位类别 · 组槽号 · 碰撞方组槽号 · Key）。</param>
        public void On_Slot(K3D_Slot_Request request)
        {
            KEV_Effect_Delegate? effect = _table.Get_Effect(request.Key);
            if (effect == null)
            {
                Write_Log(
                    Log_Levels.Log_Level_Warn,
                    "事件 Key 未注册 ｜ key=" + request.Key + " ｜ slot=" + request.Group_Slot.ToString() + " ｜ kind=" + request.Slot.ToString());
                return;
            }
            effect(request);
        }

        /// <summary>
        /// 写一条日志——内核入口未绑定时无处可写，静默丢弃（功能不受影响，装配期已强制绑定）。
        /// </summary>
        /// <param name="level">日志等级。</param>
        /// <param name="context">日志内容。</param>
        private void Write_Log(int level, string context)
        {
            if (_core == null)
            {
                return;
            }
            _core.Log.Log_Write(level, "event.dispatch", context);
        }
    }
}
