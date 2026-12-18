using System;
using Keel_Main;

namespace Keel_Main
{
    /// <summary>
    /// 空间地图系统——持有世界范围、静态可通行网格与实体圆形占位，对外提供位置、检索、阻挡与移动解析查询。
    /// 它不推进世界：不积分速度、不决定实体存亡、不写回宿主意图；只回答「谁在哪、能不能站、能移到哪」。
    /// 槽号即实体槽号（下标寻址），建槽与清槽由实体服务的创建 / 销毁通知驱动；地图网格是结构不是状态，住字段、不进快照。
    /// </summary>
    public sealed class KSM_SpaceMap : I_Dogs_Unit, KSM_Occupancy, KE_Entity_Listener
    {
        /// <summary>
        /// 单元类型键——注册表登记的序列化名。
        /// </summary>
        public const string Key = "space.map";

        /// <summary>
        /// 地图数据集——装配期注入，含格距、边长与可通行网格。
        /// </summary>
        private readonly KSM_Map_Data _map;

        /// <summary>
        /// 数据区入口——注入依赖（结构引用，非演进状态），首帧 Tick 或装配期显式绑定。
        /// </summary>
        private I_Data_Space? _data;

        /// <summary>
        /// 实体服务查询面——建槽时读取模板半径；未绑定即按 0 处理并出声。
        /// </summary>
        private KE_Entity_Source? _source;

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
        /// 构造空间地图系统。
        /// </summary>
        /// <param name="map">地图数据集；null 即抛异常。</param>
        public KSM_SpaceMap(KSM_Map_Data map)
        {
            if (map == null)
            {
                throw new ArgumentNullException("map", "地图数据集不可为 null");
            }
            _map = map;
        }

        /// <summary>
        /// 本成员的块规格——装配层照此建块（内核不认识成员，块由装配侧开辟）。
        /// </summary>
        /// <returns>块规格数组。</returns>
        public static KSM_Block_Spec[] Get_Block_Spec()
        {
            KSM_Block_Spec[] specs = new KSM_Block_Spec[4];
            specs[0] = new KSM_Block_Spec(KSM_Space_Blocks.Slot_Flags, false, KSM_Space_Blocks.Slot_Capacity, "空间地图槽位标志（下标即槽号）");
            specs[1] = new KSM_Block_Spec(KSM_Space_Blocks.Slot_Pos, true, KSM_Space_Blocks.Slot_Capacity * KSM_Space_Blocks.Slot_Long_Count, "空间地图槽位坐标（X｜Y｜Z）");
            specs[2] = new KSM_Block_Spec(KSM_Space_Blocks.Slot_Radius, false, KSM_Space_Blocks.Slot_Capacity, "空间地图槽位半径");
            specs[3] = new KSM_Block_Spec(KSM_Space_Blocks.Used_Count, false, 1, "空间地图活跃实体计数");
            return specs;
        }

        /// <summary>
        /// 绑定数据区入口——装配层在块开辟后调用；Tick 首帧也会兜底绑定。
        /// </summary>
        /// <param name="data">数据区入口。</param>
        public void Bind_Data(I_Data_Space data)
        {
            if (data == null)
            {
                throw new ArgumentNullException("data", "数据区入口不可为 null");
            }
            _data = data;
        }

        /// <summary>
        /// 绑定实体服务查询面——装配层在双方创建后调用；未绑定即建槽时半径为 0 并出声。
        /// </summary>
        /// <param name="source">实体服务查询面。</param>
        public void Bind_Entity_Source(KE_Entity_Source source)
        {
            if (source == null)
            {
                throw new ArgumentNullException("source", "实体服务查询面不可为 null");
            }
            _source = source;
        }

        /// <summary>
        /// 绑定内核入口——装配层在双方创建后调用；日志出声经 <c>I_Core.Log</c>。
        /// </summary>
        /// <param name="core">内核入口。</param>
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
                return "KSM_SpaceMap";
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
        /// 本单元响应的指令码清单——空间地图不接受指令，全部动作走公开方法。
        /// </summary>
        /// <returns>空清单。</returns>
        public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
        {
            return Array.Empty<int>();
        }

        /// <summary>
        /// 取指定指令码的处理委托——空间地图无委托。
        /// </summary>
        /// <param name="op">指令码。</param>
        /// <returns>恒为 null。</returns>
        public Unit_Command_Delegate? Get_Command_Delegate(int op)
        {
            return null;
        }

        /// <summary>
        /// 每帧 Tick——首帧绑定数据区入口；不做逐帧批量结算（查询按需调用）。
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
        /// 单元信息串——空间地图不参与观测输出，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_Unit_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 画面帧片段——对外表现由实体壳承担，系统保持内敛，返回空串。
        /// </summary>
        /// <returns>空串。</returns>
        public string Get_View()
        {
            return string.Empty;
        }

        /// <summary>
        /// 实体创建通知——建槽：标志置占用、坐标归零、半径从模板拷入；越界或重复建槽即出声并跳过。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="unit_id">实体对应的单元实例号。</param>
        public void On_Created(int entity_id, int unit_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                Write_Log(Log_Levels.Log_Level_Err, "建槽实体槽号越界 #" + entity_id.ToString());
                return;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] != 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "重复建槽已跳过 #" + entity_id.ToString());
                return;
            }
            flags[entity_id] = 1;
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            pos[base_index] = 0;
            pos[base_index + 1] = 0;
            pos[base_index + 2] = 0;
            Span<int> radius = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            radius[entity_id] = Read_Template_Radius(entity_id);
            Span<int> used = data.Get_Int(KSM_Space_Blocks.Used_Count);
            used[0] = used[0] + 1;
        }

        /// <summary>
        /// 实体销毁通知——清槽：标志与属性复位、活跃数减一；槽号越界或本就为空即出声并跳过。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        public void On_Destroyed(int entity_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                Write_Log(Log_Levels.Log_Level_Err, "清槽实体槽号越界 #" + entity_id.ToString());
                return;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "清槽未命中 #" + entity_id.ToString());
                return;
            }
            Clear_Slot(data, entity_id);
        }

        /// <summary>
        /// 落位——落位必须有解：界外夹取、被占用则找最近可站位置、全图无解落原点。
        /// 槽必须先由实体服务建好（创建通知），未建槽即拒。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="wanted">想放的位置。</param>
        /// <param name="placed">实际落位。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Place(int entity_id, KSM_Point wanted, out KSM_Point placed)
        {
            placed = KSM_Point.Zero;
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Slot_Result.Slot_Entity_Out_Of_Range;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            long radius = radius_block[entity_id];
            KSM_Placement.Resolve(_map, wanted, radius, this, out placed);
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            pos[base_index] = placed.X;
            pos[base_index + 1] = placed.Y;
            pos[base_index + 2] = placed.Z;
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 显式清槽——把实体暂时移出世界但保留实体本身（销毁路径由 On_Destroyed 自动清槽，无需本方法）。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Release(int entity_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Slot_Result.Slot_Entity_Out_Of_Range;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            Clear_Slot(data, entity_id);
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 当前已占用槽数——读计数块，免全表扫。
        /// </summary>
        /// <returns>占用数。</returns>
        public int Get_Used_Count()
        {
            I_Data_Space data = Require_Data();
            Span<int> used = data.Get_Int(KSM_Space_Blocks.Used_Count);
            return used[0];
        }

        /// <summary>
        /// 取出全部已占用实体槽号——按槽号升序写出，超出缓冲即截断。
        /// </summary>
        /// <param name="result">结果缓冲。</param>
        /// <returns>占用总数（可能大于缓冲长度）。</returns>
        public int Get_All_Entity_Ids(Span<int> result)
        {
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            int count = 0;
            for (int i = 1; i < flags.Length; i = i + 1)
            {
                if (flags[i] == 0)
                {
                    continue;
                }
                if (count < result.Length)
                {
                    result[count] = i;
                }
                count = count + 1;
            }
            return count;
        }

        /// <summary>
        /// 该实体槽是否已占用——下标寻址，O(1)。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>已占用返回 true；越界返回 false。</returns>
        public bool Has_Entity(int entity_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                return false;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// 写实体位置——越界即拒绝（不夹取），避免边缘静默位移。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="position">新位置。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Set_Position(int entity_id, KSM_Point position)
        {
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Slot_Result.Slot_Entity_Out_Of_Range;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            pos[base_index] = position.X;
            pos[base_index + 1] = position.Y;
            pos[base_index + 2] = position.Z;
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 读实体位置——未命中返回原点。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>位置；未命中为原点。</returns>
        public KSM_Point Get_Position(int entity_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Point.Zero;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Point.Zero;
            }
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            return new KSM_Point(pos[base_index], pos[base_index + 1], pos[base_index + 2]);
        }

        /// <summary>
        /// 写实体半径——半径通常来自模板、创建后不变；本方法供缩放类玩法显式改写。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="radius">半径（千分位定点，不可为负）。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Set_Radius(int entity_id, int radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Slot_Result.Slot_Entity_Out_Of_Range;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            radius_block[entity_id] = radius;
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 读实体半径——未命中返回 0。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>半径；未命中为 0。</returns>
        public int Get_Radius(int entity_id)
        {
            if (Is_In_Range(entity_id) == false)
            {
                return 0;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return 0;
            }
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            return radius_block[entity_id];
        }

        /// <summary>
        /// 地图世界宽度（千分位定点）——X 坐标域为 [0, 世界宽度)。
        /// </summary>
        /// <returns>世界宽度。</returns>
        public long Get_World_Extent_X()
        {
            return _map.World_Extent_X;
        }

        /// <summary>
        /// 地图世界高度（千分位定点）——Y 坐标域为 [0, 世界高度)。
        /// </summary>
        /// <returns>世界高度。</returns>
        public long Get_World_Extent_Y()
        {
            return _map.World_Extent_Y;
        }

        /// <summary>
        /// 取子格通行等级——越界返回 Block_Exist。
        /// </summary>
        /// <param name="sx">子格 X 下标。</param>
        /// <param name="sy">子格 Y 下标。</param>
        /// <returns>通行等级。</returns>
        public Pass_Level Get_Pass_Level(int sx, int sy)
        {
            return _map.Get_Pass_Level(sx, sy);
        }

        /// <summary>
        /// 圆形区域是否可站——只看静态网格。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        /// <returns>可站返回 true。</returns>
        public bool Can_Stand(KSM_Point center, long radius)
        {
            return KSM_Grid_Query.Can_Stand(_map, center, radius);
        }

        /// <summary>
        /// 圆形范围检索——命中实体按槽号升序写入结果，超出缓冲即截断。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        /// <param name="result">结果缓冲。</param>
        /// <returns>命中总数（可能大于缓冲长度）。</returns>
        public int Get_Near_Circle(KSM_Point center, long radius, Span<int> result)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            int hit = 0;
            for (int i = 1; i < flags.Length; i = i + 1)
            {
                if (flags[i] == 0)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long dx = pos[base_index] - center.X;
                long dy = pos[base_index + 1] - center.Y;
                long reach = radius + radius_block[i];
                if (dx * dx + dy * dy <= reach * reach)
                {
                    hit = Insert_Sorted(result, hit, i);
                }
            }
            return hit;
        }

        /// <summary>
        /// 矩形范围检索——命中实体按槽号升序写入结果，超出缓冲即截断。
        /// </summary>
        /// <param name="min">矩形最小角。</param>
        /// <param name="max">矩形最大角。</param>
        /// <param name="result">结果缓冲。</param>
        /// <returns>命中总数（可能大于缓冲长度）。</returns>
        public int Get_Near_Box(KSM_Point min, KSM_Point max, Span<int> result)
        {
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            int hit = 0;
            for (int i = 1; i < flags.Length; i = i + 1)
            {
                if (flags[i] == 0)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long radius = radius_block[i];
                long x = pos[base_index];
                long y = pos[base_index + 1];
                if (x + radius < min.X || x - radius > max.X)
                {
                    continue;
                }
                if (y + radius < min.Y || y - radius > max.Y)
                {
                    continue;
                }
                hit = Insert_Sorted(result, hit, i);
            }
            return hit;
        }

        /// <summary>
        /// 移动解析——按静态网格与已放置实体求各轴允许位移；只返回结果，不写回槽。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="dx">期望的平面 X 位移。</param>
        /// <param name="dy">期望的平面 Y 位移。</param>
        /// <param name="out_dx">实际允许的 X 位移。</param>
        /// <param name="out_dy">实际允许的 Y 位移。</param>
        /// <returns>移动结果。</returns>
        public KSM_Move_Result Resolve_Move(int entity_id, long dx, long dy, out long out_dx, out long out_dy)
        {
            out_dx = 0;
            out_dy = 0;
            if (Is_In_Range(entity_id) == false)
            {
                return KSM_Move_Result.Move_Not_Found;
            }
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            if (flags[entity_id] == 0)
            {
                return KSM_Move_Result.Move_Not_Found;
            }
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            KSM_Point from = new KSM_Point(pos[base_index], pos[base_index + 1], pos[base_index + 2]);
            long radius = radius_block[entity_id];
            return KSM_Grid_Query.Resolve_Move(_map, from, dx, dy, radius, out out_dx, out out_dy);
        }

        /// <summary>
        /// 给定圆是否与已放置实体重叠——圆-圆距离平方判定。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        /// <param name="exclude_entity_id">需要排除的实体槽号；0 表示不排除。</param>
        /// <returns>重叠返回 true。</returns>
        public bool Overlaps(KSM_Point center, long radius, int exclude_entity_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            for (int i = 1; i < flags.Length; i = i + 1)
            {
                if (flags[i] == 0 || i == exclude_entity_id)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long dx = pos[base_index] - center.X;
                long dy = pos[base_index + 1] - center.Y;
                long reach = radius + radius_block[i];
                if (dx * dx + dy * dy <= reach * reach)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 读取模板半径——实体服务是模板的唯一来源；未绑定即出声并按 0 处理。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>半径（千分位定点）。</returns>
        private int Read_Template_Radius(int entity_id)
        {
            if (_source == null)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "实体服务未绑定，半径按 0 处理 #" + entity_id.ToString());
                return 0;
            }
            long radius = _source.Get_Radius(entity_id);
            if (radius > int.MaxValue)
            {
                Write_Log(Log_Levels.Log_Level_Warn, "模板半径超出 int 表示范围，已钳制 #" + entity_id.ToString());
                return int.MaxValue;
            }
            return (int)radius;
        }

        /// <summary>
        /// 清一格槽——标志与属性复位、活跃数减一。
        /// </summary>
        /// <param name="data">数据区入口。</param>
        /// <param name="entity_id">实体槽号。</param>
        private static void Clear_Slot(I_Data_Space data, int entity_id)
        {
            Span<int> flags = data.Get_Int(KSM_Space_Blocks.Slot_Flags);
            flags[entity_id] = 0;
            Span<long> pos = data.Get_Long(KSM_Space_Blocks.Slot_Pos);
            int base_index = entity_id * KSM_Space_Blocks.Slot_Long_Count;
            pos[base_index] = 0;
            pos[base_index + 1] = 0;
            pos[base_index + 2] = 0;
            Span<int> radius_block = data.Get_Int(KSM_Space_Blocks.Slot_Radius);
            radius_block[entity_id] = 0;
            Span<int> used = data.Get_Int(KSM_Space_Blocks.Used_Count);
            if (used[0] > 0)
            {
                used[0] = used[0] - 1;
            }
        }

        /// <summary>
        /// 槽号是否在合法区间——<c>1..Slot_Capacity</c>（0 保留为空哨兵）。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>合法返回 true。</returns>
        private static bool Is_In_Range(int entity_id)
        {
            if (entity_id < 1 || entity_id > KSM_Space_Blocks.Slot_Capacity)
            {
                return false;
            }
            return true;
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
            _core.Log.Log_Write(level, "space.map", context);
        }

        /// <summary>
        /// 取数据区入口——未绑定时视为编码错误，直接抛异常。
        /// </summary>
        private I_Data_Space Require_Data()
        {
            if (_data == null)
            {
                throw new InvalidOperationException("数据区入口尚未绑定 ｜ 请先调用 Bind_Data 或跑一帧 Tick");
            }
            return _data;
        }

        /// <summary>
        /// 按槽号升序插入结果缓冲——结果集很小，插入排序；缓冲满即截断。
        /// </summary>
        private static int Insert_Sorted(Span<int> result, int count, int entity_id)
        {
            if (count < result.Length)
            {
                int index = count;
                while (index > 0 && result[index - 1] > entity_id)
                {
                    result[index] = result[index - 1];
                    index = index - 1;
                }
                result[index] = entity_id;
            }
            return count + 1;
        }
    }
}
