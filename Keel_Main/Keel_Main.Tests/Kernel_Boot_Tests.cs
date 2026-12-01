using System;
using System.Collections.Generic;
using Keel_Main;
using Keel_Runtime;
using Keel_Tree;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// 启动链两段化冒烟——第一段（内核内置启动态）按装配清单创建系统与实体，第二段（注入首态）接管。
    /// 消费点判据：清单给出的单元确实进了内核表，且启动态自身已出表（State 段是第二段）。
    /// </summary>
    public class Kernel_Boot_Tests
    {
        /// <summary>
        /// 带清单启动——cats / dogs 按清单各建一个，第二段首态接管。
        /// </summary>
        [Fact]
        public void Boot_Chain_Should_Create_Units_From_Plan()
        {
            string[] cats_keys = new string[] { Probe_Cats.Key };
            string[] dogs_keys = new string[] { Probe_Dogs.Key };
            K_Core core = Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_boot", Probe_State.Key, cats_keys, dogs_keys),
                Register_Types);

            string info = core.Get_Core_Info();
            Assert.Contains("State:Probe_State|", info);
            Assert.Contains("Cats_Count:2", info);
            Assert.Contains("Cats:Probe_Cats|", info);
            Assert.Contains("Dogs_Count:1", info);
            Assert.Contains("Dogs:Probe_Dogs|", info);
            Assert.DoesNotContain("Kernel_Boot", info);
            core.Dispose();
        }

        /// <summary>
        /// 负例：不带清单启动（旧重载）——只剩内核服务单元，dogs 为空，第二段照样接管。
        /// </summary>
        [Fact]
        public void Boot_Chain_Without_Plan_Should_Create_Nothing()
        {
            K_Core core = Test_Core_Factory.New_Core(
                false,
                Core_Start.New_Game("seed_boot", Probe_State.Key),
                Register_Types);

            string info = core.Get_Core_Info();
            Assert.Contains("State:Probe_State|", info);
            Assert.Contains("Cats_Count:1", info);
            Assert.DoesNotContain("Cats:Probe_Cats|", info);
            Assert.Contains("Dogs_Count:0", info);
            core.Dispose();
        }

        /// <summary>
        /// 登记本测试用到的单元类型——清单按键控创建，键必须先在注册表里。
        /// </summary>
        /// <param name="session">会话（注册表所在）。</param>
        private static void Register_Types(KRT_Session session)
        {
            session.Register_State(Probe_State.Key, (I_Core core) => new Probe_State());
            session.Register_Cats(Probe_Cats.Key, (I_Core core) => new Probe_Cats());
            session.Register_Dogs(Probe_Dogs.Key, (I_Core core) => new Probe_Dogs());
        }

        /// <summary>
        /// 第二段首态替身——不换人，启动链止于它。
        /// </summary>
        private sealed class Probe_State : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.probe_state";

            /// <summary>
            /// 实例号——内核创建路径写入。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号——内核创建路径写入。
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
                    return "Probe_State";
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
            /// 声明的指令码——不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 取指令委托——不接指令。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 每帧 Tick——替身不做装配，启动链到此为止。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面帧片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 启动清单里的 cats 替身——只提供身份与契约。
        /// </summary>
        private sealed class Probe_Cats : I_Cats_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.probe_cats";

            /// <summary>
            /// 实例号——内核创建路径写入。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号——内核创建路径写入。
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
                    return "Probe_Cats";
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
            /// 声明的指令码——不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 取指令委托——不接指令。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 每帧 Tick——替身无行为。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面帧片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 启动清单里的 dogs 替身——只提供身份与契约。
        /// </summary>
        private sealed class Probe_Dogs : I_Dogs_Unit
        {
            /// <summary>
            /// 单元类型键——注册表登记的序列化名。
            /// </summary>
            public const string Key = "test.probe_dogs";

            /// <summary>
            /// 实例号——内核创建路径写入。
            /// </summary>
            private int _unit_id;

            /// <summary>
            /// 类型号——内核创建路径写入。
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
                    return "Probe_Dogs";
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
            /// 声明的指令码——不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public IReadOnlyList<int> Get_Command_Codes()
            {
                return Array.Empty<int>();
            }

            /// <summary>
            /// 取指令委托——不接指令。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>恒为 null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 每帧 Tick——替身无行为。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_Unit_Info()
            {
                return string.Empty;
            }

            /// <summary>
            /// 画面帧片段。
            /// </summary>
            /// <returns>空串。</returns>
            public string Get_View()
            {
                return string.Empty;
            }
        }
    }
}
