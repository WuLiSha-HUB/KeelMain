using System;
using System.Text;
using Keel_Main;

namespace TG_Game
{
    /// <summary>
    /// 3D ACT 测试态——3D ACT 第一期的测试宿主状态（键 tg.state.3d_act）。
    /// 首帧装配（建块 → 建状态机服务与角色状态机 → 建角色本体并注入状态机），之后只计数驻留帧。
    /// 角色状态机的转移由角色本体（TG_Dogs_Hero）驱动；本态不解析指令。
    /// </summary>
    public sealed class TG_State_3D_Act : TG_Unit_Base, I_State_Unit
    {
        /// <summary>
        /// 单元类型键——会话注册表与快照结构段的序列化名。
        /// </summary>
        public const string Key = "tg.state.3d_act";

        /// <summary>
        /// 内核入口——装配与驻留帧读用（注入依赖，不是演进状态）。
        /// </summary>
        private readonly I_Core _core;

        /// <summary>
        /// 地图只读面——测试场景地形（装配层 Bind_Map 用 · 亦供 #act.map 画面段）。
        /// </summary>
        private readonly I_Map _map;

        /// <summary>
        /// 是否已装配——只装配一次。
        /// </summary>
        private bool _assembled;

        /// <summary>
        /// 是否正在退出——退场分两步：当帧销毁单元，下一帧释放块并换态。
        /// </summary>
        private bool _exiting;

        /// <summary>
        /// 状态机服务引用——退出时销毁用。
        /// </summary>
        private KST_Fsm_Service? _fsm;

        /// <summary>
        /// 3D 判定组服务引用——退出时销毁用。
        /// </summary>
        private K3D_Group_Unit? _collision;

        /// <summary>
        /// 事件派发单元引用——退出时销毁用。
        /// </summary>
        private KEV_Dispatch_Unit? _dispatch;

        /// <summary>
        /// 角色本体引用——退出时销毁用。
        /// </summary>
        private TG_Dogs_Hero? _hero;

        /// <summary>
        /// 实体服务引用——退出时销毁用（K174）。
        /// </summary>
        private KE_Entity_Service? _entity;

        /// <summary>
        /// 角色实体槽号——退出时销毁实体用（K174）。
        /// </summary>
        private int _hero_entity;

        /// <summary>
        /// 靶子实体槽号——退出时销毁实体用（K174）。
        /// </summary>
        private int _target_entity;

        /// <summary>
        /// 事件效果集——装配层持有同一实例（注入动量绑定用 · K174）。
        /// </summary>
        private readonly TG_Act_Effects _effects;

        /// <summary>
        /// 构造 3D ACT 测试态。
        /// </summary>
        /// <param name="core">内核入口。</param>
        /// <param name="map">地图只读面——装配层 Bind_Map 用（进程级共享 · 非演进状态）。</param>
        /// <param name="effects">事件效果集（装配层持有同一实例）。</param>
        public TG_State_3D_Act(I_Core core, I_Map map, TG_Act_Effects effects)
        {
            _core = core;
            _map = map;
            _effects = effects;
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
                return "state.3d_act";
            }
        }

        /// <summary>
        /// 每帧推进——首帧装配，之后计数驻留帧。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        public override void Tick(Frame_Span span)
        {
            if (_exiting == true)
            {
                Exit();
                return;
            }
            if (_assembled == false)
            {
                _assembled = true;
                Assemble();
            }
            if (Consume_Back_Main(span) == true)
            {
                _exiting = true;
                Destroy_Units();
                return;
            }
            Span<int> ticks = span.Data.Get_Int(TG_Data_Ids.Block_Act_Ticks);
            ticks[0] = ticks[0] + 1;
        }

        /// <summary>
        /// 单元信息串。
        /// </summary>
        /// <returns>信息。</returns>
        public override string Get_Unit_Info()
        {
            return "#state.3d_act\nRole:3D ACT 测试态\n";
        }

        /// <summary>画面片段——报驻留帧数、命中数与靶生命（退出中与未装配时的块不可读，走静态串）。</summary>
        /// <returns>View 串。</returns>
        public override string Get_View()
        {
            if (_exiting == true)
            {
                return "#state.3d_act\n阶段:退出\n";
            }
            if (_assembled == false)
            {
                return "#state.3d_act\n阶段:3D_Act\n驻留帧数:0\n命中数:0\n靶生命:0\n";
            }
            ReadOnlySpan<int> ticks = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Act_Ticks);
            ReadOnlySpan<int> hits = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Act_Hit_Count);
            ReadOnlySpan<int> hp = _core.Data.Get_Int_Read(TG_Data_Ids.Block_Act_Target_Hp);
            return "#state.3d_act\n阶段:3D_Act\n驻留帧数:" + ticks[0].ToString() + "\n命中数:" + hits[0].ToString() + "\n靶生命:" + hp[0].ToString() + "\n" + Build_Map_View();
        }

        /// <summary>地图画面段——`#act.map`：尺寸X / 尺寸Y / 格距 + 地形表行（逐行 `地形表:` · 地形号|地形键|图集）+ 高度行（逐行 `高度:` · | 分隔 · 顶点高度千分位）+ 地形行（逐行 `地形:` · 每格地形号）+ 墙行（逐行 `墙:` · 1 = 不可步行）。 供外观层画地形（TG_View 对 Keel 零依赖，只解析本段）。</summary>
        /// <returns>View 串。</returns>
        private string Build_Map_View()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("#act.map\n");
            builder.Append("尺寸X:").Append(_map.Size_X).Append('\n');
            builder.Append("尺寸Y:").Append(_map.Size_Y).Append('\n');
            builder.Append("格距:").Append(_map.Cell_Size).Append('\n');
            for (int terrain_id = 1; terrain_id <= _map.Terrain_Count; terrain_id = terrain_id + 1)
            {
                builder.Append("地形表:").Append(terrain_id).Append('|')
                    .Append(_map.Get_Terrain_Key(terrain_id)).Append('|')
                    .Append(_map.Get_Terrain_Atlas(terrain_id)).Append('\n');
            }
            for (int vy = 0; vy <= _map.Size_Y; vy = vy + 1)
            {
                builder.Append("高度:");
                for (int vx = 0; vx <= _map.Size_X; vx = vx + 1)
                {
                    if (vx > 0)
                    {
                        builder.Append('|');
                    }
                    builder.Append(_map.Get_Vertex_Height(vx, vy));
                }
                builder.Append('\n');
            }
            for (int gy = 0; gy < _map.Size_Y; gy = gy + 1)
            {
                builder.Append("地形:");
                for (int gx = 0; gx < _map.Size_X; gx = gx + 1)
                {
                    if (gx > 0)
                    {
                        builder.Append('|');
                    }
                    builder.Append(_map.Get_Terrain(gx, gy));
                }
                builder.Append('\n');
            }
            for (int gy = 0; gy < _map.Size_Y; gy = gy + 1)
            {
                builder.Append("墙:");
                for (int gx = 0; gx < _map.Size_X; gx = gx + 1)
                {
                    if (gx > 0)
                    {
                        builder.Append('|');
                    }
                    if (_map.Get_Pass_Level(gx * I_Map.Sub_Per_Cell, gy * I_Map.Sub_Per_Cell) == Pass_Level.Pass_Free)
                    {
                        builder.Append('0');
                    }
                    else
                    {
                        builder.Append('1');
                    }
                }
                builder.Append('\n');
            }
            return builder.ToString();
        }

        /// <summary>首帧装配——建块 → 建状态机服务 → 建 3D 判定与事件派发 → 摆场景组（角色胶囊 / 靶子）→ 建角色本体并注入。
        /// 任一步失败即出声并止步（不静默继续）。</summary>
        private void Assemble()
        {
            // [段1] 建块——状态机块按规格开辟 + 本态驻留帧计数
            KST_Fsm_Block_Spec[] specs = KST_Fsm_Service.Get_Block_Spec();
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
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Act_Ticks, 1, "3D ACT 态驻留帧数");
            // [段2] 建状态机服务——按类型键由内核创建，随后绑定数据区与内核入口
            KST_Fsm_Service? fsm = _core.Create_Dogs(KST_Fsm_Service.Key) as KST_Fsm_Service;
            if (fsm == null)
            {
                Write_Log("装配失败 ｜ 原因=状态机服务创建失败");
                return;
            }
            _fsm = fsm;
            fsm.Bind_Data(_core.Data);
            fsm.Bind_Core(_core);
            int slot = 0;
            KST_Fsm_Create_Result create_result = fsm.Create_Fsm(TG_Act_Hero_Machine.Machine_Key, out slot);
            if (create_result != KST_Fsm_Create_Result.Create_OK)
            {
                Write_Log("装配失败 ｜ 原因=角色状态机创建被拒 ｜ 结果=" + create_result.ToString());
                return;
            }
            // [段3] 建 3D 判定 + 事件派发 + 场景（角色胶囊 / 靶子）
            K3D_Block_Spec[] k3d_specs = K3D_Group_Unit.Get_Block_Spec();
            for (int i = 0; i < k3d_specs.Length; i = i + 1)
            {
                if (k3d_specs[i].Is_String == true)
                {
                    _core.Data.Add_Block_Str(k3d_specs[i].Block_Id, k3d_specs[i].Length, k3d_specs[i].Note);
                }
                else if (k3d_specs[i].Is_Long == true)
                {
                    _core.Data.Add_Block_Long(k3d_specs[i].Block_Id, k3d_specs[i].Length, k3d_specs[i].Note);
                }
                else
                {
                    _core.Data.Add_Block_Int(k3d_specs[i].Block_Id, k3d_specs[i].Length, k3d_specs[i].Note);
                }
            }
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Act_Hit_Count, 1, "3D ACT 靶子命中计数");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Act_Attack_Slot, 1, "3D ACT 当前攻击胶囊槽号");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Act_Target_Hp, 1, "3D ACT 靶子生命");
            _core.Data.Add_Block_Int(TG_Data_Ids.Block_Act_Hit_Stop, 1, "3D ACT 顿帧剩余帧数");
            _core.Data.Get_Int(TG_Data_Ids.Block_Act_Target_Hp)[0] = TG_Act_Scene.Target_Hp_Max;
            K3D_Group_Unit? collision = _core.Create_Dogs(K3D_Group_Unit.Key) as K3D_Group_Unit;
            if (collision == null)
            {
                Write_Log("装配失败 ｜ 原因=3D 判定服务创建失败");
                return;
            }
            _collision = collision;
            collision.Bind_Data(_core.Data);
            collision.Bind_Core(_core);
            collision.Bind_Map(_map);
            KEV_Dispatch_Unit? dispatch = _core.Create_Dogs(KEV_Dispatch_Unit.Key) as KEV_Dispatch_Unit;
            if (dispatch == null)
            {
                Write_Log("装配失败 ｜ 原因=事件派发单元创建失败");
                return;
            }
            _dispatch = dispatch;
            dispatch.Bind_Core(_core);
            collision.Bind_Sink(dispatch);
            // [段3b] 实体服务——块按规格开辟 → 绑数据区与 3D 胶囊服务 → 建 hero / target 两个实体（K174）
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
            KE_Entity_Service? entity = _core.Create_Dogs(KE_Entity_Service.Key) as KE_Entity_Service;
            if (entity == null)
            {
                Write_Log("装配失败 ｜ 原因=实体服务创建失败");
                return;
            }
            _entity = entity;
            entity.Bind_Data(_core.Data);
            entity.Bind_Collision(collision);
            _effects.Bind_Entity(entity);
            int hero_entity = 0;
            int hero_entity_unit = 0;
            if (entity.Create_Entity(TG_Act_Scene.Group_Hero, out hero_entity, out hero_entity_unit) != KE_Create_Result.Create_OK)
            {
                Write_Log("装配失败 ｜ 原因=角色实体创建被拒");
                return;
            }
            int target_entity = 0;
            int target_entity_unit = 0;
            if (entity.Create_Entity(TG_Act_Scene.Group_Target, out target_entity, out target_entity_unit) != KE_Create_Result.Create_OK)
            {
                Write_Log("装配失败 ｜ 原因=靶子实体创建被拒");
                return;
            }
            _hero_entity = hero_entity;
            _target_entity = target_entity;
            int hero_group = 0;
            K3D_Create_Result hero_group_result = collision.Create_Group(TG_Act_Scene.Pack_Key, TG_Act_Scene.Group_Hero, 0, hero_entity, "", "", "", out hero_group);
            if (hero_group_result != K3D_Create_Result.Create_OK)
            {
                Write_Log("装配失败 ｜ 原因=角色胶囊创建被拒 ｜ 结果=" + hero_group_result.ToString());
                return;
            }
            if (collision.Set_Group_Origin(hero_group, TG_Act_Scene.Hero_Start_X, TG_Act_Scene.Hero_Start_Y, TG_Act_Scene.Hero_Start_Z) == false)
            {
                Write_Log("装配失败 ｜ 原因=角色胶囊原点设置被拒");
                return;
            }
            if (entity.Set_Collision_Slot(hero_entity, hero_group) == false)
            {
                Write_Log("装配失败 ｜ 原因=角色实体胶囊槽号写入被拒");
                return;
            }
            int target_group = 0;
            K3D_Create_Result target_result = collision.Create_Group(TG_Act_Scene.Pack_Key, TG_Act_Scene.Group_Target, 1, target_entity, "", "", "", out target_group);
            if (target_result != K3D_Create_Result.Create_OK)
            {
                Write_Log("装配失败 ｜ 原因=靶子创建被拒 ｜ 结果=" + target_result.ToString());
                return;
            }
            if (collision.Set_Group_Origin(target_group, TG_Act_Scene.Target_Origin_X, TG_Act_Scene.Target_Origin_Y, 0) == false)
            {
                Write_Log("装配失败 ｜ 原因=靶子原点设置被拒");
                return;
            }
            if (entity.Set_Collision_Slot(target_entity, target_group) == false)
            {
                Write_Log("装配失败 ｜ 原因=靶子实体胶囊槽号写入被拒");
                return;
            }
            // [段4] 建角色本体——建好后注入状态机服务、槽号与 3D 判定服务
            TG_Dogs_Hero? hero = _core.Create_Dogs(TG_Dogs_Hero.Key) as TG_Dogs_Hero;
            if (hero == null)
            {
                Write_Log("装配失败 ｜ 原因=角色本体创建失败");
                return;
            }
            _hero = hero;
            hero.Bind_Fsm(fsm, slot);
            hero.Bind_Collision(collision, hero_group);
            hero.Bind_Entity(hero_entity);
        }

        /// <summary>
        /// 消费返回主菜单意图——读意图标志，置位即清并返回 true。
        /// </summary>
        /// <param name="span">本帧入参。</param>
        /// <returns>曾置位返回 true。</returns>
        private bool Consume_Back_Main(Frame_Span span)
        {
            if (span.Data.Get_Int_Read(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Back_Main] == 0)
            {
                return false;
            }
            span.Data.Get_Int(TG_Data_Ids.Block_Intent_Flags)[TG_Data_Ids.Intent_Back_Main] = 0;
            return true;
        }

        /// <summary>
        /// 销毁本态建起的四个单元（角色本体 / 事件派发 / 3D 判定 / 状态机）——帧末生效。
        /// </summary>
        private void Destroy_Units()
        {
            Destroy_Unit(_hero);
            Destroy_Unit(_dispatch);
            if (_entity != null)
            {
                if (_hero_entity > 0)
                {
                    _entity.Destroy_Entity(_hero_entity);
                }
                if (_target_entity > 0)
                {
                    _entity.Destroy_Entity(_target_entity);
                }
            }
            Destroy_Unit(_entity);
            Destroy_Unit(_collision);
            Destroy_Unit(_fsm);
        }

        /// <summary>
        /// 销毁单个单元并核结果——非 Control_OK 即出声。
        /// </summary>
        /// <param name="unit">单元实例；null 跳过。</param>
        private void Destroy_Unit(I_Tick_Unit? unit)
        {
            if (unit == null)
            {
                return;
            }
            Control_Result result = _core.Destroy(unit.Unit_ID);
            if (result != Control_Result.Control_OK)
            {
                Write_Log("退出销毁被拒 ｜ unit=" + unit.Unit_Name + " ｜ 结果=" + result.ToString());
            }
        }

        /// <summary>
        /// 退场第二步——释放本态建起的全部块后换回主菜单态（单元已在上一步销毁）。
        /// </summary>
        private void Exit()
        {
            Release_Blocks();
            _core.Create_State(TG_State_Main_Menu.Key);
        }

        /// <summary>
        /// 释放本态建起的全部块——状态机块 + 3D 判定块 + TG 侧六块；重进本态时可重新开辟。
        /// </summary>
        private void Release_Blocks()
        {
            KST_Fsm_Block_Spec[] fsm_specs = KST_Fsm_Service.Get_Block_Spec();
            for (int i = 0; i < fsm_specs.Length; i = i + 1)
            {
                _core.Data.Release_Block(fsm_specs[i].Block_Id);
            }
            K3D_Block_Spec[] k3d_specs = K3D_Group_Unit.Get_Block_Spec();
            for (int i = 0; i < k3d_specs.Length; i = i + 1)
            {
                _core.Data.Release_Block(k3d_specs[i].Block_Id);
            }
            KE_Block_Spec[] entity_specs = KE_Entity_Service.Get_Block_Spec();
            for (int i = 0; i < entity_specs.Length; i = i + 1)
            {
                _core.Data.Release_Block(entity_specs[i].Block_Id);
            }
            _core.Data.Release_Block(TG_Data_Ids.Block_Act_Ticks);
            _core.Data.Release_Block(TG_Data_Ids.Block_Act_Hit_Count);
            _core.Data.Release_Block(TG_Data_Ids.Block_Act_Attack_Slot);
            _core.Data.Release_Block(TG_Data_Ids.Block_Act_Target_Hp);
            _core.Data.Release_Block(TG_Data_Ids.Block_Act_Hit_Stop);
        }

        /// <summary>
        /// 写一条日志——出声经 I_Core.Log。
        /// </summary>
        /// <param name="context">日志内容。</param>
        private void Write_Log(string context)
        {
            _core.Log.Log_Write(Log_Levels.Log_Level_Warn, "state.3d_act", context);
        }
    }
}
