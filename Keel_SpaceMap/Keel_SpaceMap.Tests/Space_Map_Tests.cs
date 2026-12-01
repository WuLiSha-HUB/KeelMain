using System;
using System.Collections.Generic;
using Keel_SpaceMap;
using Keel_Tree;
using Xunit;

namespace Keel_SpaceMap.Tests
{
    /// <summary>
    /// 空间地图 Unit 壳——槽管理、块读写、范围检索与移动解析的对外判据。
    /// 数据区用最小替身（只实现 int / long 块），验证成员只依赖 Tree 契约。
    /// </summary>
    public class Space_Map_Tests
    {
        /// <summary>
        /// 分配空槽——落位写入、占用数加一。
        /// </summary>
        [Fact]
        public void Allocate_Should_Write_Slot()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            KSM_Slot_Result result = system.Allocate(1, new KSM_Point(500, 500, 0), 50, out placed);
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            Assert.Equal(1, system.Get_Used_Count());
            Assert.Equal(50, system.Get_Radius(1));
        }

        /// <summary>
        /// 同一实例号重复分配被拒。
        /// </summary>
        [Fact]
        public void Allocate_Should_Reject_Duplicate()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(1, new KSM_Point(500, 500, 0), 50, out placed);
            KSM_Slot_Result result = system.Allocate(1, new KSM_Point(900, 900, 0), 50, out placed);
            Assert.Equal(KSM_Slot_Result.Slot_Exists, result);
        }

        /// <summary>
        /// 槽满即拒绝——容量 64。
        /// </summary>
        [Fact]
        public void Allocate_Should_Report_Full()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(40));
            KSM_Point placed = KSM_Point.Zero;
            for (int i = 1; i <= KSM_Space_Blocks.Slot_Capacity; i = i + 1)
            {
                KSM_Slot_Result ok = system.Allocate(i, new KSM_Point(300 + (i % 8) * 100, 300 + (i / 8) * 100, 0), 10, out placed);
                Assert.Equal(KSM_Slot_Result.Slot_OK, ok);
            }
            KSM_Slot_Result overflow = system.Allocate(999, new KSM_Point(500, 500, 0), 10, out placed);
            Assert.Equal(KSM_Slot_Result.Slot_Full, overflow);
        }

        /// <summary>
        /// 释放后槽复位、占用数回落、位置读回原点。
        /// </summary>
        [Fact]
        public void Release_Should_Clear_Slot()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(7, new KSM_Point(500, 500, 0), 50, out placed);
            KSM_Slot_Result result = system.Release(7);
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            Assert.Equal(0, system.Get_Used_Count());
            Assert.Equal(0, system.Get_Radius(7));
            Assert.Equal(0, system.Get_Position(7).X);
        }

        /// <summary>
        /// 释放不存在的实例号即报未命中。
        /// </summary>
        [Fact]
        public void Release_Should_Report_Not_Found()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Slot_Result result = system.Release(42);
            Assert.Equal(KSM_Slot_Result.Slot_Not_Found, result);
        }

        /// <summary>
        /// 位置写入读回一致。
        /// </summary>
        [Fact]
        public void Set_Position_Should_Round_Trip()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(3, new KSM_Point(500, 500, 0), 50, out placed);
            KSM_Slot_Result result = system.Set_Position(3, new KSM_Point(1200, 1500, 300));
            Assert.Equal(KSM_Slot_Result.Slot_OK, result);
            KSM_Point read = system.Get_Position(3);
            Assert.Equal(1200, read.X);
            Assert.Equal(1500, read.Y);
            Assert.Equal(300, read.Z);
        }

        /// <summary>
        /// 圆范围检索——命中按实例号升序，超出缓冲的计数仍然准确。
        /// </summary>
        [Fact]
        public void Get_Near_Circle_Should_Return_Sorted()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(9, new KSM_Point(500, 500, 0), 50, out placed);
            system.Allocate(3, new KSM_Point(600, 500, 0), 50, out placed);
            system.Allocate(5, new KSM_Point(1500, 1500, 0), 50, out placed);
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
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(1, new KSM_Point(500, 500, 0), 50, out placed);
            system.Allocate(2, new KSM_Point(1500, 1500, 0), 50, out placed);
            int[] buffer = new int[4];
            int hit = system.Get_Near_Box(
                new KSM_Point(400, 400, 0),
                new KSM_Point(700, 700, 0),
                new Span<int>(buffer));
            Assert.Equal(1, hit);
            Assert.Equal(1, buffer[0]);
        }

        /// <summary>
        /// 重叠判定可按实例号排除自身。
        /// </summary>
        [Fact]
        public void Overlaps_Should_Exclude_Self()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(1, new KSM_Point(500, 500, 0), 50, out placed);
            Assert.True(system.Overlaps(new KSM_Point(520, 500, 0), 50, 0));
            Assert.False(system.Overlaps(new KSM_Point(520, 500, 0), 50, 1));
        }

        /// <summary>
        /// 移动解析命中槽后按网格给出允许位移。
        /// </summary>
        [Fact]
        public void Resolve_Move_Should_Use_Slot()
        {
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            KSM_Point placed = KSM_Point.Zero;
            system.Allocate(1, new KSM_Point(500, 500, 0), 50, out placed);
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
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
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
            KSM_SpaceMap system = New_System(Test_Maps.Open(20));
            Assert.Equal(string.Empty, system.Get_View());
            Assert.Equal(string.Empty, system.Get_Unit_Info());
            Assert.Empty(system.Get_Command_Codes());
            Assert.Null(system.Get_Command_Delegate(1));
        }

        /// <summary>
        /// 建一个已绑数据区的系统——块按规格开辟。
        /// </summary>
        /// <param name="map">地图数据集。</param>
        /// <returns>系统实例。</returns>
        private static KSM_SpaceMap New_System(KSM_Map_Data map)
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
            return system;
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
