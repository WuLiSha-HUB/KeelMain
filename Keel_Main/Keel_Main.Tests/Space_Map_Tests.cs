using System;
using System.Collections.Generic;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 空间地图 Unit 壳——建槽 / 清槽、块读写、范围检索与移动解析的对外判据。
    /// 数据区与实体服务查询面均用最小替身，验证成员只依赖 Tree 契约与实体服务窄接口。
    /// </summary>
    public class Space_Map_Tests
    {
        /// <summary>
        /// 建槽后落位——槽占用、坐标写入、半径来自模板。
        /// </summary>
        [Fact]
        public void Create_Should_Write_Slot()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            KSM_Point placed = KSM_Point.Zero;
            source.Set_Radius(1, 50);
            system.On_Created(1, 101);
            KSM_Slot_Result result = system.Place(1, new KSM_Point(500, 500, 0), out placed);
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            Assert.Equal(1, system.Get_Used_Count());
            Assert.Equal(50, system.Get_Radius(1));
            Assert.Equal(placed.X, system.Get_Position(1).X);
        }

        /// <summary>
        /// 重复建槽被忽略——活跃数不重复累加。
        /// </summary>
        [Fact]
        public void Create_Should_Ignore_Duplicate()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            source.Set_Radius(1, 50);
            system.On_Created(1, 101);
            system.On_Created(1, 102);
            Assert.Equal(1, system.Get_Used_Count());
        }

        /// <summary>
        /// 槽号越界即拒——0 与超出容量都属非法槽号。
        /// </summary>
        [Fact]
        public void Place_Should_Report_Out_Of_Range()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Slot_Result zero = system.Place(0, new KSM_Point(500, 500, 0), out placed);
            KSM_Slot_Result too_big = system.Place(KSM_Space_Blocks.Slot_Capacity + 1, new KSM_Point(500, 500, 0), out placed);
            Assert.Equal(KSM_Slot_Result.Slot_Entity_Out_Of_Range, zero);
            Assert.Equal(KSM_Slot_Result.Slot_Entity_Out_Of_Range, too_big);
        }

        /// <summary>
        /// 未建槽即落位——报未找到。
        /// </summary>
        [Fact]
        public void Place_Should_Report_Not_Found()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            KSM_Point placed = KSM_Point.Zero;
            KSM_Slot_Result result = system.Place(9, new KSM_Point(500, 500, 0), out placed);
            Assert.Equal(KSM_Slot_Result.Slot_Not_Found, result);
        }

        /// <summary>
        /// 销毁通知自动清槽——活跃数回落、属性归零。
        /// </summary>
        [Fact]
        public void Destroy_Should_Clear_Slot()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 4, 500, 500, 50);
            system.On_Destroyed(4);
            Assert.Equal(0, system.Get_Used_Count());
            Assert.Equal(0, system.Get_Radius(4));
            Assert.False(system.Has_Entity(4));
        }

        /// <summary>
        /// 释放后槽复位、占用数回落、位置读回原点。
        /// </summary>
        [Fact]
        public void Release_Should_Clear_Slot()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 7, 500, 500, 50);
            KSM_Slot_Result result = system.Release(7);
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            Assert.Equal(0, system.Get_Used_Count());
            Assert.Equal(0, system.Get_Radius(7));
            Assert.Equal(0, system.Get_Position(7).X);
        }

        /// <summary>
        /// 释放不存在的槽即报未命中。
        /// </summary>
        [Fact]
        public void Release_Should_Report_Not_Found()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            KSM_Slot_Result result = system.Release(42);
            Assert.Equal(KSM_Slot_Result.Slot_Not_Found, result);
        }

        /// <summary>
        /// 占用判定走下标——未建槽与越界都返回 false。
        /// </summary>
        [Fact]
        public void Has_Entity_Should_Be_Indexed()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 12, 500, 500, 50);
            Assert.True(system.Has_Entity(12));
            Assert.False(system.Has_Entity(13));
            Assert.False(system.Has_Entity(0));
            Assert.False(system.Has_Entity(KSM_Space_Blocks.Slot_Capacity + 1));
        }

        /// <summary>
        /// 位置写入读回一致。
        /// </summary>
        [Fact]
        public void Set_Position_Should_Round_Trip()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 3, 500, 500, 50);
            KSM_Slot_Result result = system.Set_Position(3, new KSM_Point(1200, 1500, 300));
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            KSM_Point read = system.Get_Position(3);
            Assert.Equal(1200, read.X);
            Assert.Equal(1500, read.Y);
            Assert.Equal(300, read.Z);
        }

        /// <summary>
        /// 圆范围检索——命中按槽号升序，超出缓冲的计数仍然准确。
        /// </summary>
        [Fact]
        public void Get_Near_Circle_Should_Return_Sorted()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 9, 500, 500, 50);
            Create_At(system, source, 3, 600, 500, 50);
            Create_At(system, source, 5, 1500, 1500, 50);
            int[] buffer = new int[8];
            int hit = system.Get_Near_Circle(new KSM_Point(550, 500, 0), 400, new Span<int>(buffer));
            Assert.Equal(2, hit);
            Assert.Equal(3, buffer[0]);
            Assert.Equal(9, buffer[1]);
        }

        /// <summary>
        /// 矩形范围检索——只命中框内实体。
        /// </summary>
        [Fact]
        public void Get_Near_Box_Should_Filter()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 1, 500, 500, 50);
            Create_At(system, source, 2, 1500, 1500, 50);
            int[] buffer = new int[4];
            int hit = system.Get_Near_Box(
                new KSM_Point(400, 400, 0),
                new KSM_Point(700, 700, 0),
                new Span<int>(buffer));
            Assert.Equal(1, hit);
            Assert.Equal(1, buffer[0]);
        }

        /// <summary>
        /// 重叠判定可按槽号排除自身。
        /// </summary>
        [Fact]
        public void Overlaps_Should_Exclude_Self()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 1, 500, 500, 50);
            Assert.True(system.Overlaps(new KSM_Point(520, 500, 0), 50, 0));
            Assert.False(system.Overlaps(new KSM_Point(520, 500, 0), 50, 1));
        }

        /// <summary>
        /// 移动解析命中槽后按网格给出允许位移。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Use_Slot()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Create_At(system, source, 1, 500, 500, 50);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = system.Resolve_Move(1, 100, -100, out out_dx, out out_dy);
            Assert.Equal(KSM_Move_Result.Move_OK, result);
            Assert.Equal(100, out_dx);
            Assert.Equal(-100, out_dy);
        }

        /// <summary>
        /// 移动解析未命中槽即报未找到。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Report_Not_Found()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            long out_dx = 0;
            long out_dy = 0;
            KSM_Move_Result result = system.Resolve_Move(77, 100, 0, out out_dx, out out_dy);
            Assert.Equal(KSM_Move_Result.Move_Not_Found, result);
        }

        /// <summary>
        /// 系统保持内敛——View 与 Info 空串、不接指令。
        /// </summary>
        [Fact]
        public void System_Should_Stay_Internal()
        {
            Fake_Entity_Source source = new Fake_Entity_Source();
            KSM_SpaceMap system = New_System(Test_Maps.Open(20), source);
            Assert.Equal(string.Empty, system.Get_View());
            Assert.Equal(string.Empty, system.Get_Unit_Info());
            Assert.Empty(system.Get_Command_Codes());
            Assert.Null(system.Get_Command_Delegate(1));
        }

        /// <summary>
        /// 建槽并落位——半径从实体服务查询面拷入。
        /// </summary>
        /// <param name="system">系统实例。</param>
        /// <param name="source">实体服务查询面替身。</param>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="x">落位 X。</param>
        /// <param name="y">落位 Y。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        private static void Create_At(
            KSM_SpaceMap system,
            Fake_Entity_Source source,
            int entity_id,
            long x,
            long y,
            int radius)
        {
            source.Set_Radius(entity_id, radius);
            system.On_Created(entity_id, entity_id + 1000);
            KSM_Point placed = KSM_Point.Zero;
            system.Place(entity_id, new KSM_Point(x, y, 0), out placed);
        }

        /// <summary>
        /// 建一个已绑数据区与实体服务查询面的系统——块按规格开辟。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <param name="source">实体服务查询面替身。</param>
        /// <returns>系统实例。</returns>
        private static KSM_SpaceMap New_System(KSM_Map_Data map, Fake_Entity_Source source)
        {
            I_Data_Space data = new Fake_Data_Space();
            KSM_Block_Spec[] specs = KSM_SpaceMap.Get_Block_Spec();
            for (int i = 0; i < specs.Length; i = i + 1)
            {
                if (specs[i].Is_Long == true)
                {
                    data.Add_Block_Long(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else
                {
                    data.Add_Block_Int(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
            }
            KSM_SpaceMap system = new KSM_SpaceMap(map);
            system.Bind_Data(data);
            system.Bind_Entity_Source(source);
            return system;
        }
    }

    /// <summary>
    /// 实体服务查询面替身——按槽号给出模板半径，验证空间地图只依赖窄接口。
    /// </summary>
    internal sealed class Fake_Entity_Source : KE_Entity_Source
    {
        /// <summary>
        /// 每槽模板半径。
        /// </summary>
        private readonly Dictionary<int, long> _radius = new Dictionary<int, long>();

        /// <summary>
        /// 设置某槽的模板半径。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <param name="radius">半径（千分位定点）。</param>
        public void Set_Radius(int entity_id, long radius)
        {
            _radius[entity_id] = radius;
        }

        /// <summary>
        /// 按槽号取单元实例号——替身按「槽号 + 1000」约定。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>单元实例号。</returns>
        public int Get_Unit_Id(int entity_id)
        {
            return entity_id + 1000;
        }

        /// <summary>
        /// 按槽号取模板半径。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>半径；未设置即 0。</returns>
        public long Get_Radius(int entity_id)
        {
            long radius = 0;
            if (_radius.TryGetValue(entity_id, out radius) == false)
            {
                return 0;
            }
            return radius;
        }

        /// <summary>
        /// 该槽是否存在——替身按半径表判定。
        /// </summary>
        /// <param name="entity_id">实体槽号。</param>
        /// <returns>存在返回 true。</returns>
        public bool Has_Entity(int entity_id)
        {
            return _radius.ContainsKey(entity_id);
        }
    }

    /// <summary>
    /// 数据区替身——只实现 int / long 块，用于验证成员只依赖 Tree 契约。
    /// </summary>
    internal sealed class Fake_Data_Space : I_Data_Space
    {
        /// <summary>
        /// int 块表。
        /// </summary>
        private readonly Dictionary<int, int[]> _ints = new Dictionary<int, int[]>();

        /// <summary>
        /// long 块表。
        /// </summary>
        private readonly Dictionary<int, long[]> _longs = new Dictionary<int, long[]>();

        /// <summary>
        /// 注册 int 块。
        /// </summary>
        public void Add_Block_Int(int id, int length, string note)
        {
            _ints.Add(id, new int[length]);
        }

        /// <summary>
        /// 注册 long 块。
        /// </summary>
        public void Add_Block_Long(int id, int length, string note)
        {
            _longs.Add(id, new long[length]);
        }

        /// <summary>
        /// 注册 bool 块——替身不需要。
        /// </summary>
        public void Add_Block_Bool(int id, int length, string note)
        {
            throw new NotSupportedException("替身不支持 bool 块");
        }

        /// <summary>
        /// 注册 string 块——替身不需要。
        /// </summary>
        public void Add_Block_Str(int id, int length, string note)
        {
            throw new NotSupportedException("替身不支持 string 块");
        }

        /// <summary>
        /// 取 int 块。
        /// </summary>
        public Span<int> Get_Int(int id)
        {
            return new Span<int>(_ints[id]);
        }

        /// <summary>
        /// 取 long 块。
        /// </summary>
        public Span<long> Get_Long(int id)
        {
            return new Span<long>(_longs[id]);
        }

        /// <summary>
        /// 取 bool 块——替身不需要。
        /// </summary>
        public Span<bool> Get_Bool(int id)
        {
            throw new NotSupportedException("替身不支持 bool 块");
        }

        /// <summary>
        /// 取 string 块——替身不需要。
        /// </summary>
        public Span<string> Get_Str(int id)
        {
            throw new NotSupportedException("替身不支持 string 块");
        }

        /// <summary>
        /// 只读取 int 块。
        /// </summary>
        public ReadOnlySpan<int> Get_Int_Read(int id)
        {
            return new ReadOnlySpan<int>(_ints[id]);
        }

        /// <summary>
        /// 只读取 long 块。
        /// </summary>
        public ReadOnlySpan<long> Get_Long_Read(int id)
        {
            return new ReadOnlySpan<long>(_longs[id]);
        }

        /// <summary>
        /// 只读取 bool 块——替身不需要。
        /// </summary>
        public ReadOnlySpan<bool> Get_Bool_Read(int id)
        {
            throw new NotSupportedException("替身不支持 bool 块");
        }

        /// <summary>
        /// 只读取 string 块——替身不需要。
        /// </summary>
        public ReadOnlySpan<string> Get_Str_Read(int id)
        {
            throw new NotSupportedException("替身不支持 string 块");
        }

        /// <summary>
        /// 释放块。
        /// </summary>
        public void Release_Block(int id)
        {
            _ints.Remove(id);
            _longs.Remove(id);
        }

        /// <summary>
        /// 台账查询——替身不提供。
        /// </summary>
        public string Get_Space_Info()
        {
            return string.Empty;
        }

        /// <summary>
        /// 整区打包——替身不提供。
        /// </summary>
        public string Get_Pack()
        {
            return string.Empty;
        }

        /// <summary>
        /// 整区恢复——替身不提供。
        /// </summary>
        public Unpack_Result Set_Unpack(string pack)
        {
            return Unpack_Result.Unpack_OK;
        }
    }
}
