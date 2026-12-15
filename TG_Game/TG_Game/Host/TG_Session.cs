using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 宿主门面——逻辑层对外的唯一协议面（外观层只认本类）。
    /// 持有内核与帧泵、输入暂存，但一律不外泄：外观层拿不到 I_Core，
    /// 「平台层不得直接调用创建 / 销毁」由编译面保证。
    /// 协议面只用 BCL 类型（string / bool / double）与 TG_Intent——外观层对 Keel 零依赖。
    /// </summary>
    public sealed class TG_Session : IDisposable
    {
        /// <summary>
        /// 内核实例——private，绝不出类。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 帧泵。
        /// </summary>
        private readonly TG_Frame_Pump _pump;

        /// <summary>
        /// 输入暂存（AB 双缓冲）。
        /// </summary>
        private readonly TG_Input_Buffer _buffer;

        /// <summary>
        /// 是否已关闭——防重复关闭。
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// 构造并装配——new 内核 → 给起点 → 启动。
        /// 单元的创建与块的登记全部下沉在 boot state 的 Tick（启动阶段），此处只起壳。
        /// </summary>
        public TG_Session()
        {
            _buffer = new TG_Input_Buffer();
            _pump = new TG_Frame_Pump();
            I_File_IO file_io = new KRT_File_IO();
            I_Runtime runtime = new KRT_Runtime(file_io, true);
            file_io.Create_Directory(TG_Map_Paths.Resolve_Data_Dir(file_io));
            string map_path = TG_Map_Paths.Get_Map_File(file_io);
            if (file_io.Exists(map_path) == false)
            {
                KSM_Map_Local generated = TG_Map_Gen.Gen(TG_Map_Gen.Default_Seed);
                TG_Map_Export.Write(generated, file_io, map_path, TG_Map_Paths.Get_Map_Summary(file_io));
            }
            if (runtime.Load_Map(map_path) == false)
            {
                throw new System.InvalidOperationException("地图装载失败 ｜ path=" + map_path + " ｜ " + runtime.Map_Last_Error);
            }
            string entity_path = TG_Map_Paths.Get_Entity_File(file_io);
            if (runtime.Load_Entity_Set(entity_path) == false)
            {
                throw new System.InvalidOperationException("实体数据集装载失败 ｜ path=" + entity_path + " ｜ " + runtime.Entity_Last_Error);
            }
            TG_World_Data.Attach_Entity_Set(runtime.Entity_Set);
            string deco_path = TG_Map_Paths.Get_Deco_File(file_io);
            if (file_io.Exists(deco_path) == false)
            {
                TG_Deco_Set deco = TG_Deco_Gen.Gen(runtime.Map);
                TG_Deco_Export.Write(deco, file_io, deco_path, TG_Map_Paths.Get_Deco_Summary(file_io));
            }
            KRT_Session session = (KRT_Session)runtime.Open_Session();
            TG_Assembly_Refs refs = new TG_Assembly_Refs();
            Register_Unit_Types(session, refs);
            _session = session;
            _core = Build_Core(session, refs, Core_Start.New_Game(
                "tg_demo",
                TG_State_Boot.Key,
                null,
                new string[] { KSM_SpaceMap.Key, KE_Entity_Service.Key, TG_Dogs_Spawner.Key }));
            _core.Start();
        }
        /// <summary>
        /// 会话——内核对运行环境的唯一窗口；与内核同生命周期，内核先停、会话后关。
        /// </summary>
        private readonly I_Session _session;

        /// <summary>
        /// 画面帧——内核输出的纯文本，外观层自行解析与渲染。
        /// </summary>
        public string View
        {
            get
            {
                return _core.Get_Frame_View();
            }
        }
        /// <summary>
        /// 取数据区整区文本——录制侧快照的 `#Pack` 段与它同口径，供落盘比对。
        /// </summary>
        /// <returns>整区文本。</returns>
        public string Get_Pack()
        {
            return _core.Data.Get_Pack();
        }

        /// <summary>
        /// 推进宿主帧——消化真实帧时间、把本批逻辑帧推入帧池。
        /// </summary>
        /// <param name="delta_seconds">宿主帧间隔（秒）。</param>
        /// <returns>本次推入的逻辑帧数。</returns>
        public int Advance(double delta_seconds)
        {
            if (_disposed == true)
            {
                return 0;
            }
            int frames = _pump.Consume(delta_seconds);
            for (int i = 0; i < frames; i = i + 1)
            {
                _buffer.Swap();
                Frame_Row row = _buffer.Take();
                _core.Push_Frame(row);
            }
            return frames;
        }

        /// <summary>
        /// 暂存一条语义输入——外观层只给意图，帧槽与号段编码由本类翻译。
        /// </summary>
        /// <param name="intent">语义意图。</param>
        /// <returns>已暂存返回 true；被丢弃返回 false。</returns>
        public bool Stash_Intent(TG_Intent intent)
        {
            if (_disposed == true)
            {
                return false;
            }
            Frame_Slot slot = new Frame_Slot();
            slot.Owner = 0;
            slot.Op = (TG_Data_Ids.System_TG_Demo << 16) | Command_Of(intent);
            slot.Arg_1 = 0;
            if (intent == TG_Intent.Spawn)
            {
                slot.Arg_1 = 1;
            }
            slot.Arg_2 = 0;
            return _buffer.Stash(slot);
        }

        /// <summary>
        /// 关闭——先停泵、再关内核（排空 → 退场宽限期）。
        /// </summary>
        public void Dispose()
        {
            if (_disposed == true)
            {
                return;
            }
            _disposed = true;
            _pump.Stop();
            _core.Dispose();
            _session.Dispose();
        }
        /// <summary>
        /// 登记本游戏全部单元类型——装配由代码承载：类型键 → 构造配方。
        /// </summary>
        /// <param name="session">会话（登记面不上树，宿主直引运行环境具体类）。</param>
        internal static void Register_Unit_Types(KRT_Session session, TG_Assembly_Refs refs)
        {
            session.Register_State(TG_State_Boot.Key, Create_Boot);
            session.Register_State(TG_State_Main_Menu.Key, Create_Main_Menu);
            session.Register_State(TG_State_Test_List.Key, Create_Test_List);
            session.Register_Modal(TG_Modal_Info.Key, Create_Info);
            session.Register_Cats(TG_Cats_Cmd.Key, Create_Cmd);
            KSM_Map_Data map = new KSM_Map_Data(session.Map);
            TG_World_Data.Attach(session.Map);
            session.Register_Dogs(KSM_SpaceMap.Key, (I_Core core) =>
            {
                KSM_SpaceMap created = new KSM_SpaceMap(map);
                refs.Space = created;
                return created;
            });
            session.Register_Dogs(KE_Entity_Service.Key, (I_Core core) =>
            {
                KE_Entity_Service created = new KE_Entity_Service(core, TG_Entity_Templates.All);
                refs.Entities = created;
                return created;
            });
            session.Register_State(TG_State_World.Key, (I_Core core) =>
            {
                if (refs.Space == null)
                {
                    throw new System.InvalidOperationException("空间地图尚未创建 ｜ 清单顺序须把 space.map 排在场景态之前");
                }
                if (refs.Entities == null)
                {
                    throw new System.InvalidOperationException("实体服务尚未创建 ｜ 清单顺序须把 entity.service 排在场景态之前");
                }
                return new TG_State_World(core, refs.Space, refs.Entities);
            });
            session.Register_Dogs(TG_Dogs_Spawner.Key, (I_Core core) =>
            {
                if (refs.Space == null)
                {
                    throw new System.InvalidOperationException("空间地图尚未创建 ｜ 清单顺序须把 space.map 排在生成装置之前");
                }
                if (refs.Entities == null)
                {
                    throw new System.InvalidOperationException("实体服务尚未创建 ｜ 清单顺序须把 entity.service 排在生成装置之前");
                }
                return new TG_Dogs_Spawner(core, refs.Space, refs.Entities);
            });
            session.Register_Dogs(TG_Dogs_Entity.Key, (I_Core core) =>
            {
                if (refs.Space == null)
                {
                    throw new System.InvalidOperationException("空间地图尚未创建 ｜ 清单顺序须把 space.map 排在实体之前");
                }
                if (refs.Entities == null)
                {
                    throw new System.InvalidOperationException("实体服务尚未创建 ｜ 清单顺序须把 entity.service 排在实体之前");
                }
                return new TG_Dogs_Entity(refs.Space, refs.Entities);
            });
        }
        /// <summary>
        /// 建内核并完成系统互绑——录制与回放两条装配路径的唯一入口（互绑只此一处）。
        /// 系统实例由类型工厂在创建时回填进 <paramref name="refs"/>；缺失即装配清单不全，当场抛错不静默降级。
        /// </summary>
        /// <param name="session">会话。</param>
        /// <param name="refs">装配引用（工厂回填的系统实例）。</param>
        /// <param name="start">启动起点（新局 / 复原）。</param>
        /// <returns>已装配、未启动的内核。</returns>
        internal static K_Core Build_Core(KRT_Session session, TG_Assembly_Refs refs, Core_Start start)
        {
            K_Core core = new K_Core(session, start);
            if (refs.Space == null)
            {
                throw new System.InvalidOperationException("互绑失败 ｜ 空间地图未创建：装配清单须含 space.map");
            }
            if (refs.Entities == null)
            {
                throw new System.InvalidOperationException("互绑失败 ｜ 实体服务未创建：装配清单须含 entity.service");
            }
            refs.Space.Bind_Entity_Source(refs.Entities);
            refs.Space.Bind_Core(core);
            refs.Entities.Bind_Listener(refs.Space);
            return core;
        }
        /// <summary>启动态配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Boot(I_Core core)
        {
            return new TG_State_Boot(core);
        }
        /// <summary>主菜单态配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Main_Menu(I_Core core)
        {
            return new TG_State_Main_Menu(core);
        }
        /// <summary>测试列表态配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Test_List(I_Core core)
        {
            return new TG_State_Test_List(core);
        }
        /// <summary>人员信息模态配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Info(I_Core core)
        {
            return new TG_Modal_Info(core);
        }
        /// <summary>命令装置配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Cmd(I_Core core)
        {
            return new TG_Cats_Cmd();
        }

        /// <summary>
        /// 意图 → 段内指令号——号段知识的唯一落点。
        /// </summary>
        /// <param name="intent">语义意图。</param>
        /// <returns>段内指令号；未知意图返回 0。</returns>
        private static int Command_Of(TG_Intent intent)
        {
            switch (intent)
            {
                case TG_Intent.Quit:
                    return TG_Data_Ids.Cmd_Quit;
                case TG_Intent.Open_List:
                    return TG_Data_Ids.Cmd_Open_List;
                case TG_Intent.Back_Main:
                    return TG_Data_Ids.Cmd_Back_Main;
                case TG_Intent.Open_Info:
                    return TG_Data_Ids.Cmd_Open_Info;
                case TG_Intent.Spawn:
                    return TG_Data_Ids.Cmd_Spawn;
                case TG_Intent.Enter_World:
                    return TG_Data_Ids.Cmd_Enter_World;
                case TG_Intent.Delete_All:
                    return TG_Data_Ids.Cmd_Delete_All;
            }
            return 0;
        }
    }
}
