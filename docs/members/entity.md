# entity.md — Entity 通用系统成员

> 类型：系统模块（`Keel_Main` 单程序集内 `Systems/Entity/`，类前缀 `KE_`）
> 定位：**实体服务**——实体的唯一对外门面：模板表 · 槽号分配与回收 · 创建 / 销毁编排 · 向各通用系统注册。
> 边界：不写位置与碰撞（SpaceMap）· 不写 AI / 战斗 / 经济 · 不写表现（实体壳） · 不自造单元身份（`Unit_ID` 归内核）。
> 状态：已落（K51 · 2026-12-07）· 命名经命名闸门确认（2026-12-07 莎裁）。
> 版本：随 `Keel_Main` 同版本演进（单程序集无独立版本线）

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 实体池与生命周期的唯一门面 | 游戏对象基类（实体壳仍由游戏侧提供，本系统只编排） |
| 模板表持有者（静态配置，装配期注入） | 属性 / BUFF / 技能系统（由后续成员承担，本系统只留槽位与键） |
| 各通用系统的调用方（按需求二度封装） | 各通用系统的替代者（位置、阻挡、检索仍在 SpaceMap） |
| 槽号 `Entity_ID` 的分配与回收者 | 单元身份发放者（`Unit_ID` / `Type_ID` 由内核创建路径写入） |

**一句话：** 实体服务是实体的唯一门面，通用系统是它的下游执行者。

## 二、通则：通用系统对外接口化（2026-12-07 莎裁）

| # | 规则 |
|:--:|:--|
| 1 | 每个通用系统**内部固定**，对外**只暴露接口**（`KSM_` / `KE_` 实现类不出现在其他系统与游戏侧新代码里） |
| 2 | **实体服务是通用系统的统一门面**——它引用各系统接口，按游戏需求**二度封装**（如位置、半径、存亡判定的统一入口） |
| 3 | 系统与系统之间只经接口互认；具体实例由**装配层**交到接口位（`TG_Game` 的 boot 是唯一知道多方名字的地方） |
| 4 | 判据：实体服务之外的游戏侧代码出现 `KSM_*` 或任何通用系统的实现类型 → 违规 |

**射程：** 本通则自 Entity 起适用于此后新增的全部通用系统；SpaceMap 的公开面按**存量**处理——K52 换代时收进实体服务门面后，游戏侧不再直连。

## 三、契约面

| 类型 | 职责 |
|:--|:--|
| `KE_Entity_Service` | Unit 壳（`I_Dogs_Unit`，键 `entity.service`）+ 实体池与门面方法 |
| `KE_Entity_Template` | 模板：`Entity_Key` / `Unit_Key` / `Radius` / `Pass_Level` / `Height`（两球心距 · 2026-12-28 增 · `readonly struct`） |
| `KE_Entity_Blocks` | 块 ID 与槽容量常量 |
| `KE_Block_Spec` | 块规格（装配层照它建块；不扰动 `KSM_Block_Spec`） |
| `KE_Create_Result` | `Create_OK` / `Create_Slot_Full` / `Create_Key_Not_Found` / `Create_Unit_Failed` |
| `KE_Destroy_Result` | `Destroy_OK` / `Destroy_Not_Found` |
| `KE_Entity_Listener` | 系统的接收面：`On_Created(entity_id, unit_id)` · `On_Destroyed(entity_id)` |
| `KE_Entity_Source` | 实体服务的查询面（供各系统反查）：`Get_Unit_Id` · `Get_Radius` · `Has_Entity` · `Get_Heading`（K165）· `Get_Collision_Slot`（K174） |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()` · 构造 `(I_Core, KE_Entity_Template[])`（模板装配期注入）· `Bind_Data(I_Data_Space)` · `Bind_Listener(KE_Entity_Listener)` |
| 池 | `Create_Entity(entity_key, out entity_id, out unit_id)` · `Destroy_Entity(entity_id)` · `Get_Used_Count()` · `Has_Entity(entity_id)` |
| 查询 | `Get_Entity_Id(unit_id)` · `Get_Unit_Id(entity_id)` · `Get_Entity_Key(entity_id)` · `Get_Radius(entity_id)` |
| 朝向 | `Get_Heading(entity_id)` → int · `Set_Heading(entity_id, heading)` → bool（K165 · 实体实例参数 · 千分位定点弧度制 · 0 = 正面朝 +X · 本轮预留） |
| 胶囊 | `Bind_Collision(K3D_Group_Unit)`（装配层注入 · K174）· `Set_Collision_Slot(entity_id, slot)` → bool · `Get_Collision_Slot(entity_id)` → int |
| 注入 | `Inject_Momentum(entity_id, jx, jy, jz)` → bool（K174 · **对外唯一注入入口** · entity → 胶囊槽号 → 追加 K3D 注入缓冲 · 满 / 无胶囊 / 未绑即出声返 false） |

**查询语义：** 未命中一律返 `0` / 空串且**不出声**——查询命中空集是正常态，不是错误。

## 四、数据面

**住数据区块（随整区打包、进快照）：** 段 `3000–3099`，本批占用 `3000–3002` · `3005` · `3006`（`3003` / `3004` 已退役）。

| 块 ID | 名字 | 类型 | 长度 | 含义 |
|:--:|:--|:--|:--:|:--|
| 3000 | `Slot_Unit_Id` | int | 4096 | 槽位对应单元实例号，`0` = 空槽 |
| 3001 | `Slot_Key_Index` | int | 4096 | 模板序号（模板表下标 +1），`0` = 无 |
| 3002 | `Slot_Flags` | int | 4096 | bit0 = 活跃 |
| 3005 | `Slot_Heading` | int | 4096 | 实体实例朝向（千分位定点弧度制 · 0 = 正面朝 +X · 创建与销毁归零 · K165 预留参数位） |
| 3006 | `Slot_Collision` | int | 4096 | 实体自己的 3D 胶囊组槽号（`0` = 未建 · 创建与销毁归零 · K174 · 注入动量寻路用） |

**住系统字段（静态，不进快照）：** 模板表 `KE_Entity_Template[]`（装配期注入、只读）+ 模板键下标表（`Entity_Key` → 序号）。

判据（`design-data.md` §十）：模板是外部数据集写死的静态值——删掉它，无法靠「快照 + 重算」还原，故必须存在；但它本身不是演进状态，故住内存、不进块、不随存档走。

**槽号口径：** `Entity_ID` 有效域 `1..4096`，`0` = 无效哨兵。glossary 的 `Entity_Max = 65536` 是格式上限（16 bit），本批登记长度取 4096；扩容须**开新块 ID**（登记长度不可改）。

**空闲号不落盘（K52 退役 `3003` / `3004`）：** 空闲集合完全由 `Slot_Flags` 决定，取号时**现扫最小空号**（`Find_Free_Slot`）。曾经的空闲栈（LIFO 清单 + 栈顶）是派生量：它记录「谁先被取、谁后被还」的过程，而不是可复原的事实——新局「填栈 → 取用」与快照复原「直接填栈态 → 取用」会得到不同栈序，导致同帧序下 `Entity_ID` 分配不同（违反硬确定性，判例 2026-12-07）。现扫 4096 次在创建路径上无感，不值得为省它维护一份会分叉的状态。**判据：可以推算的数据一律不落 `Data_Space`**——保持数据区纯粹与单一真相源。

## 五、行为规格

### 5.1 创建（`Create_Entity`）

| 步 | 动作 | 失败处置 |
|:--:|:--|:--|
| 1 | 查模板：`Entity_Key` 未登记 | 返 `Create_Key_Not_Found`，出声 |
| 2 | 取槽：按 `Slot_Flags` 现扫最小空号（无空号即 0） | 返 `Create_Slot_Full`，出声 |
| 3 | `core.Create_Dogs(template.Unit_Key)` | 返 null → `Create_Unit_Failed`，出声（槽未占用，无需回退） |
| 4 | 写 `Slot_Unit_Id` / `Slot_Key_Index` / `Slot_Flags`（活跃）· `Slot_Heading` 归零 | —— |
| 5 | 通知各系统：`On_Created(entity_id, unit_id)` | 系统拒绝时由该系统出声并经 `Destroy_Entity` 回滚 |

- 槽号取**最小空号**——分配序列确定，同输入同结果；空闲集合由 `Slot_Flags` 唯一决定，不维护清单
- 实体壳已改为按 `Unit_ID` 反查槽号（`Get_Entity_Id`，首帧一次），此后以 `Entity_ID` 调空间系统

### 5.2 销毁（`Destroy_Entity`）

| 步 | 动作 |
|:--:|:--|
| 1 | 槽不活跃 → 返 `Destroy_Not_Found` |
| 2 | 通知各系统 `On_Destroyed(entity_id)`（在清槽**之前**——系统仍可取到该实体的半径与键） |
| 3 | 清 `Slot_Unit_Id` / `Slot_Key_Index` / `Slot_Flags` / `Slot_Heading` |
| 4 | `core.Destroy(unit_id)`——单元出表、指令码撤销 |

### 5.3 注册与通知（`KE_Entity_Listener`）

- 本批**未接任何监听者**——SpaceMap 仍按 `Unit_ID` 索引、落位由游戏侧生成装置调用；接口与通知链已在实体服务内落码，由测试替身覆盖
- K52 换代时 SpaceMap 实现本接口并改按 `Entity_ID` 索引，转换经 `KE_Entity_Source` 完成
- 监听者只有一个入口（`Bind_Listener`）——多个时改为数组，本批不预铺
- 通知是**同步**的：发生在创建/销毁调用栈内，不排队到帧末

## 六、与内核的关系

| 面 | 做法 |
|:--|:--|
| 分类 | **Dogs**——创建 / 销毁世界实体属世界演进，modal 栈非空时随整类跳过 |
| 身份 | 一个 `I_Dogs_Unit` 实例（键 `entity.service`）；实体身份 = 内核 `Unit_ID`，本系统只增发槽号 |
| 状态 | 全部演进状态住数据区块；类字段只放模板表、数据区引用与监听者引用（注入依赖） |
| View | `Get_View()` 返回空串——表现归实体壳 |
| 指令 | 不响应任何指令（`Get_Command_Codes` 空）；创建由游戏侧调用发起，不占指令段 |
| 创建 | 内核按类型键 `entity.service` 从会话注册表构造；块由装配层按 `Get_Block_Spec()` 开辟 |

## 七、与其他系统的关系

| 系统 | 本批（K51） | K52 起 |
|:--|:--|:--|
| SpaceMap | 未接——游戏侧生成装置在创建后直接调 `Allocate(unit_id, …)` | 实现 `KE_Entity_Listener`，改按 `Entity_ID` 索引，半径从 `KE_Entity_Source.Get_Radius` 取（块 `2001` 的半径分量退役） |
| 后续系统（战斗 / 经济等） | 未接 | 一律实现 `KE_Entity_Listener`，经 `KE_Entity_Source` 反查 |

**装配顺序（`TG_Game` 的责任）：** 实体服务排在 SpaceMap 之后、实体壳之前——监听者与模板在 boot 的 Tick 里就位。

## 八、已知边界与后续

| 项 | 现状 |
|:--|:--|
| 槽容量 | 4096，满则硬拒绝（不自动扩容；扩容开新块 ID） |
| 属性系统 | 未上——模板只有键 / 单元类型键 / 半径；属性表待后续成员或游戏侧自带 |
| 多监听者 | 未上（单监听者） |
| 实体壳的反查 | 首帧按 `Unit_ID` 反查，构造期不注入模板（会话注册表的工厂不带参数） |
| TG 生成装置 | `TG_Dogs_Spawner` 改调 `Create_Entity`，不再直连 `Create_Dogs` |
