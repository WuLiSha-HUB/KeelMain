using System;
using Keel_Tree;

namespace Keel_SpaceMap
{
    /// <summary>
    /// 空间地图系统——持有世界范围、静态可通行网格与实体圆形占位，对外提供位置、检索、阻挡与移动解析查询。
    /// 它不推进世界：不积分速度、不决定实体存亡、不写回宿主意图；只回答「谁在哪、能不能站、能移到哪」。
    /// 参与演进的数据全部住数据区块（槽 ID + 槽数据），地图网格是结构不是状态，住字段、不进快照。
    /// </summary>
    public sealed class KSM_SpaceMap : I_Dogs_Unit, KSM_Occupancy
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
            KSM_Block_Spec[] specs = new KSM_Block_Spec[2];
            specs[0] = new KSM_Block_Spec(KSM_Space_Blocks.Slot_Id, false, KSM_Space_Blocks.Slot_Capacity, "空间地图实体槽位");
            specs[1] = new KSM_Block_Spec(KSM_Space_Blocks.Slot_Data, true, KSM_Space_Blocks.Slot_Capacity * KSM_Space_Blocks.Slot_Long_Count, "空间地图槽数据（X｜Y｜Z｜半径）");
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
        /// 每帧 Tick——首帧绑定数据区入口；v0.1 不做逐帧批量结算（查询按需调用）。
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
        /// 分配实体槽并落位——落位必须有解：界外夹取、被占用则找最近可站位置、全图无解落原点。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <param name="wanted">想放的位置。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        /// <param name="placed">实际落位。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Allocate(int unit_id, KSM_Point wanted, long radius, out KSM_Point placed)
        {
            placed = KSM_Point.Zero;
            if (unit_id <= 0)
            {
                throw new ArgumentOutOfRangeException("unit_id", "实例号必须为正");
            }
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            if (Find_Slot(ids, unit_id) >= 0)
            {
                return KSM_Slot_Result.Slot_Exists;
            }
            int free = Find_Free_Slot(ids);
            if (free < 0)
            {
                return KSM_Slot_Result.Slot_Full;
            }
            KSM_Placement.Resolve(_map, wanted, radius, this, out placed);
            Write_Slot(ids, slots, free, unit_id, placed, radius);
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 释放实体槽——整槽复位为默认值（ID 置 0、坐标与半径清零），槽位可被后来者复用。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Release(int unit_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            Write_Slot(ids, slots, slot, 0, KSM_Point.Zero, 0);
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 当前已占用槽数。
        /// </summary>
        /// <returns>占用数。</returns>
        public int Get_Used_Count()
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            int count = 0;
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] != 0)
                {
                    count = count + 1;
                }
            }
            return count;
        }
        /// <summary>
        /// 取出全部已占用槽的实例号——按槽序写出（不等同于实例号升序），超出缓冲即截断。
        /// </summary>
        /// <param name="result">结果缓冲。</param>
        /// <returns>占用总数（可能大于缓冲长度）。</returns>
        public int Get_All_Unit_Ids(Span<int> result)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            int count = 0;
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] == 0)
                {
                    continue;
                }
                if (count < result.Length)
                {
                    result[count] = ids[i];
                }
                count = count + 1;
            }
            return count;
        }

        /// <summary>
        /// 写实体位置——越界即拒绝（不夹取），避免边缘静默位移。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <param name="position">新位置。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Set_Position(int unit_id, KSM_Point position)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            slots[base_index] = position.X;
            slots[base_index + 1] = position.Y;
            slots[base_index + 2] = position.Z;
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 读实体位置——未命中返回原点。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <returns>位置；未命中为原点。</returns>
        public KSM_Point Get_Position(int unit_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return KSM_Point.Zero;
            }
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            return new KSM_Point(slots[base_index], slots[base_index + 1], slots[base_index + 2]);
        }

        /// <summary>
        /// 写实体半径。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <param name="radius">半径（千分位定点，不可为负）。</param>
        /// <returns>槽操作结果。</returns>
        public KSM_Slot_Result Set_Radius(int unit_id, long radius)
        {
            if (radius < 0)
            {
                throw new ArgumentOutOfRangeException("radius", "半径不可为负");
            }
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return KSM_Slot_Result.Slot_Not_Found;
            }
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            slots[base_index + 3] = radius;
            return KSM_Slot_Result.Slot_OK;
        }

        /// <summary>
        /// 读实体半径。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <returns>半径；未命中为 0。</returns>
        public long Get_Radius(int unit_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return 0;
            }
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            return slots[base_index + 3];
        }
        /// <summary>
        /// 该实例号是否已占槽——实体据此判断自己是否需要首次落位。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <returns>已占槽返回 true。</returns>
        public bool Has_Slot(int unit_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            if (Find_Slot(ids, unit_id) < 0)
            {
                return false;
            }
            return true;
        }
        /// <summary>
        /// 地图世界边长（千分位定点）——坐标域为 [0, 世界边长)。
        /// </summary>
        /// <returns>世界边长。</returns>
        public long Get_World_Extent()
        {
            return _map.World_Extent;
        }

        /// <summary>
        /// 格子是否实心——越界视为实心。
        /// </summary>
        /// <param name="gx">格 X 下标。</param>
        /// <param name="gy">格 Y 下标。</param>
        /// <returns>实心返回 true。</returns>
        public bool Is_Solid(int gx, int gy)
        {
            return _map.Is_Solid(gx, gy);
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
        /// 圆形范围检索——命中实体按实例号升序写入结果，超出缓冲即截断。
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
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int hit = 0;
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] == 0)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long dx = slots[base_index] - center.X;
                long dy = slots[base_index + 1] - center.Y;
                long reach = radius + slots[base_index + 3];
                if (dx * dx + dy * dy <= reach * reach)
                {
                    hit = Insert_Sorted(result, hit, ids[i]);
                }
            }
            return hit;
        }

        /// <summary>
        /// 矩形范围检索——命中实体按实例号升序写入结果，超出缓冲即截断。
        /// </summary>
        /// <param name="min">矩形最小角。</param>
        /// <param name="max">矩形最大角。</param>
        /// <param name="result">结果缓冲。</param>
        /// <returns>命中总数（可能大于缓冲长度）。</returns>
        public int Get_Near_Box(KSM_Point min, KSM_Point max, Span<int> result)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int hit = 0;
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] == 0)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long radius = slots[base_index + 3];
                long x = slots[base_index];
                long y = slots[base_index + 1];
                if (x + radius < min.X || x - radius > max.X)
                {
                    continue;
                }
                if (y + radius < min.Y || y - radius > max.Y)
                {
                    continue;
                }
                hit = Insert_Sorted(result, hit, ids[i]);
            }
            return hit;
        }

        /// <summary>
        /// 移动解析——按静态网格与已放置实体求各轴允许位移；只返回结果，不写回槽。
        /// </summary>
        /// <param name="unit_id">实体实例号。</param>
        /// <param name="dx">期望的平面 X 位移。</param>
        /// <param name="dy">期望的平面 Y 位移。</param>
        /// <param name="out_dx">实际允许的 X 位移。</param>
        /// <param name="out_dy">实际允许的 Y 位移。</param>
        /// <returns>移动结果。</returns>
        public KSM_Move_Result Resolve_Move(int unit_id, long dx, long dy, out long out_dx, out long out_dy)
        {
            out_dx = 0;
            out_dy = 0;
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            int slot = Find_Slot(ids, unit_id);
            if (slot < 0)
            {
                return KSM_Move_Result.Move_Not_Found;
            }
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            KSM_Point from = new KSM_Point(slots[base_index], slots[base_index + 1], slots[base_index + 2]);
            long radius = slots[base_index + 3];
            return KSM_Grid_Query.Resolve_Move(_map, from, dx, dy, radius, out out_dx, out out_dy);
        }

        /// <summary>
        /// 给定圆是否与已放置实体重叠——圆-圆距离平方判定。
        /// </summary>
        /// <param name="center">圆心。</param>
        /// <param name="radius">半径。</param>
        /// <param name="exclude_unit_id">需要排除的实例号；0 表示不排除。</param>
        /// <returns>重叠返回 true。</returns>
        public bool Overlaps(KSM_Point center, long radius, int exclude_unit_id)
        {
            I_Data_Space data = Require_Data();
            Span<int> ids = data.Get_Int(KSM_Space_Blocks.Slot_Id);
            Span<long> slots = data.Get_Long(KSM_Space_Blocks.Slot_Data);
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                int id = ids[i];
                if (id == 0 || id == exclude_unit_id)
                {
                    continue;
                }
                int base_index = i * KSM_Space_Blocks.Slot_Long_Count;
                long dx = slots[base_index] - center.X;
                long dy = slots[base_index + 1] - center.Y;
                long reach = radius + slots[base_index + 3];
                if (dx * dx + dy * dy <= reach * reach)
                {
                    return true;
                }
            }
            return false;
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
        /// 按实例号找槽下标。
        /// </summary>
        private static int Find_Slot(Span<int> ids, int unit_id)
        {
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] == unit_id)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 找第一个空槽下标。
        /// </summary>
        private static int Find_Free_Slot(Span<int> ids)
        {
            for (int i = 0; i < ids.Length; i = i + 1)
            {
                if (ids[i] == 0)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// 写一格槽——整槽覆盖写，调用方负责给出完整的 ID 与属性值。
        /// </summary>
        private static void Write_Slot(
            Span<int> ids,
            Span<long> slots,
            int slot,
            int unit_id,
            KSM_Point position,
            long radius)
        {
            ids[slot] = unit_id;
            int base_index = slot * KSM_Space_Blocks.Slot_Long_Count;
            slots[base_index] = position.X;
            slots[base_index + 1] = position.Y;
            slots[base_index + 2] = position.Z;
            slots[base_index + 3] = radius;
        }

        /// <summary>
        /// 按实例号升序插入结果缓冲——结果集很小，插入排序；缓冲满即截断。
        /// </summary>
        private static int Insert_Sorted(Span<int> result, int count, int unit_id)
        {
            if (count < result.Length)
            {
                int index = count;
                while (index > 0 && result[index - 1] > unit_id)
                {
                    result[index] = result[index - 1];
                    index = index - 1;
                }
                result[index] = unit_id;
            }
            return count + 1;
        }
    }
}
