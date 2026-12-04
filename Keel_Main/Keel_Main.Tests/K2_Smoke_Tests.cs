using System.Collections.Generic;
using System.Threading;
using Keel_Main;
using Keel_Main;
using Xunit;

namespace Keel_Main.Tests
{
    /// <summary>
    /// K2 冒烟——数据区整区打包往返、四类单元接线（Exclusive / Dogs / Cats / End）、控制面返回码。
    /// </summary>
    public class K2_Smoke_Tests
    {
        /// <summary>
        /// 假 state 单元——只记录被调用的帧号，不持有演进数据。
        /// </summary>
        private sealed class Fake_State_Unit : I_State_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 被调用时的帧号记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _frames;

            /// <summary>
            /// 构造记录器。
            /// </summary>
            /// <param name="name">单元名。</param>
            public Fake_State_Unit(string name)
            {
                Unit_Name = name;
                _frames = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get;
            }

            /// <summary>
            /// 取帧号记录副本（加锁快照）。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Frames()
            {
                lock (_frames)
                {
                    return new List<int>(_frames);
                }
            }

            /// <summary>
            /// 每帧记录一次帧号。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_frames)
                {
                    _frames.Add(span.Frame_Index);
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_State\nName:" + Unit_Name + "\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_State\nCount:" + Get_Frames().Count.ToString() + "\n";
            }
            /// <summary>
            /// 实例号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _unit_id;
            /// <summary>
            /// 类型号——内核创建时写入（0 = 尚未写入）。
            /// </summary>
            private int _type_id;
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
            /// 写入实例身份——内核创建路径调用一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                _unit_id = unit_id;
                _type_id = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令，返回空清单。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令码处理委托——替身不接指令，一律返回 null。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }
        }

        /// <summary>
        /// 假 modal 单元——只记录被调用的帧号。
        /// </summary>
        private sealed class Fake_Modal_Unit : I_Modal_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 被调用时的帧号记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _frames;
            /// <summary>
            /// 实例号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Unit_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 类型号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Type_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 写入实例身份——只生效一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                if (Unit_ID > 0)
                {
                    return;
                }
                Unit_ID = unit_id;
                Type_ID = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令处理委托——替身无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 构造记录器。
            /// </summary>
            /// <param name="name">单元名。</param>
            public Fake_Modal_Unit(string name)
            {
                Unit_Name = name;
                _frames = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get;
            }

            /// <summary>
            /// 取帧号记录副本（加锁快照）。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Frames()
            {
                lock (_frames)
                {
                    return new List<int>(_frames);
                }
            }

            /// <summary>
            /// 每帧记录一次帧号。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_frames)
                {
                    _frames.Add(span.Frame_Index);
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_Modal\nName:" + Unit_Name + "\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Modal\nCount:" + Get_Frames().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 假 dogs 单元——只记录被调用的帧号。
        /// </summary>
        private sealed class Fake_Dogs_Unit : I_Dogs_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 被调用时的帧号记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _frames;
            /// <summary>
            /// 实例号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Unit_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 类型号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Type_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 写入实例身份——只生效一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                if (Unit_ID > 0)
                {
                    return;
                }
                Unit_ID = unit_id;
                Type_ID = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令处理委托——替身无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 构造记录器。
            /// </summary>
            public Fake_Dogs_Unit()
            {
                _frames = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Fake_Dogs";
                }
            }

            /// <summary>
            /// 取帧号记录副本（加锁快照）。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Frames()
            {
                lock (_frames)
                {
                    return new List<int>(_frames);
                }
            }

            /// <summary>
            /// 每帧记录一次帧号。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_frames)
                {
                    _frames.Add(span.Frame_Index);
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_Dogs\nTotal:帧号记录器\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Dogs\nCount:" + Get_Frames().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 假 cats 单元——只记录被调用的帧号。
        /// </summary>
        private sealed class Fake_Cats_Unit : I_Cats_Unit
        {
            /// <summary>
            /// 单元类型键——替身不参与键控创建。
            /// </summary>
            public string Unit_Key
            {
                get
                {
                    return "test.fake";
                }
            }

            /// <summary>
            /// 被调用时的帧号记录（跨线程访问，自带锁）。
            /// </summary>
            private readonly List<int> _frames;
            /// <summary>
            /// 实例号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Unit_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 类型号——内核创建路径写入，创建后不变。
            /// </summary>
            public int Type_ID
            {
                get;
                private set;
            }
            /// <summary>
            /// 写入实例身份——只生效一次。
            /// </summary>
            /// <param name="unit_id">实例号。</param>
            /// <param name="type_id">类型号。</param>
            public void Init_ID(int unit_id, int type_id)
            {
                if (Unit_ID > 0)
                {
                    return;
                }
                Unit_ID = unit_id;
                Type_ID = type_id;
            }
            /// <summary>
            /// 本单元响应的指令码清单——替身不接指令。
            /// </summary>
            /// <returns>空清单。</returns>
            public System.Collections.Generic.IReadOnlyList<int> Get_Command_Codes()
            {
                return System.Array.Empty<int>();
            }
            /// <summary>
            /// 取指令处理委托——替身无委托。
            /// </summary>
            /// <param name="op">指令码。</param>
            /// <returns>null。</returns>
            public Unit_Command_Delegate? Get_Command_Delegate(int op)
            {
                return null;
            }

            /// <summary>
            /// 构造记录器。
            /// </summary>
            public Fake_Cats_Unit()
            {
                _frames = new List<int>();
            }

            /// <summary>
            /// 单元名。
            /// </summary>
            public string Unit_Name
            {
                get
                {
                    return "Fake_Cats";
                }
            }

            /// <summary>
            /// 取帧号记录副本（加锁快照）。
            /// </summary>
            /// <returns>帧号副本。</returns>
            public List<int> Get_Frames()
            {
                lock (_frames)
                {
                    return new List<int>(_frames);
                }
            }

            /// <summary>
            /// 每帧记录一次帧号。
            /// </summary>
            /// <param name="span">本帧入参。</param>
            public void Tick(Frame_Span span)
            {
                lock (_frames)
                {
                    _frames.Add(span.Frame_Index);
                }
            }

            /// <summary>
            /// 单元信息串。
            /// </summary>
            /// <returns>一句话说明。</returns>
            public string Get_Unit_Info()
            {
                return "#Fake_Cats\nTotal:帧号记录器\n";
            }

            /// <summary>
            /// 外观层快照串。
            /// </summary>
            /// <returns>快照。</returns>
            public string Get_View()
            {
                return "#Fake_Cats\nCount:" + Get_Frames().Count.ToString() + "\n";
            }
        }

        /// <summary>
        /// 控制面动作逐条出声——四类创建 / 销毁的成功路径带身份与单元名，拒绝路径与成功路径可区分。
        /// </summary>
        [Fact]
        public void Control_Plane_Should_Log_Create_And_Destroy()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            KRT_Log log = (KRT_Log)core.Log;

            // 空入参——四类创建一律拒绝
            I_State_Unit null_state = null!;
            I_Modal_Unit null_modal = null!;
            I_Cats_Unit null_cats = null!;
            Assert.Null(core.Create_For_Test(null_state));
            Assert.Null(core.Create_For_Test(null_modal));
            Assert.Null(core.Create_For_Test(null_cats));

            Fake_State_Unit state = new Fake_State_Unit("State_A");
            Fake_Modal_Unit modal = new Fake_Modal_Unit("Modal_A");
            Assert.NotNull(core.Create_For_Test(state));
            Assert.NotNull(core.Create_For_Test(modal));

            // 先 dogs 后 cats——身份号按创建序单调递增
            Fake_Dogs_Unit dogs = new Fake_Dogs_Unit();
            Fake_Cats_Unit cats = new Fake_Cats_Unit();
            Assert.NotNull(core.Create_For_Test(dogs));
            Assert.NotNull(core.Create_For_Test(cats));

            Assert.Equal(Control_Result.Control_OK, core.Destroy(modal.Unit_ID));
            Assert.Equal(Control_Result.Control_OK, core.Destroy(dogs.Unit_ID));
            Assert.Equal(Control_Result.Control_OK, core.Destroy(cats.Unit_ID));
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(cats.Unit_ID));
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(0));
            // state 没有销毁入口——替换即退出
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(state.Unit_ID));

            int count;
            string pulled = log.Pull_Logs(out count);

            Assert.Contains("创建被拒 ｜ 原因=单元为空", pulled);
            Assert.Contains("创建 state 单元 ｜ unit_id=" + state.Unit_ID.ToString() + " ｜ type_id=" + state.Type_ID.ToString() + " ｜ unit=State_A", pulled);
            Assert.Contains("创建 modal 单元 ｜ unit_id=" + modal.Unit_ID.ToString() + " ｜ type_id=" + modal.Type_ID.ToString() + " ｜ unit=Modal_A", pulled);
            Assert.Contains("创建 dogs 单元 ｜ unit_id=" + dogs.Unit_ID.ToString() + " ｜ type_id=" + dogs.Type_ID.ToString() + " ｜ unit=" + dogs.Unit_Name, pulled);
            Assert.Contains("创建 cats 单元 ｜ unit_id=" + cats.Unit_ID.ToString() + " ｜ type_id=" + cats.Type_ID.ToString() + " ｜ unit=" + cats.Unit_Name, pulled);
            Assert.Contains("销毁 modal ｜ unit_id=" + modal.Unit_ID.ToString() + " ｜ unit=Modal_A", pulled);
            Assert.Contains("销毁 dogs 单元 ｜ unit_id=" + dogs.Unit_ID.ToString(), pulled);
            Assert.Contains("销毁 cats 单元 ｜ unit_id=" + cats.Unit_ID.ToString(), pulled);
            Assert.Contains("销毁被拒 ｜ unit_id=" + cats.Unit_ID.ToString() + " ｜ 原因=实例号不存在或不属于本内核", pulled);
            Assert.Contains("销毁被拒 ｜ unit_id=0 ｜ 原因=实例号无效", pulled);
            Assert.Contains("销毁被拒 ｜ unit_id=" + state.Unit_ID.ToString() + " ｜ 原因=state 无销毁入口，替换即退出", pulled);

            core.Dispose();
        }

        /// <summary>
        /// 四类块注册 + 写值 → 打包 → 另一实例恢复 → 数据一致。
        /// </summary>
        [Fact]
        public void Pack_Should_Roundtrip_All_Block_Types()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            source.Data.Add_Block_Int(1000, 3, "单位序号");
            source.Data.Add_Block_Long(2000, 2, "单位坐标");
            source.Data.Add_Block_Bool(3000, 2, "单位存活");
            source.Data.Add_Block_Str(4000, 2, "单位名称");
            source.Data.Get_Int(1000)[0] = 7;
            source.Data.Get_Int(1000)[2] = 9;
            source.Data.Get_Long(2000)[1] = 12345L;
            source.Data.Get_Bool(3000)[0] = true;
            source.Data.Get_Str(4000)[0] = "位置";
            source.Data.Get_Str(4000)[1] = "速度";

            string pack = source.Data.Get_Pack();
            Assert.Contains("#Pack", pack);
            Assert.Contains("Protocol:", pack);
            Assert.Contains("Block_Count:6", pack);
            Assert.Contains("#Int", pack);
            Assert.Contains("1000:7|0|9", pack);
            Assert.Contains("2000:0|12345", pack);
            // 尾部默认值不入包——bool 块 [true,false] 修剪为单值，长度由规格段承载
            Assert.Contains("3000:true", pack);
            Assert.Contains("4000:位置|速度", pack);
            source.Dispose();

            K_Core target = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            target.Data.Add_Block_Int(1000, 3, "单位序号");
            target.Data.Add_Block_Long(2000, 2, "单位坐标");
            target.Data.Add_Block_Bool(3000, 2, "单位存活");
            target.Data.Add_Block_Str(4000, 2, "单位名称");

            Assert.Equal(Unpack_Result.Unpack_OK, target.Data.Set_Unpack(pack));
            Assert.Equal(7, target.Data.Get_Int_Read(1000)[0]);
            Assert.Equal(9, target.Data.Get_Int_Read(1000)[2]);
            Assert.Equal(12345L, target.Data.Get_Long_Read(2000)[1]);
            Assert.Equal(2, target.Data.Get_Bool_Read(3000).Length);
            Assert.True(target.Data.Get_Bool_Read(3000)[0]);
            Assert.False(target.Data.Get_Bool_Read(3000)[1]);
            Assert.Equal("位置", target.Data.Get_Str_Read(4000)[0]);
            Assert.Equal("速度", target.Data.Get_Str_Read(4000)[1]);
            target.Dispose();
        }

        /// <summary>
        /// 打包门禁:协议主版本不符 / 块数不符 / 格式非法，各自返回对应码且不写入；块结构与长度随包开辟。
        /// </summary>
        [Fact]
        public void Set_Unpack_Should_Reject_Bad_Payloads()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            source.Data.Add_Block_Int(1000, 2, "单位序号");
            source.Data.Get_Int(1000)[0] = 5;
            string pack = source.Data.Get_Pack();
            source.Dispose();

            K_Core target = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            target.Data.Add_Block_Int(1000, 2, "单位序号");

            Assert.Equal(Unpack_Result.Unpack_Fail_Format, target.Data.Set_Unpack(""));
            Assert.Equal(Unpack_Result.Unpack_Fail_Protocol, target.Data.Set_Unpack(Replace_Once(pack, Get_Protocol_Line(pack), "Protocol:9.3")));
            Assert.Equal(Unpack_Result.Unpack_Fail_Block, target.Data.Set_Unpack(Replace_Once(pack, "Block_Count:3", "Block_Count:99")));

            // 失败路径整体不写入——块值仍是初值
            Assert.Equal(0, target.Data.Get_Int_Read(1000)[0]);

            // 规格补齐:值段只带有效前缀（尾部默认值不入包），复原按登记长度建满
            Assert.Contains("1000:5", pack);
            Assert.Equal(Unpack_Result.Unpack_OK, target.Data.Set_Unpack(pack));
            Assert.Equal(2, target.Data.Get_Int_Read(1000).Length);
            Assert.Equal(5, target.Data.Get_Int_Read(1000)[0]);

            // 值个数超出登记长度 → 拒绝
            Assert.Equal(Unpack_Result.Unpack_Fail_Block, target.Data.Set_Unpack(Replace_Once(pack, "1000:5", "1000:5|1|2")));
            target.Dispose();
        }

        /// <summary>
        /// 运行期切换 state——本帧仍执行旧态、帧末换人、下一帧新态接管。
        /// </summary>
        [Fact]
        public void State_Set_Should_Switch_At_Frame_End()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Fake_State_Unit first = new Fake_State_Unit("First");
            Fake_State_Unit second = new Fake_State_Unit("Second");
            Assert.NotNull(core.Create_For_Test(first));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] head = new Frame_Row[3];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(head));
            Assert.True(Wait_For_Drain(core, 3000));
            Assert.Equal(3, first.Get_Frames().Count);

            Assert.NotNull(core.Create_For_Test(second));
            Frame_Row[] tail = new Frame_Row[3];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(tail));
            Assert.True(Wait_For_Drain(core, 3000));

            // 旧态在切换生效前的那一帧仍完整执行（帧 3），此后不再调用
            List<int> first_frames = first.Get_Frames();
            List<int> second_frames = second.Get_Frames();
            Assert.Equal(4, first_frames.Count);
            Assert.Equal(3, first_frames[3]);
            Assert.Equal(2, second_frames.Count);
            Assert.Equal(4, second_frames[0]);
            Assert.Equal(5, second_frames[1]);
            core.Dispose();
        }

        /// <summary>
        /// modal 栈顶独占:state 与 dogs 被挡住、cats 继续；弹栈后恢复。
        /// </summary>
        [Fact]
        public void Modal_Should_Block_State_And_Dogs()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Fake_State_Unit state = new Fake_State_Unit("Main");
            Fake_Modal_Unit modal = new Fake_Modal_Unit("Pause");
            Fake_Dogs_Unit dogs = new Fake_Dogs_Unit();
            Fake_Cats_Unit cats = new Fake_Cats_Unit();

            Assert.NotNull(core.Create_For_Test(state));
            Assert.NotNull(core.Create_For_Test(dogs));
            Assert.NotNull(core.Create_For_Test(cats));
            Assert.NotNull(core.Create_For_Test(modal));
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());

            Frame_Row[] blocked = new Frame_Row[5];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(blocked));
            Assert.True(Wait_For_Drain(core, 3000));

            Assert.Equal(5, modal.Get_Frames().Count);
            Assert.Empty(state.Get_Frames());
            Assert.Empty(dogs.Get_Frames());
            Assert.Equal(5, cats.Get_Frames().Count);

            Assert.Equal(Control_Result.Control_OK, core.Destroy(modal.Unit_ID));
            Frame_Row[] resumed = new Frame_Row[4];
            Assert.Equal(Push_Result.Push_Accepted, core.Push_Frames(resumed));
            Assert.True(Wait_For_Drain(core, 3000));

            // 弹栈在帧 5 的 End 生效——帧 5 仍由 modal 独占，帧 6..8 交回 state 与 dogs
            Assert.Equal(6, modal.Get_Frames().Count);
            List<int> state_frames = state.Get_Frames();
            List<int> dogs_frames = dogs.Get_Frames();
            Assert.Equal(3, state_frames.Count);
            Assert.Equal(6, state_frames[0]);
            Assert.Equal(3, dogs_frames.Count);
            Assert.Equal(6, dogs_frames[0]);
            Assert.Equal(9, cats.Get_Frames().Count);
            core.Dispose();
        }

        /// <summary>
        /// 控制面返回码:空入参创建一律拒绝、无效实例号销毁一律失败、按号查询未命中返空。
        /// </summary>
        [Fact]
        public void Control_Result_Should_Report_Invalid()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            Assert.Null(core.Create_For_Test((I_State_Unit)null!));
            Assert.Null(core.Create_For_Test((I_Modal_Unit)null!));
            Assert.Null(core.Create_For_Test((I_Cats_Unit)null!));
            Assert.Null(core.Create_For_Test((I_Dogs_Unit)null!));
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(0));
            Assert.Equal(Control_Result.Control_Fail_Invalid, core.Destroy(9999));
            Assert.Null(core.Get_Unit_By_Id(0));
            Assert.Null(core.Get_Unit_By_Id(9999));
            core.Dispose();
        }

        /// <summary>
        /// 门禁:取包在帧外允许（快照取点），灌包在内核运行中一律拒绝。
        /// </summary>
        [Fact]
        public void Unpack_Should_Be_Rejected_While_Running()
        {
            K_Core core = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            core.Data.Add_Block_Int(1000, 1, "单位序号");
            Assert.Contains("#Pack", core.Data.Get_Pack());
            Assert.Equal(Core_Start_Result.Start_OK, core.Start());
            bool unpack_rejected = false;
            try
            {
                core.Data.Set_Unpack("#Pack\\n");
            }
            catch (System.InvalidOperationException)
            {
                unpack_rejected = true;
            }
            Assert.True(unpack_rejected);
            core.Dispose();
        }

        /// <summary>
        /// 从打包串里取出协议行——避免把版本号硬编码进断言（Tree 升级即失效）。
        /// </summary>
        /// <param name="pack">打包串。</param>
        /// <returns>协议行原文。</returns>
        private static string Get_Protocol_Line(string pack)
        {
            string[] lines = pack.Split('\n');
            for (int i = 0; i < lines.Length; i = i + 1)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.StartsWith("Protocol:", System.StringComparison.Ordinal) == true)
                {
                    return line;
                }
            }
            throw new System.InvalidOperationException("打包串缺少协议行");
        }

        /// <summary>
        /// 把源串中的一段替换一次——用于构造非法打包串。
        /// </summary>
        /// <param name="source">源串。</param>
        /// <param name="old_value">待替换片段。</param>
        /// <param name="new_value">替换值。</param>
        /// <returns>替换后的串。</returns>
        private static string Replace_Once(string source, string old_value, string new_value)
        {
            int index = source.IndexOf(old_value, System.StringComparison.Ordinal);
            Assert.True(index >= 0);
            return source.Substring(0, index) + new_value + source.Substring(index + old_value.Length);
        }

        /// <summary>
        /// 等待池排空——待执行数归零且已有帧执行过。
        /// </summary>
        /// <param name="core">内核实例。</param>
        /// <param name="timeout_ms">超时毫秒。</param>
        /// <returns>排空返回 true。</returns>
        private static bool Wait_For_Drain(K_Core core, int timeout_ms)
        {
            int waited = 0;
            while (waited < timeout_ms)
            {
                if (core.Pending_Count == 0 && core.Frame_Index >= 0)
                {
                    Thread.Sleep(20);
                    if (core.Pending_Count == 0)
                    {
                        return true;
                    }
                }
                Thread.Sleep(10);
                waited = waited + 10;
            }
            return false;
        }
        /// <summary>
        /// 稀疏打包——块级稀疏后全默认块在值段不写行，规格段仍声明登记长度，复原补齐为全默认。
        /// </summary>
        [Fact]
        public void Sparse_Pack_Should_Carry_Block_Specs()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            source.Data.Add_Block_Int(1100, 5, "空闲块");
            string pack = source.Data.Get_Pack();
            Assert.Contains("#Blocks", pack);
            Assert.Contains("1100:i|5", pack);
            source.Dispose();

            Data_Space target = new Data_Space(Always_True, Always_True, new Log_Fake());
            Assert.Equal(Unpack_Result.Unpack_OK, target.Set_Unpack(pack));
            Assert.Equal(5, target.Get_Int_Read(1100).Length);
            Assert.Equal(0, target.Get_Int_Read(1100)[0]);
        }
        /// <summary>
        /// 旧包兼容——不含规格段的历史快照按值个数建块，仍可复原。
        /// </summary>
        [Fact]
        public void Legacy_Pack_Without_Specs_Should_Unpack()
        {
            Data_Space target = new Data_Space(Always_True, Always_True, new Log_Fake());
            string pack = "#Keel\nProtocol:" + KRT_Text.Protocol_Text + "\nKind:Data_Pack\n#Pack\nBlock_Count:1\n#Int\n1000:3|4\n";
            Assert.Equal(Unpack_Result.Unpack_OK, target.Set_Unpack(pack));
            Assert.Equal(2, target.Get_Int_Read(1000).Length);
            Assert.Equal(4, target.Get_Int_Read(1000)[1]);
        }
        /// <summary>
        /// 尾部修剪——只写出有效前缀，复原按规格补齐，未用位回默认值。
        /// </summary>
        [Fact]
        public void Trim_Should_Write_Only_Used_Prefix()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            source.Data.Add_Block_Int(1200, 8, "尾修剪");
            System.Span<int> values = source.Data.Get_Int(1200);
            values[0] = 7;
            values[1] = 9;
            string pack = source.Data.Get_Pack();
            Assert.Contains("1200:7|9\n", pack);
            source.Dispose();

            Data_Space target = new Data_Space(Always_True, Always_True, new Log_Fake());
            Assert.Equal(Unpack_Result.Unpack_OK, target.Set_Unpack(pack));
            Assert.Equal(8, target.Get_Int_Read(1200).Length);
            Assert.Equal(7, target.Get_Int_Read(1200)[0]);
            Assert.Equal(9, target.Get_Int_Read(1200)[1]);
            Assert.Equal(0, target.Get_Int_Read(1200)[7]);
        }
        /// <summary>
        /// 空串同默认——字符串块尾部空串按默认值修剪，不写出占位分隔符。
        /// </summary>
        [Fact]
        public void Empty_String_Should_Trim_As_Default()
        {
            K_Core source = Test_Core_Factory.New_Core(false, Core_Start.New_Game("test_seed"));
            source.Data.Add_Block_Str(1201, 4, "空串修剪");
            System.Span<string> values = source.Data.Get_Str(1201);
            values[0] = "甲";
            values[1] = string.Empty;
            values[2] = string.Empty;
            string pack = source.Data.Get_Pack();
            Assert.Contains("1201:甲\n", pack);
            Assert.DoesNotContain("1201:甲|", pack);
            source.Dispose();
        }
        /// <summary>
        /// 门禁放行桩——数据区用例不经内核，恒允许打包与复原。
        /// </summary>
        /// <returns>恒 true。</returns>
        private static bool Always_True()
        {
            return true;
        }
    }
}
