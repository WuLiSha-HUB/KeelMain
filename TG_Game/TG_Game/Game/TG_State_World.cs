using System;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D 测试场景态——测试项目列表的下一层，承载空间地图的场景内操作。
    /// 本态只做世界结构变更：销毁实体由它在 Tick 里逐个发起；创建实体仍归生成装置。
    /// 场景的表现（棋盘、实体圆片、镜头）全在外观层，本态只出 View 事实。
    /// </summary>
    public sealed class TG_State_World : TG_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.state.world";

        /// <summary>
        /// 内核入口——销毁实体与切态走它（注入依赖）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 空间地图系统——取全部实体、释放槽位（注入依赖）。
        /// </summary>
        private readonly KSM_SpaceMap _space;

        /// <summary>
        /// 实体服务——销毁实体的唯一入口（注入依赖）。
        /// </summary>
        private readonly KE_Entity_Service _entities;

        /// <summary>
        /// 构造场景态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="space">空间地图系统。</param>
        /// <param name="entities">实体服务。</param>
        public TG_State_World(I_Core core, KSM_SpaceMap space, KE_Entity_Service entities)
        {
            _core = core;
            _space = space;
            _entities = entities;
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
                return "TG_State_World";
            }
        }

        /// <summary>
        /// 每帧推进——先处理销毁全部，再处理返回列表；两者都是世界结构变更，只在此发起。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            Span<int> world_cmd = span.Data.Get_Int(TG_Data_Ids.Block_World_Cmd);
            if (world_cmd[TG_Data_Ids.World_Cmd_Delete_All] != 0)
            {
                world_cmd[TG_Data_Ids.World_Cmd_Delete_All] = 0;
                Delete_All();
            }
            if (span.Data.Get_Int_Read(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Open_List] != 0)
            {
                span.Data.Get_Int(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Open_List] = 0;
                _core.Create_State(TG_State_Test_List.Key);
            }
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.world\nRole:3D 测试场景\n";
        }

        /// <summary>
        /// 画面片段——报阶段与当前存活实体数。
        /// </summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            return "#state.world\n阶段:World\n实体数:" + _space.Get_Used_Count().ToString() + "\n";
        }

        /// <summary>
        /// 销毁全部实体——逐个经实体服务销毁；清槽由空间地图的销毁通知自动完成。
        /// </summary>
        private void Delete_All()
        {
            Span<int> ids = stackalloc int[KSM_Space_Blocks.Slot_Capacity];
            int count = _space.Get_All_Entity_Ids(ids);
            for (int i = 0; i < count; i = i + 1)
            {
                if (i >= ids.Length)
                {
                    break;
                }
                _entities.Destroy_Entity(ids[i]);
            }
        }
    }
}
