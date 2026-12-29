using System;
using System.Collections.Generic;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 实体服务——槽池分配与回收、模板查询、创建 / 销毁编排与通知的对外判据。
    /// 内核用真装配（类型注册表 + 已装配未启动态），实体壳与监听者用最小替身。
    /// </summary>
    public class Entity_Service_Tests
    {
        /// <summary>
        /// 创建实体——槽号从 1 起、映射双向可查、活跃数加一。
        /// </summary>
        [Fact]
        public void Create_Should_Fill_Slot()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());

            int entity_id = 0;
            int unit_id = 0;
            KE_Create_Result result = service.Create_Entity(Entity_A, out entity_id, out unit_id);

            Assert.Equal(KE_Create_Result.Create_OK, result);
            Assert.Equal(1, entity_id);
            Assert.True(unit_id > 0);
            Assert.Equal(1, service.Get_Used_Count());
            Assert.True(service.Has_Entity(entity_id));
            Assert.Equal(unit_id, service.Get_Unit_Id(entity_id));
            Assert.Equal(entity_id, service.Get_Entity_Id(unit_id));
            Assert.Equal(Entity_A, service.Get_Entity_Key(entity_id));
            Assert.Equal(5000, service.Get_Radius(entity_id));
            core.Dispose();
        }

        /// <summary>
        /// 销毁后再创建——槽号从空闲栈顶复用（LIFO）。
        /// </summary>
        [Fact]
        public void Destroy_Should_Push_Slot_Back_To_Free_List()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());

            int first = 0;
            int second = 0;
            int unit_id = 0;
            service.Create_Entity(Entity_A, out first, out unit_id);
            service.Create_Entity(Entity_A, out second, out unit_id);

            Assert.Equal(KE_Destroy_Result.Destroy_OK, service.Destroy_Entity(first));
            Assert.Equal(1, service.Get_Used_Count());
            Assert.False(service.Has_Entity(first));

            int reused = 0;
            int reused_unit = 0;
            service.Create_Entity(Entity_A, out reused, out reused_unit);
            Assert.Equal(first, reused);
            Assert.True(second > 0);
            core.Dispose();
        }

        /// <summary>
        /// 模板未登记——拒绝且不出槽（计数不变）。
        /// </summary>
        [Fact]
        public void Create_Should_Report_Key_Not_Found()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());

            int entity_id = 0;
            int unit_id = 0;
            KE_Create_Result result = service.Create_Entity("test.entity.missing", out entity_id, out unit_id);

            Assert.Equal(KE_Create_Result.Create_Key_Not_Found, result);
            Assert.Equal(0, entity_id);
            Assert.Equal(0, service.Get_Used_Count());
            core.Dispose();
        }

        /// <summary>
        /// 单元构造失败——槽号退回空闲栈，不留半成品。
        /// </summary>
        [Fact]
        public void Create_Should_Roll_Back_When_Unit_Fails()
        {
            K_Core core = New_Core();
            KE_Entity_Template[] templates = new KE_Entity_Template[1];
            templates[0] = new KE_Entity_Template("test.entity.broken", "test.dogs.missing", 1000, "walk", 2000);
            KE_Entity_Service service = New_Service(core, templates);

            int entity_id = 0;
            int unit_id = 0;
            KE_Create_Result result = service.Create_Entity("test.entity.broken", out entity_id, out unit_id);

            Assert.Equal(KE_Create_Result.Create_Unit_Failed, result);
            Assert.Equal(0, service.Get_Used_Count());

            int next_id = 0;
            int next_unit = 0;
            KE_Entity_Service healthy = new KE_Entity_Service(core, Templates());
            healthy.Bind_Data(core.Data);
            healthy.Create_Entity(Entity_A, out next_id, out next_unit);
            Assert.Equal(1, next_id);
            core.Dispose();
        }

        /// <summary>
        /// 销毁未命中——越界与空槽一律报未找到。
        /// </summary>
        [Fact]
        public void Destroy_Should_Report_Not_Found()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());

            Assert.Equal(KE_Destroy_Result.Destroy_Not_Found, service.Destroy_Entity(0));
            Assert.Equal(KE_Destroy_Result.Destroy_Not_Found, service.Destroy_Entity(1));
            Assert.Equal(KE_Destroy_Result.Destroy_Not_Found, service.Destroy_Entity(KE_Entity_Blocks.Entity_Slot_Max + 1));
            core.Dispose();
        }

        /// <summary>
        /// 监听者——创建与销毁各收到一次通知，销毁通知时键仍可读。
        /// </summary>
        [Fact]
        public void Listener_Should_Receive_Both_Notices()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());
            Probe_Listener listener = new Probe_Listener(service);
            service.Bind_Listener(listener);

            int entity_id = 0;
            int unit_id = 0;
            service.Create_Entity(Entity_A, out entity_id, out unit_id);
            service.Destroy_Entity(entity_id);

            Assert.Equal(1, listener.Created_Count);
            Assert.Equal(1, listener.Destroyed_Count);
            Assert.Equal(Entity_A, listener.Key_At_Destroy);
            core.Dispose();
        }

        /// <summary>
        /// 服务保持内敛——View 与 Info 空串、不接指令。
        /// </summary>
        [Fact]
        public void Service_Should_Stay_Internal()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());

            Assert.Equal(string.Empty, service.Get_View());
            Assert.Equal(string.Empty, service.Get_Unit_Info());
            Assert.Empty(service.Get_Command_Codes());
            Assert.Null(service.Get_Command_Delegate(1));
            core.Dispose();
        }
        /// <summary>
        /// 朝向参数位——创建归零、写入可读（经源面同值）、空实体拒绝、销毁归零。
        /// </summary>
        [Fact]
        public void Heading_Should_Round_Trip_And_Zero_On_Destroy()
        {
            K_Core core = New_Core();
            KE_Entity_Service service = New_Service(core, Templates());
            int entity_id = 0;
            int unit_id = 0;
            service.Create_Entity(Entity_A, out entity_id, out unit_id);
            Assert.Equal(0, service.Get_Heading(entity_id));
            Assert.True(service.Set_Heading(entity_id, 1500));
            Assert.Equal(1500, service.Get_Heading(entity_id));
            KE_Entity_Source source = service;
            Assert.Equal(1500, source.Get_Heading(entity_id));
            Assert.False(service.Set_Heading(0, 100));
            Assert.False(service.Set_Heading(2, 100));
            Assert.Equal(0, service.Get_Heading(2));
            Assert.Equal(0, source.Get_Heading(0));
            Assert.Equal(KE_Destroy_Result.Destroy_OK, service.Destroy_Entity(entity_id));
            Assert.Equal(0, service.Get_Heading(entity_id));
            Assert.False(service.Set_Heading(entity_id, 100));
            core.Dispose();
        }

        /// <summary>
        /// 实体键常量——测试模板用。
        /// </summary>
        private const string Entity_A = "test.entity.a";

        /// <summary>
        /// 实体键常量——第二个模板。
        /// </summary>
        private const string Entity_B = "test.entity.b";

        /// <summary>
        /// 模板表——一个可用的实体键。
        /// </summary>
        /// <returns>模板数组。</returns>
        private static KE_Entity_Template[] Templates()
        {
            KE_Entity_Template[] templates = new KE_Entity_Template[2];
            templates[0] = new KE_Entity_Template(Entity_A, Probe_Dogs.Key, 5000, "walk", 10000);
            templates[1] = new KE_Entity_Template(Entity_B, Probe_Dogs.Key, 7000, "walk", 14000);
            return templates;
        }

        /// <summary>
        /// 建一个已装配未启动的内核——state 与实体壳类型已登记。
        /// </summary>
        /// <returns>内核实例。</returns>
        private static K_Core New_Core()
        {
            return Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_entity", Probe_State.Key),
                Register_Types);
        }

        /// <summary>
        /// 建一个已绑数据区的实体服务——块按规格开辟。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="templates">模板表。</param>
        /// <returns>实体服务实例。</returns>
        private static KE_Entity_Service New_Service(K_Core core, KE_Entity_Template[] templates)
        {
            KE_Block_Spec[] specs = KE_Entity_Service.Get_Block_Spec();
            for (int i = 0; i < specs.Length; i = i + 1)
            {
                if (specs[i].Is_Long == true)
                {
                    core.Data.Add_Block_Long(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else
                {
                    core.Data.Add_Block_Int(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
            }
            KE_Entity_Service service = new KE_Entity_Service(core, templates);
            service.Bind_Data(core.Data);
            return service;
        }

        /// <summary>
        /// 登记本测试用到的单元类型。
        /// </summary>
        /// <param name="session">会话（注册表所在）。</param>
        private static void Register_Types(KRT_Session session)
        {
            session.Register_State(Probe_State.Key, (I_Core core) => new Probe_State());
            session.Register_Dogs(Probe_Dogs.Key, (I_Core core) => new Probe_Dogs());
        }

        /// <summary>
        /// 监听者替身——记录通知次数与销毁时刻的实体键。
        /// </summary>
        private sealed class Probe_Listener : KE_Entity_Listener
        {
            /// <summary>
            /// 实体服务——销毁通知时回查实体键。
            /// </summary>
            private readonly KE_Entity_Service _service;

            /// <summary>
            /// 构造监听者。
            /// </summary>
            /// <param name="service">实体服务。</param>
            public Probe_Listener(KE_Entity_Service service)
            {
                _service = service;
                Key_At_Destroy = string.Empty;
            }

            /// <summary>
            /// 创建通知次数。
            /// </summary>
            public int Created_Count
            {
                get;
                private set;
            }

            /// <summary>
            /// 销毁通知次数。
            /// </summary>
            public int Destroyed_Count
            {
                get;
                private set;
            }

            /// <summary>
            /// 销毁通知时刻读到的实体键。
            /// </summary>
            public string Key_At_Destroy
            {
                get;
                private set;
            }

            /// <summary>
            /// 创建通知。
            /// </summary>
            /// <param name="entity_id">实体槽号。</param>
            /// <param name="unit_id">单元实例号。</param>
            public void On_Created(int entity_id, int unit_id)
            {
                Created_Count = Created_Count + 1;
            }

            /// <summary>
            /// 销毁通知——此时槽尚未清空。
            /// </summary>
            /// <param name="entity_id">实体槽号。</param>
            public void On_Destroyed(int entity_id)
            {
                Destroyed_Count = Destroyed_Count + 1;
                Key_At_Destroy = _service.Get_Entity_Key(entity_id);
            }
        }

        /// <summary>
        /// 首态替身——不换人。
        /// </summary>
        private sealed class Probe_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键。
            /// </summary>
            public const string Key = "test.entity_state";

            /// <summary>
            /// 实例号。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号。
            /// </summary>
            private int _type_id;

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
                    return "Probe_Entity_State";
                }
            }

            /// <summary>
            /// 实例号。
            /// </summary>
            public int Unit_ID
            {
                get
                {
                    return _unit_id;
                }
            }

            /// <summary>
            /// 类型号。
            /// </summary>
            public int Type_ID
            {
                get
                {
                    return _type_id;
                }
            }

            /// <summary>
            /// 写入实例身份。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }

            /// <summary>
            /// 无指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 空转。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 实体壳替身——只提供类型键与身份。
        /// </summary>
        private sealed class Probe_Dogs : I_Dogs_Unit
        {
            /// <summary>
            /// 单元类型键。
            /// </summary>
            public const string Key = "test.entity_dogs";

            /// <summary>
            /// 实例号。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号。
            /// </summary>
            private int _type_id;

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
                    return "Probe_Entity_Dogs";
                }
            }

            /// <summary>
            /// 实例号。
            /// </summary>
            public int Unit_ID
            {
                get
                {
                    return _unit_id;
                }
            }

            /// <summary>
            /// 类型号。
            /// </summary>
            public int Type_ID
            {
                get
                {
                    return _type_id;
                }
            }

            /// <summary>
            /// 写入实例身份。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }

            /// <summary>
            /// 无指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 空转。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }
    }
}
