# state-machine.md — 状态机（系统模块）

> 类型：系统模块（`Keel_Main` 单程序集 · `Systems/StateMachine/` · 类前缀 `KST_`）
> 定位：纯逻辑有限状态机（FSM）黑盒——按模板新建状态机实体 · 输入事件 · 读当前状态；内部逻辑完全内聚。
> 边界：不做判定 / 伤害 / 表现（游戏本体）· 不依赖实体服务（2D / 3D 通用）· 不响应指令。
> 版本：随 `Keel_Main` 同版本演进
> 状态：已落（K140 · 2026-12-23）· 命名经命名闸门确认（2026-12-23 莎裁）

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 纯逻辑 FSM：模板 → 状态机实体 → 事件输入 → 状态读出 | 行为树 / 寻路 / 评分系统 |
| 通用：不绑实体、不绑 2D / 3D | 游戏规则（攻击窗口 / 伤害 / 架势 → 游戏本体） |
| 状态改变的唯一权威 | 效果的执行者（效果由消费方按状态差触发） |

**黑盒契约（莎裁 · 2026-12-23）：** 对外只有三件事——按模板新建状态机实体 · 给实体输入事件 · 读实体当前状态。内部逻辑完全内聚。

**五条定案（莎裁 · 2026-12-23）：**

| # | 裁 |
|:--:|:--|
| 1 | 规则走**静态表**（状态机之后要接入编辑器） |
| 2 | 实例形态 = **槽位服务 Dogs Unit** |
| 3 | 转移判据 = **事件 + 超时**（不加条件槽） |
| 4 | FSM 只维护和调度状态——黑盒三接口（新建 / 输入事件 / 读状态），内部逻辑完全内聚 |
| 5 | **独立槽号**（不绑 `Entity_ID`，2D / 3D 通用） |

## 二、模型

```
机器模板（静态 · 装配期注入）＝ 状态定义集 + 转移定义集 + 初始态
  └ 状态机实体（槽）＝ 当前状态 · 驻留帧数 · 模板序号
```

### 2.1 静态表（不进快照）

| 结构 | 字段 | 说明 |
|:--|:--|:--|
| `KST_Fsm_State_Def` | `State_Id` (int) · `Name` (string) · `Duration_Frames` (int) · `Timeout_State` (int) | `Duration_Frames` 0 = 不限 · `Timeout_State` 0 = 无超时去向 |
| `KST_Fsm_Edge_Def` | `From_State` (int) · `Event_Key` (string) · `To_State` (int) | `From_State` 0 = 任意态（通配） |
| `KST_Fsm_Machine` | `Machine_Key` (string) · `Init_State` (int) · `State_Defs` · `Edge_Defs` | 模板键小写点分 |

- 状态号 `1..N`（`0` 保留 = 无状态 / 空槽哨兵）；事件 Key 是 `string`（`StringComparison.Ordinal`）
- 住系统字段、装配期注入、不进快照（`design-data.md` §十 静态层）
- **可由编辑器接入**——表是纯数据；外部格式待定（编辑器接入时定）
- 装配期校验（抛异常拒装）：机器键重复 · 状态重号 · 初始态不存在 · 超时去向不存在 · 转移指向不存在的状态 · 重复 `(From_State, Event_Key)`

### 2.2 运行态（块 `5000–5099` · 进快照）

| ID | 名字 | 类型 | 长度 | 含义 |
|:--:|:--|:--|:--:|:--|
| 5000 | `Slot_State` | int | 4096 | 当前状态号；`0` = 空槽 |
| 5001 | `Slot_State_Frame` | int | 4096 | 入态后驻留帧计数 |
| 5002 | `Slot_Machine` | int | 4096 | 模板序号 + 1；`0` = 无 |
| 5003 | `Used_Count` | int | 1 | 活跃槽数（免全表扫） |

- 槽号 `1..4096`，`0` = 无效哨兵；空号现扫最小空槽（同 Entity 先例 · 不维护空闲清单）

## 三、状态迁移语义

**每帧 Tick**（一个 Dogs Unit · modal 栈非空即整类跳过）——对每个活跃槽（槽号升序）：

1. `Slot_State_Frame` 加 1
2. 槽内模板序号越界 / 状态号不在本模板 → 出声并跳过该槽（运行态不一致）
3. 当前状态的 `Duration_Frames` 非 0 且 `Timeout_State` 非 0 且驻留帧 ≥ `Duration_Frames` → 迁 `Timeout_State`，驻留帧归 0

**事件输入** `Send_Event(slot, event_key)`（调用方在自己 Tick 内同步调用）：

1. 槽空 → 拒，出声
2. 查表：先 `(当前态, event_key)` 精确；未命中再 `(0, event_key)` 通配
3. 命中 → `Slot_State = To_State`，驻留帧归 0
4. 未命中 → 静默返回 `Event_No_Match`，状态不动（默认行为不发声）

- 入态当帧驻留帧 = 0；`Duration_Frames = N` ⇒ 入态后第 N 次 FSM Tick 超时
- 一次 `Send_Event` 至多迁一次（不做级联）

## 四、契约面

| 类型 | 职责 |
|:--|:--|
| `KST_Fsm_Service` | Unit 壳（`I_Dogs_Unit`，键 `state.machine`）+ 对外全部方法 |
| `KST_Fsm_Machine` | 机器模板：`Machine_Key` / `Init_State` / `State_Defs` / `Edge_Defs` |
| `KST_Fsm_State_Def` | 状态定义（`readonly struct`） |
| `KST_Fsm_Edge_Def` | 转移定义（`readonly struct`） |
| `KST_Fsm_Blocks` | 块 ID 与槽容量常量 |
| `KST_Fsm_Block_Spec` | 块规格（装配层照它建块） |
| `KST_Fsm_Create_Result` | `Create_OK` / `Create_Slot_Full` / `Create_Key_Not_Found` |
| `KST_Fsm_Destroy_Result` | `Destroy_OK` / `Destroy_Not_Found` |
| `KST_Fsm_Event_Result` | `Event_Accepted` / `Event_No_Match` / `Event_Slot_Empty` |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()` · `Bind_Data(I_Data_Space)` · `Bind_Core(I_Core)` · 构造 `KST_Fsm_Service(KST_Fsm_Machine[] machines)` |
| 建 / 销 | `Create_Fsm(string machine_key, out int slot)` → `KST_Fsm_Create_Result` · `Destroy_Fsm(int slot)` → `KST_Fsm_Destroy_Result` |
| 事件 | `Send_Event(int slot, string event_key)` → `KST_Fsm_Event_Result` |
| 查询 | `Get_State(int slot)` → int · `Get_State_Frame(int slot)` → int · `Has_Fsm(int slot)` → bool · `Get_Fsm_Count()` → int |

## 五、与内核 / 其它模块的关系

- 分类：**Dogs**（世界系统）
- 身份：一个 `I_Dogs_Unit` 实例（类型键 `state.machine`）
- 状态：全部演进状态住块；类字段只放模板表与注入依赖
- View：`Get_View()` 返回空串 · 指令：`Get_Command_Codes` 空
- 与 3D 判定：无直接依赖——角色本体把判定结果转成事件 Key 喂 FSM（跨模块接线走装配层）
- 与事件派发（KEV）：无直接耦合——FSM 只改状态，不做效果

## 六、待定

| # | 事项 |
|:--:|:--|
| 1 | 静态表的外部格式（编辑器接入时定） |
| 2 | 状态迁移记录 / 输出是否要给（第一期不做） |
