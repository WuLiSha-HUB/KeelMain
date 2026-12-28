# event-dispatch.md — 事件派发（系统模块）

> 类型：系统模块（`Keel_Main` 单程序集 · `Systems/EventDispatch/` · 类前缀 `KEV_`）
> 定位：独立通用系统（一个 Dogs Unit）——接收槽位事件请求 → 按 Key 寻路 → 带参执行预制效果。
> 边界：不做事件的生产者（槽位归 3D 判定）· 不做游戏规则本体（伤害 / 架势 → 游戏本体）· 不响应指令。
> 版本：随 `Keel_Main` 同版本演进
> 状态：已落（K142 · 2026-12-23）· 命名经命名闸门确认（K139 · 2026-12-23）· 事件载荷通用化 `KEV_Event` 已落（K157 · 2026-12-25）

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 事件请求的统一入口（一个 Unit） | 事件的生产者（槽位归 3D 判定） |
| 内部事件效果预制（Key → 方法）· 寻路 · 带参执行 | 游戏规则本体（伤害 / 架势等 → 游戏本体） |

- 效果方法清单由装配层注入（`KEV_Key_Table`）——函数库的 Key 与命名权归游戏项目
- 无「注册到某处」的运行期入口、无重复 Key（装配期查重拒装）
- 无「类别 × 类别」矩阵

## 二、模型

```
槽位触发（K3D 组实体 Tick 内同步）
  → K3D_Slot_Request（胶囊模块内部结构：槽位 · 组槽号 · 归属实体 · 接触点 · 方向）
  → KEV_Event { Key · Source_Entity · Target_Entity · Contact_X/Y/Z · Dir_X/Y/Z }（全局通用载荷）
  → KEV_Dispatch_Unit.On_Slot（实现 K3D_Slot_Sink · 装配层 Bind_Sink 注入）
  → KEV_Key_Table 查表（StringComparison.Ordinal）
  → 命中：带参执行效果方法（KEV_Effect_Delegate）
  → 未注册 Key：出声（I_Core.Log · Warn），不静默丢弃
```

### 2.1 静态表（不进快照）

| 结构 | 字段 | 说明 |
|:--|:--|:--|
| `KEV_Key_Entry` | `Key` (string) · `Effect` (`KEV_Effect_Delegate`) | 一条 Key → 效果方法 |
| `KEV_Key_Table` | 内部 `Dictionary<string, KEV_Effect_Delegate>` | 装配期构造 · 运行期只读 |

- Key 是 `string`，比较一律 `StringComparison.Ordinal`
- 装配期校验（抛异常拒装）：条目集为 null · 条目 Key 为空 · 效果为 null · 重复 Key
- 表住系统字段、装配期注入、不进快照（静态层）

### 2.2 运行态

**无数据块**（无演进状态，块段 `6000–6099` 留白）· 无指令 · Tick 空转。

## 三、派发语义

- **`On_Slot(KEV_Event e)`**（3D 判定组 Tick 内同步回调）：
  1. `e.Key` 查表 → 命中 → 同步调用效果方法（入参 = 同一 `KEV_Event`）
  2. 未命中 → `Log_Write(Warn)` 出声：「事件 Key 未注册 ｜ key=… ｜ source=… ｜ target=…」，不执行
- 效果方法只写数据区 / 置标志位；世界结构变更（创建 / 销毁 / 换态）归 Unit 的 Tick
- Tick 空转（同步回调模式，无自有帧内工作）

## 四、契约面

| 类型 | 职责 |
|:--|:--|
| `KEV_Dispatch_Unit` | 事件派发单元（`I_Dogs_Unit` + `K3D_Slot_Sink` · 键 `event.dispatch`） |
| `KEV_Key_Table` | Key 寻路表——Key → 效果方法（装配期构造） |
| `KEV_Key_Entry` | 表条目（`readonly struct`） |
| `KEV_Event` | 通用事件载荷（`readonly struct`）——`Key` · `Source_Entity` · `Target_Entity` · `Contact_X/Y/Z` · `Dir_X/Y/Z`（K157 已落） |
| `KEV_Effect_Delegate` | 效果方法签名（入参 `KEV_Event`） |
| ~~`KEV_Event_Request`~~ | 保留名已核销——2026-12-25 成形的 `KEV_Event` 即该载体 |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | 构造 `KEV_Dispatch_Unit(KEV_Key_Table table)` · `Bind_Core(I_Core)` · 构造 `KEV_Key_Table(KEV_Key_Entry[] entries)` · 构造 `KEV_Key_Entry(string key, KEV_Effect_Delegate effect)` |
| 查表 | `Get_Effect(string key)` → `KEV_Effect_Delegate?` · `Get_Key_Count()` → int |
| 事件入口 | `On_Slot(KEV_Event e)`（`K3D_Slot_Sink` 实现） |
| 身份 | `Unit_Key` / `Unit_Name` / `Unit_ID` / `Type_ID` · `Init_ID(int, int)` |
| 指令 / 输出 | `Get_Command_Codes()` 空 · `Get_Command_Delegate(int)` null · `Get_Unit_Info()` 空串 · `Get_View()` 空串 |

## 五、与内核 / 其它模块的关系

- 分类：**Dogs**（世界系统）
- 身份：一个 `I_Dogs_Unit` 实例（类型键 `event.dispatch`）
- 与 3D 判定：实现 `K3D_Slot_Sink`，装配层经 `K3D_Group_Unit.Bind_Sink(dispatch)` 注入——跨模块连接走装配层
- 与状态机：无直接耦合——FSM 只改状态，不做效果
- 内核零改动（`Tree/` 无新增）· 无数据块

## 六、函数库约定（创作约定 · 2026-12-23 裁）

事件效果方法（`KEV_Effect_Delegate`）是**游戏侧 / 装配侧提供的函数库**——Key 与命名权归游戏项目，Keel 只按 Key 寻路。

| # | 约定 |
|:--:|:--|
| 1 | 效果方法只引用约定范围内的 Keel 接口，数据读取与输出只走约定通道 |
| 2 | 效果方法只写数据区 / 置标志位；世界结构变更（创建 / 销毁 / 换态）归 Unit 的 Tick |
| 3 | Key 全库唯一（装配期查重拒装）· 比较走 `StringComparison.Ordinal` |

## 七、待定

| # | 事项 |
|:--:|:--|
| 1 | `KEV_Event_Request` 参数载体泛化（Key + 参数数组）——K142 之后 |
| 2 | 首批 Key 与效果清单（3D ACT 测试态侧） |
