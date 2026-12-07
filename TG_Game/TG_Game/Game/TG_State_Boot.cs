using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 启动 state——内核的起点，对应游戏侧的 main()，也是装配层唯一的落脚点。
    /// 启动帧（第 -1 帧）完成装配（建块 → 建装置 → 拉起首态），随后自身让位（state 只替换、不销毁）。
    /// 与普通 state 无异：内核入口由会话注册表的工厂注入，不再有构造后回填。
    /// 平台层不得直接调用创建 / 销毁——世界变更只由 Unit 的 Tick 触发。
    /// </summary>
    public sealed class TG_State_Boot : TG_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.state.boot";

        /// <summary>
        /// 内核入口——工厂注入（结构依赖，不是演进状态）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 是否已装配——只装配一次。
        /// </summary>
        private bool _assembled;

        /// <summary>
        /// 构造启动态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        public TG_State_Boot(I_Core core)
        {
            _core = core;
        }

        /// <summary>
        /// 单元类型键。
        /// </summary>
        public override string Unit_Key
        {
            get
            {
                return Key;
            }
        }

        /// <summary>
        /// 单元名。
        /// </summary>
        public override string Unit_Name
        {
            get
            {
                return "state.boot";
            }
        }

        /// <summary>
        /// 每帧推进——首帧完成装配并拉起主菜单，此后空转等待替换生效。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_assembled == true)
            {
                return;
            }
            _assembled = true;
            // [段1] 建块——数据区先备好，后面的态与装置才有着落
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Scroll_Pos, 1, "人员信息滚动位置");
            _core.Data.Add_Block_Bool(TG_Data_Ids.Block_Window_Visible, 1, "人员信息窗口可见");
            _core.Data.Add_Block_Str(TG_Data_Ids.Block_Test_Items, TG_Data_Ids.Item_Slot_Count, "测试项目条目");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Intent_Flags, 4, "命令意图标志");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Main_Menu_Ticks, 1, "主菜单驻留帧数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Test_List_Ticks, 1, "测试列表驻留帧数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Modal_Frames, 1, "信息模态滚动帧计数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Spawn_Count, 1, "待生成实体数量");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_World_Cmd, 2, "3D 场景指令请求");
            // [段2] 建通用系统的池——块规格由成员自持，装配层照规格开辟
            KSM_Block_Spec[] specs = KSM_SpaceMap.Get_Block_Spec();
            for (int i = 0; i < specs.Length; i = i + 1)
            {
                if (specs[i].Is_Long == true)
                {
                    _core.Data.Add_Block_Long(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
                else
                {
                    _core.Data.Add_Block_Int(specs[i].Block_Id, specs[i].Length, specs[i].Note);
                }
            }
            KE_Block_Spec[] entity_specs = KE_Entity_Service.Get_Block_Spec();
            for (int i = 0; i < entity_specs.Length; i = i + 1)
            {
                if (entity_specs[i].Is_Long == true)
                {
                    _core.Data.Add_Block_Long(entity_specs[i].Block_Id, entity_specs[i].Length, entity_specs[i].Note);
                }
                else
                {
                    _core.Data.Add_Block_Int(entity_specs[i].Block_Id, entity_specs[i].Length, entity_specs[i].Note);
                }
            }
            // [段3] 建装置——指令处理者随创建自动登记
            _core.Create_Cats(TG_Cats_Cmd.Key);
            // [段4] 拉起首态——自身让位
            _core.Create_State(TG_State_Main_Menu.Key);
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.boot\nRole:启动起点\n";
        }

        /// <summary>
        /// 画面片段——启动态不呈现业务内容。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return "#state.boot\n阶段:Boot\n";
        }
    }
}
