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
            Load_Map(runtime, file_io);
            KRT_Session session = (KRT_Session)runtime.Open_Session();
            Register_Unit_Types(session, runtime.Map);
            _session = session;
            _core = Build_Core(session, Core_Start.New_Game("tg_demo", TG_State_Boot.Key));
            _core.Start();
        }

        /// <summary>
        /// 装载测试场景地图——宿主启动时一次（须在 Open_Session 之前：会话在构造时取走当时的地图引用）；
        /// 定位失败或装载失败即抛（失败必须可见 · 不静默降级）。
        /// </summary>
        /// <param name="runtime">运行环境。</param>
        /// <param name="file_io">文件 IO 服务。</param>
        internal static void Load_Map(I_Runtime runtime, I_File_IO file_io)
        {
            string? path = TG_Data_Locator.Find_File(file_io, TG_Act_Scene.Map_File_Name);
            if (path == null)
            {
                throw new InvalidOperationException("地图装载失败 ｜ 未找到数据文件 ｜ file=" + TG_Act_Scene.Map_File_Name);
            }
            if (runtime.Load_Map(path) == false)
            {
                throw new InvalidOperationException("地图装载失败 ｜ " + runtime.Map_Last_Error);
            }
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
            slot.Arg_2 = 0;
            return _buffer.Stash(slot);
        }

        /// <summary>
        /// 暂存玩家轴输入——玩家 1 的 x / y 两轴（千分位定点），下一帧起生效。
        /// </summary>
        /// <param name="axis_a">首轴值（千分位定点）。</param>
        /// <param name="axis_b">次轴值（千分位定点）。</param>
        /// <returns>已暂存返回 true；被丢弃返回 false。</returns>
        public bool Stash_Axis(int axis_a, int axis_b)
        {
            if (_disposed == true)
            {
                return false;
            }
            return _buffer.Stash_Axis(0, axis_a, axis_b);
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
        /// <param name="map">地图只读面——随 3D ACT 测试态的构造配方注入（装配层 Bind_Map 用）。</param>
        internal static void Register_Unit_Types(KRT_Session session, I_Map map)
        {
            session.Register_State(TG_State_Boot.Key, Create_Boot);
            session.Register_State(TG_State_Main_Menu.Key, Create_Main_Menu);
            session.Register_State(TG_State_Test_List.Key, Create_Test_List);
            session.Register_Modal(TG_Modal_Info.Key, Create_Info);
            session.Register_Cats(TG_Cats_Cmd.Key, Create_Cmd);
            TG_Act_Effects act_effects = new TG_Act_Effects();
            session.Register_State(TG_State_3D_Act.Key, (I_Core core) => new TG_State_3D_Act(core, map, act_effects));
            session.Register_Dogs(KST_Fsm_Service.Key, Create_Fsm);
            session.Register_Dogs(TG_Dogs_Hero.Key, Create_Hero);
            session.Register_Dogs(TG_Dogs_Entity.Key, Create_Entity_Shell);
            session.Register_Dogs(K3D_Group_Unit.Key, Create_Collision);
            session.Register_Dogs(KE_Entity_Service.Key, Create_Entity_Service);
            session.Register_Dogs(KEV_Dispatch_Unit.Key, (I_Core core) => Create_Dispatch(core, act_effects));
        }
        /// <summary>
        /// 建内核——录制与回放两条装配路径的唯一入口。
        /// </summary>
        /// <param name="session">会话。</param>
        /// <param name="start">启动起点（新局 / 复原）。</param>
        /// <returns>已装配、未启动的内核。</returns>
        internal static K_Core Build_Core(KRT_Session session, Core_Start start)
        {
            return new K_Core(session, start);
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
        /// <summary>状态机服务配方（角色状态机模板注入）。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Fsm(I_Core core)
        {
            return new KST_Fsm_Service(TG_Act_Hero_Machine.Build_Machines());
        }
        /// <summary>角色本体配方。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Hero(I_Core core)
        {
            return new TG_Dogs_Hero(core);
        }
        /// <summary>3D 判定组服务配方（场景包表注入）。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Collision(I_Core core)
        {
            return new K3D_Group_Unit(TG_Act_Scene.Build_Packs());
        }
        /// <summary>实体壳配方（实体服务按模板的单元类型键创建）。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Entity_Shell(I_Core core)
        {
            return new TG_Dogs_Entity();
        }
        /// <summary>实体服务配方（场景实体模板表注入）。</summary>
        /// <param name="core">内核入口。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Entity_Service(I_Core core)
        {
            return new KE_Entity_Service(core, TG_Act_Scene.Build_Entity_Templates());
        }
        /// <summary>事件派发单元配方（Key 表注入 · 效果集由装配层持有同一实例）。</summary>
        /// <param name="core">内核入口。</param>
        /// <param name="effects">事件效果集。</param>
        /// <returns>新实例。</returns>
        private static I_Tick_Unit Create_Dispatch(I_Core core, TG_Act_Effects effects)
        {
            return new KEV_Dispatch_Unit(new KEV_Key_Table(TG_Act_Events.Build_Entries(core, effects)));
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
                case TG_Intent.Enter_Act:
                    return TG_Data_Ids.Cmd_Enter_Act;
                case TG_Intent.Attack_Start:
                    return TG_Data_Ids.Cmd_Attack_Start;
                case TG_Intent.Attack_End:
                    return TG_Data_Ids.Cmd_Attack_End;
                case TG_Intent.Guard_Start:
                    return TG_Data_Ids.Cmd_Guard_Start;
                case TG_Intent.Guard_End:
                    return TG_Data_Ids.Cmd_Guard_End;
                case TG_Intent.Lock_Target:
                    return TG_Data_Ids.Cmd_Lock_Target;
            }
            return 0;
        }
    }
}
