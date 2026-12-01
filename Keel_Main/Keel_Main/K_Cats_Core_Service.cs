using System.Collections.Generic;
using Keel_Tree;

namespace Keel_Main
{
    /// <summary>
    /// 内核自己的 cats 单元——内核指令的系统服务，启动阶段由内核自行创建。
    /// 它只把探针指令转交给探针账本，不参与游戏世界的 Tick 与画面帧（View 与 Info 均为空串）。
    /// 内核行为不依赖外部：这颗服务单元不经宿主之手，与游戏侧单元的创建路径一致。
    /// </summary>
    internal sealed class K_Cats_Core_Service : I_Cats_Unit
    {
        /// <summary>
        /// 单元类型键——内核服务单元的序列化名。
        /// </summary>
        public const string Key = "kernel.core_service";

        /// <summary>
        /// 探针账本——本服务转交探针指令的去处。
        /// </summary>
        private readonly K_Probe_Log _probe;

        /// <summary>
        /// 本服务响应的指令码清单（系统层 -1 的四条探针指令）。
        /// </summary>
        private readonly List<int> _codes;

        /// <summary>
        /// 指令码到处理委托的映射——全部指向探针账本的入单口。
        /// </summary>
        private readonly Dictionary<int, Unit_Command_Delegate> _delegates;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造内核服务单元。
        /// </summary>
        /// <param name="probe">探针账本。</param>
        public K_Cats_Core_Service(K_Probe_Log probe)
        {
            _probe = probe;
            _codes = new List<int>();
            _delegates = new Dictionary<int, Unit_Command_Delegate>();
            int[] kinds = new int[]
            {
                Probe_Ids.Probe_Command_Dump_All,
                Probe_Ids.Probe_Command_Core_Info,
                Probe_Ids.Probe_Command_Space_Info,
                Probe_Ids.Probe_Command_Frame_View,
                Probe_Ids.Probe_Command_Snapshot
            };
            for (int i = 0; i < kinds.Length; i = i + 1)
            {
                int code = (Probe_Ids.Probe_System_Id << 16) | kinds[i];
                _codes.Add(code);
                _delegates.Add(code, Handle_Probe);
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public string Unit_Name
        {
            get
            {
                return "K_Cats_Core_Service";
            }
        }

        /// <summary>
        /// 单元类型键——内核服务单元由内核自建，不经注册表，故键只作快照识别用。
        /// </summary>
        public string Unit_Key
        {
            get
            {
                return Key;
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
        /// 写入实例身份——仅内核创建路径调用；重复写入即出声拒绝。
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
        /// 本服务响应的指令码清单。
        /// </summary>
        /// <returns>指令码清单。</returns>
        public IReadOnlyList<int> Get_Command_Codes()
        {
            return _codes;
        }

        /// <summary>
        /// 取指定指令码的处理委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>处理委托；未命中返回 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            Unit_Command_Delegate? handler;
            bool found = _delegates.TryGetValue(op, out handler);
            if (found == false)
            {
                return null;
            }
            return handler;
        }

        /// <summary>
        /// 每帧 Tick——服务单元不参与游戏世界推进，空实现。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
        }

        /// <summary>
        /// 单元信息串——服务单元不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——服务单元不参与画面帧聚合，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 探针指令转交——只登记请求，取值在帧末由内核统一触发。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <param name="slot">命中的指令槽。</param>
        private void Handle_Probe(Frame_Span span, Frame_Slot slot)
        {
            _probe.Handle_Command(span, slot);
        }
    }
}
