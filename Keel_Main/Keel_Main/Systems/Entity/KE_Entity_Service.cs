using System;

namespace Keel_Main
{
    /// <summary>
    /// 实体服务——实体的唯一对外门面：模板表、槽号分配与回收、创建 / 销毁编排、向各通用系统同步通知。
    /// 实体身份仍是内核的 <c>Unit_ID</c>；本系统只增发槽号（<c>Entity_ID</c>），跨系统边界一律走 <c>Unit_ID</c>。
    /// 参与演进的数据全部住数据区块；模板表是装配配置，住字段、不进快照。
    /// </summary>
    public sealed class KE_Entity_Service : I_Dogs_Unit, KE_Entity_Source
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "entity.service";

        /// <summary>
        /// 槽位活跃标志位——bit0。
        /// </summary>
        private const int Flag_Active = 1;

        /// <summary>
        /// 内核入口——创建与销毁实体的唯一通道（注入依赖）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 模板表——装配期注入、只读；静态配置不是演进状态，不进块。
        /// </summary>
        private readonly KE_Entity_Template[] _templates;

        /// <summary>
        /// 通用系统接收面——可选；未绑定即不通知。
        /// </summary>
        private KE_Entity_Listener? _listener;

        /// <summary>
        /// 数据区入口——注入依赖（结构引用，非演进状态），首帧 Tick 或装配期显式绑定。
        /// </summary>
        private I_Data_Space? _data;

        /// <summary>
        /// 3D 胶囊组服务——注入依赖（结构引用，非演进状态）；注入动量经它落缓冲（K174）。
        /// </summary>
        private K3D_Group_Unit? _collision;

        /// <summary>
        /// 实例号——内核创建路径写入。
        /// </summary>
        private int _unit_id;

        /// <summary>
        /// 类型号——内核创建路径写入。
        /// </summary>
        private int _type_id;

        /// <summary>
        /// 构造实体服务。
        /// </summary>
        /// <param name="core">内核入口；null 即抛异常。</param>
        /// <param name="templates">模板表；null 即抛异常。</param>
        public KE_Entity_Service(I_Core core, KE_Entity_Template[] templates)
        {
            if (core == null)
            {
                throw new ArgumentNullException("core", "内核入口不可为 null");
            }
            if (templates == null)
            {
                throw new ArgumentNullException("templates", "模板表不可为 null");
            }
            _core = core;
            _templates = templates;
            _listener = null;
        }

        /// <summary>
        /// 本成员的块规格——装配层照此建块（内核不认识成员，块由装配侧开辟）。
        /// </summary>
        /// <returns>块规格数组。</returns>
        public static KE_Block_Spec[] Get_Block_Spec()
        {
            KE_Block_Spec[] specs = new KE_Block_Spec[5];
            specs[0] = new KE_Block_Spec(KE_Entity_Blocks.Slot_Unit_Id, false, KE_Entity_Blocks.Entity_Slot_Max, "实体槽位单元号");
            specs[1] = new KE_Block_Spec(KE_Entity_Blocks.Slot_Key_Index, false, KE_Entity_Blocks.Entity_Slot_Max, "实体槽位模板序号（下标 + 1）");
            specs[2] = new KE_Block_Spec(KE_Entity_Blocks.Slot_Flags, false, KE_Entity_Blocks.Entity_Slot_Max, "实体槽位标志（bit0 活跃）");
            specs[3] = new KE_Block_Spec(KE_Entity_Blocks.Slot_Heading, false, KE_Entity_Blocks.Entity_Slot_Max, "实体槽位朝向（千分位定点弧度制，0 = 正面朝 +X）");
            specs[4] = new KE_Block_Spec(KE_Entity_Blocks.Slot_Collision, false, KE_Entity_Blocks.Entity_Slot_Max, "实体槽位胶囊槽号（0 = 未建）");
            return specs;
        }

        /// <summary>
        /// 绑定数据区入口——装配层在块开辟后调用；Tick 首帧也会兜底绑定。
        /// </summary>
        /// <param name="data">数据区入口；null 即抛异常。</param>
        public void Bind_Data(I_Data_Space data)
        {
            if (data == null)
            {
                throw new ArgumentNullException("data", "数据区入口不可为 null");
            }
            _data = data;
        }

        /// <summary>
        /// 绑定通用系统接收面——装配层在实体服务创建后调用；未绑定即不通知。
        /// </summary>
        /// <param name="listener">接收面；null 即抛异常。</param>
        public void Bind_Listener(KE_Entity_Listener listener)
        {
            if (listener == null)
            {
                throw new ArgumentNullException("listener", "接收面不可为 null");
            }
            _listener = listener;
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
                return "KE_Entity_Service";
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
        /// 本单元响应的指令码清单——实体服务不接受指令，创建与销毁走公开方法。
        /// </summary>
        /// <returns>空清单。</returns>
        public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——实体服务无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧 Tick——首帧绑定数据区入口；槽池的惰性初始化在首次创建 / 销毁时完成。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public void Tick(Frame_Span span)
        {
            if (_data == null)
            {
                _data = span.Data;
            }
        }

        /// <summary>
        /// 单元信息串——实体服务不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——对外表现由实体壳承担，服务保持内敛，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>创建实体——查模板、取最小空闲槽号、键控创建单元、写槽位、通知各系统。槽号按标志现扫，确定性取最小号，不维护空闲清单。</summary>
        /// <param name="entity_key">实体键。</param>
        /// <param name="entity_id">新实体槽号；失败为 0。</param>
        /// <param name="unit_id">新实体单元实例号；失败为 0。</param>
        /// <returns>创建结果。</returns>
        public KE_Create_Result Create_Entity(string entity_key, out int entity_id, out int unit_id)
        {
            entity_id = 0;
            unit_id = 0;
            if (string.IsNullOrEmpty(entity_key) == true)
            {
                throw new ArgumentNullException("entity_key", "实体键不可为空");
            }
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KE_Entity_Blocks.Slot_Unit_Id);
            Span<int> keys = data.Get_Int(KE_Entity_Blocks.Slot_Key_Index);
            Span<int> flags = data.Get_Int(KE_Entity_Blocks.Slot_Flags);
            Span<int> headings = data.Get_Int(KE_Entity_Blocks.Slot_Heading);
            Span<int> collisions = data.Get_Int(KE_Entity_Blocks.Slot_Collision);
            int index = Find_Template(entity_key);
            if (index < 0)
            {
                return KE_Create_Result.Create_Key_Not_Found;
            }
            int slot_id = Find_Free_Slot(flags);
            if (slot_id == 0)
            {
                return KE_Create_Result.Create_Slot_Full;
            }
            KE_Entity_Template template = _templates[index];
            I_Dogs_Unit? created = _core.Create_Dogs(template.Unit_Key);
            if (created == null)
            {
                return KE_Create_Result.Create_Unit_Failed;
            }
            int slot = slot_id - 1;
            ids[slot] = created.Unit_ID;
            keys[slot] = index + 1;
            flags[slot] = Flag_Active;
            headings[slot] = 0;
            collisions[slot] = 0;
            entity_id = slot_id;
            unit_id = created.Unit_ID;
            if (_listener != null)
            {
                _listener.On_Created(slot_id, created.Unit_ID);
            }
            return KE_Create_Result.Create_OK;
        }

        /// <summary>销毁实体——先通知各系统（此时仍可取到键与半径），再清槽、内核销毁单元。槽号随标志归零即重新可用，无清单可维护。</summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>销毁结果。</returns>
        public KE_Destroy_Result Destroy_Entity(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return KE_Destroy_Result.Destroy_Not_Found;
            }
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KE_Entity_Blocks.Slot_Unit_Id);
            Span<int> keys = data.Get_Int(KE_Entity_Blocks.Slot_Key_Index);
            Span<int> flags = data.Get_Int(KE_Entity_Blocks.Slot_Flags);
            Span<int> headings = data.Get_Int(KE_Entity_Blocks.Slot_Heading);
            Span<int> collisions = data.Get_Int(KE_Entity_Blocks.Slot_Collision);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return KE_Destroy_Result.Destroy_Not_Found;
            }
            int unit_id = ids[slot];
            if (_listener != null)
            {
                _listener.On_Destroyed(entity_id);
            }
            ids[slot] = 0;
            keys[slot] = 0;
            flags[slot] = 0;
            headings[slot] = 0;
            collisions[slot] = 0;
            _core.Destroy(unit_id);
            return KE_Destroy_Result.Destroy_OK;
        }

        /// <summary>
        /// 当前活跃实体数。
        /// </summary>
        /// <returns>活跃数。</returns>
        public int Get_Used_Count()
        {
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int count = 0;
            for (int i = 0; i < flags.Length; i = i + 1)
            {
                if ((flags[i] & Flag_Active) != 0)
                {
                    count = count + 1;
                }
            }
            return count;
        }

        /// <summary>
        /// 该槽号当前是否有活跃实体。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>活跃返回 true。</returns>
        public bool Has_Entity(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            return (flags[entity_id - 1] & Flag_Active) != 0;
        }

        /// <summary>
        /// 按单元实例号反查实体槽号。
        /// </summary>
        /// <param name="unit_id">单元实例号。</param>
        /// <returns>实体槽号；未命中返回 0。</returns>
        public int Get_Entity_Id(int unit_id)
        {
            if (unit_id <= 0)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> ids = data.Get_Int_Read(KE_Entity_Blocks.Slot_Unit_Id);
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if ((flags[i] & Flag_Active) == 0)
                {
                    continue;
                }
                if (ids[i] == unit_id)
                {
                    return i + 1;
                }
            }
            return 0;
        }

        /// <summary>
        /// 按实体槽号取单元实例号。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>单元实例号；未命中返回 0。</returns>
        public int Get_Unit_Id(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> ids = data.Get_Int_Read(KE_Entity_Blocks.Slot_Unit_Id);
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return 0;
            }
            return ids[slot];
        }

        /// <summary>
        /// 按实体槽号取实体键。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>实体键；未命中返回空串。</returns>
        public string Get_Entity_Key(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return string.Empty;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> keys = data.Get_Int_Read(KE_Entity_Blocks.Slot_Key_Index);
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return string.Empty;
            }
            int index = keys[slot] - 1;
            if (index < 0 || index >= _templates.Length)
            {
                return string.Empty;
            }
            return _templates[index].Entity_Key;
        }

        /// <summary>
        /// 按实体槽号取模板半径（千分位定点）——半径的唯一来源是模板，不在槽位里存副本。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>半径；未命中返回 0。</returns>
        public long Get_Radius(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> keys = data.Get_Int_Read(KE_Entity_Blocks.Slot_Key_Index);
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return 0;
            }
            int index = keys[slot] - 1;
            if (index < 0 || index >= _templates.Length)
            {
                return 0;
            }
            return _templates[index].Radius;
        }
        /// <summary>
        /// 按实体槽号取模板通行能力（walk / fly）——通行能力是实体属性，不在槽位里存副本。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>通行能力（walk / fly）；未命中返回空串。</returns>
        public string Get_Pass_Level(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return "";
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> keys = data.Get_Int_Read(KE_Entity_Blocks.Slot_Key_Index);
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return "";
            }
            int index = keys[slot] - 1;
            if (index < 0 || index >= _templates.Length)
            {
                return "";
            }
            return _templates[index].Pass_Level;
        }
        /// <summary>
        /// 按实体槽号取实例朝向（千分位定点弧度制 · 0 = 正面朝 +X）——实体实例参数，住朝向块（本轮预留 · 3D 胶囊将来读）。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>朝向；未命中返回 0。</returns>
        public int Get_Heading(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            ReadOnlySpan<int> headings = data.Get_Int_Read(KE_Entity_Blocks.Slot_Heading);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return 0;
            }
            return headings[slot];
        }
        /// <summary>
        /// 写实体实例朝向（千分位定点弧度制）——空实体即返回 false。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="heading">朝向（千分位定点弧度制 · 0 = 正面朝 +X）。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Heading(int entity_id, int heading)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int slot = entity_id - 1;
            if ((flags[slot] & Flag_Active) == 0)
            {
                return false;
            }
            Span<int> headings = data.Get_Int(KE_Entity_Blocks.Slot_Heading);
            headings[slot] = heading;
            return true;
        }

        /// <summary>
        /// 绑定 3D 胶囊组服务——装配层在两者都创建后调用（K174）；未绑定即注入动量被拒并出声。
        /// </summary>
        /// <param name="collision">3D 胶囊组服务；null 即抛异常。</param>
        public void Bind_Collision(K3D_Group_Unit collision)
        {
            if (collision == null)
            {
                throw new ArgumentNullException("collision", "3D 胶囊组服务不可为 null");
            }
            _collision = collision;
        }

        /// <summary>
        /// 写实体自己的 3D 胶囊槽号（K174）——建胶囊后由装配层写回；空实体即返回 false。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="slot">3D 胶囊组槽号（须 ≥ 1）。</param>
        /// <returns>写入成功返回 true。</returns>
        public bool Set_Collision_Slot(int entity_id, int slot)
        {
            if (slot < 1)
            {
                return false;
            }
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int index = entity_id - 1;
            if ((flags[index] & Flag_Active) == 0)
            {
                return false;
            }
            data.Get_Int(KE_Entity_Blocks.Slot_Collision)[index] = slot;
            return true;
        }

        /// <summary>
        /// 读实体自己的 3D 胶囊槽号（K174）——空实体 / 未建返回 0。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>胶囊组槽号；无则 0。</returns>
        public int Get_Collision_Slot(int entity_id)
        {
            if (entity_id <= 0 || entity_id > KE_Entity_Blocks.Entity_Slot_Max)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            ReadOnlySpan<int> flags = data.Get_Int_Read(KE_Entity_Blocks.Slot_Flags);
            int index = entity_id - 1;
            if ((flags[index] & Flag_Active) == 0)
            {
                return 0;
            }
            return data.Get_Int(KE_Entity_Blocks.Slot_Collision)[index];
        }

        /// <summary>
        /// 注入动量——对外唯一入口（K174）：entity 号 → 该实体的胶囊槽号 → 追加进 3D 胶囊的注入缓冲，[4] 阶段落盘为速度修正。
        /// 胶囊服务未绑定 / 空实体 / 未建胶囊 → 出声并返回 false。
        /// </summary>
        /// <param name="entity_id">目标实体槽号。</param>
        /// <param name="jx">动量矢量 X（千分位定点）。</param>
        /// <param name="jy">动量矢量 Y（千分位定点）。</param>
        /// <param name="jz">动量矢量 Z（千分位定点）。</param>
        /// <returns>入缓冲成功返回 true。</returns>
        public bool Inject_Momentum(int entity_id, long jx, long jy, long jz)
        {
            if (_collision == null)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "注入动量被拒 ｜ 原因=3D 胶囊服务未绑定 ｜ entity=" + entity_id.ToString());
                return false;
            }
            int slot = Get_Collision_Slot(entity_id);
            if (slot <= 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "注入动量被拒 ｜ 原因=实体无胶囊槽号 ｜ entity=" + entity_id.ToString());
                return false;
            }
            return _collision.Append_Inject(slot, jx, jy, jz);
        }

        /// <summary>
        /// 写一条日志——内核入口为构造注入（不可为 null）。
        /// </summary>
        /// <param name="level">日志等级。</param>
        /// <param name="context">日志内容。</param>
        private void Write_Log(int level, string context)
        {
            _core.Log.Log_Write(level, "entity.service", context);
        }

        /// <summary>
        /// 取数据区入口——未绑定时即抛异常（装配缺陷须当场暴露，不静默降级）。
        /// </summary>
        /// <returns>数据区入口。</returns>
        private I_Data_Space Require_Data()
        {
            if (_data == null)
            {
                throw new InvalidOperationException("实体服务尚未绑定数据区 ｜ 装配层须在建块后调用 Bind_Data，或等首帧 Tick");
            }
            return _data;
        }
        /// <summary>
        /// 取最小空闲槽号——按槽位标志扫描（<c>0</c> 表示空槽），确定性取最小号。
        /// </summary>
        /// <param name="flags">槽位标志块。</param>
        /// <returns>槽号；无空闲返回 <c>0</c>。</returns>
        private static int Find_Free_Slot(ReadOnlySpan<int> flags)
        {
            for (int i = 0; i < flags.Length; i = i + 1)
            {
                if (flags[i] == 0)
                {
                    return i + 1;
                }
            }
            return 0;
        }

        /// <summary>
        /// 查模板序号——按实体键线性比对，未命中返回 -1。
        /// </summary>
        /// <param name="entity_key">实体键。</param>
        /// <returns>模板表下标；未命中 -1。</returns>
        private int Find_Template(string entity_key)
        {
            for (int i = 0; i < _templates.Length; i = i + 1)
            {
                if (string.Equals(_templates[i].Entity_Key, entity_key, StringComparison.Ordinal) == true)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
