# space-map.md — SpaceMap 通用系统成员

> 类型：系统模块（`Keel_Main` 单程序集内 `Systems/SpaceMap/`，类前缀 `KSM_`）
> 定位：空间地图系统——静态可通行网格的唯一持有者，对外提供通行等级、可站判定、移动解析与世界范围查询（寻路可达）。
> 边界：它不推进世界。不积分速度、不决定实体存亡、不写回宿主意图；只回答「能不能站、能移到哪、世界多大」。
> 版本：随 `Keel_Main` 同版本演进（单程序集无独立版本线）

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 静态网格持有者 + 寻路可达（动态占位归 3D 胶囊体） | 物理引擎（不做速度积分、不做连续碰撞响应） |
| 查询服务（可站判定 / 移动解析 / 通行等级） | 世界管理者（不创建、不销毁实体） |
| 装配期注入地图、常驻内存、随内核生命周期 | 地图数据的生产者（地图由游戏侧生成或加载后注入） |

**对标机制：** WC3 式「静态正交网格 + 单位圆形碰撞」二元结构——静态网格按格判定通行；动态实体占位已移交 3D 胶囊体（`K3D_Group_Unit`），本系统只留静态一侧。

## 二、契约面

| 类型 | 职责 |
|:--|:--|
| `KSM_SpaceMap` | Unit 壳（`I_Dogs_Unit`，键 `space.map`）+ 全部对外方法 |
| `KSM_Map_Data` | 地图数据集视图：格距 / 矩形尺寸 / 三层格点查询（碰撞 · 地形 · 顶点高度）——数据本体住 `I_Map`，本类只校验与转发 |
| `KSM_Point` | X-Y 平面 + Z 高度，三个 `long`（千分位定点） |
| `KSM_Grid_Query` | 纯算法：`Can_Stand` · `Resolve_Move` |
| `KSM_Path_Query` | 寻路查询（独立实例 · 自持预计算图与工作区 · 构造给 `KSM_Map_Data`）——已落（K161 · 2026-12-29）→ `design-3d.md` §十 10.8 |
| `KSM_Path_Size` | 半径档枚举（`Size_S` / `Size_M` / `Size_L` — 0.5 / 1.0 / 2.0 米上界） |
| `KSM_Path_Result` | 寻路结果枚举（`Path_OK` / `Path_Partial` / `Path_Fail_Start` / `Path_Fail_Goal` / `Path_Fail_Unreachable` / `Path_Fail_Budget` / `Path_Fail_Radius`） |
| `KSM_Path_Buffer` | 航点缓冲区（调用方持有 · 容量 3 点 · `Get_Count` / `Get_Point`） |
| `KSM_Path_Timing` | 分段计时读数（建图三段 + 查询五段 + 合计与扩展节点数 · 诊断量 · 不进块不进快照 · 单位微秒） |
| `KSM_Block_Spec` | 块规格类型（`Get_Block_Spec` 返回空数组） |
| `KSM_Move_Result` | 移动结果枚举 |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()`（空数组）· `Bind_Core(I_Core)` |
| 世界 | `Get_World_Extent_X()` · `Get_World_Extent_Y()` |
| 地面高度 | `Get_Ground_Z(x, y)` → long（千分位）——四顶点双线性插值 · **越界返回 0 并出声** · `Get_Ground_Slope(x, y, out slope_x, out slope_y)`（千分比 · 同一权重）· `Get_Vertex_Slope(vx, vy, out slope_x, out slope_y)`（格点坡度 · 千分比 · 越界写 0 · K162） |
| 静态查询 | `Get_Pass_Level(sx, sy)` · `Can_Stand(center, radius, pass_level)` |
| 移动 | `Resolve_Move(from, dx, dy, radius, pass_level, out, out)` → `KSM_Move_Result`——只返回结果，不写回 |
| 寻路 | `Find_Path(from, to, radius, pass_level, budget, buffer)` → `KSM_Path_Result`（`KSM_SpaceMap` 转发口 → `KSM_Path_Query` 实例 · 首次调用 lazy 建图）· `KSM_Path_Query.Find_Path(from, to, radius, allowed, budget, buffer)`（枚举入口）· `KSM_Path_Query.Get_Timing()` → `KSM_Path_Timing`（分段计时读数） |

**通行等级名（沿用地图枚举）：** `Pass_Free` · `Block_Walk` · `Block_Fly` · `Block_Exist`

| 实体通行能力 | 可站判据 |
|:--|:--|
| `walk`（步行） | 子格 = `Pass_Free` |
| `fly`（飞行） | 子格 ≤ `Block_Walk`（`Block_Fly` / `Block_Exist` 挡） |
| 未知值 | 按 `walk` 并出声 |

> 通行能力是**实体属性**（`entity-set` 模板参数 `pass_level` · `KE_Entity_Source.Get_Pass_Level(entity_id)` 读）——本系统只收 `pass_level` 入参，不持有它。

## 三、数据面

**无数据块**（块 2010–2013 退役 · `Get_Block_Spec()` 返回空数组）——实体占位已移交 3D 胶囊体（`Slot_Origin` 是位置真相源）。

**住系统字段（结构不是状态、不进快照）：** 地图数据本体住 `I_Map`（运行环境装载、进程级共享、`I_Session.Map` 暴露）；`KSM_Map_Data` 持该只读面并转发查询，不复制数组、不落块。三层满铺数据——通行等级图（子格 4×4）/ 地形编号 / 顶点高度 `(Size_X+1)×(Size_Y+1)`——格式 → `docs/map-file.md`。
判据：地图变了回放结果会不同吗？会（碰撞依赖它）——但它属**装配配置**，随文件走、随指纹校验，不进块、不进快照。

地形供寻路代价与外观着色；顶点高度**进判定**（2026-12-28 定案）——`Get_Ground_Z(x, y)` 地面采样 + 顶点坡度场（装载期预计算 `gx` / `gy` · 不进块不进快照 · `design-3d.md` §十 10.7）；`Can_Stand` / `Resolve_Move` 的平面判定不变（墙体走 2D 通行等级）。

## 四、行为规格

### 4.1 静态判定（`Can_Stand`）

- 圆与子格矩形（碰撞格 4×4，0.25 m）——取圆心到矩形的最近点，比较距离平方与半径平方
- 子格通行等级 × 实体通行能力（`pass_level` 入参）——见 §二 判据表
- **相切算碰撞**（`<=`），贴边不允许
- 越界即不可站（边界外按实心）
- 全程整数运算，不开方、不用浮点

### 4.2 移动解析（`Resolve_Move`）

- 轴向分离：先 X 后 Y，各轴取允许的最大分量
- **逐段推进检查全程**——步长取 `min(半径, 半子格)`，遇到第一个不可行点后在该段内二分细化
- 只判终点会放行「中途穿墙」的位移，故必须扫描
- 不写回任何状态：结果由调用方决定是否写回

### 4.3 通行等级

- `Get_Pass_Level(sx, sy)`——取子格通行等级；越界返回 `Block_Exist`

### 4.4 寻路（`Find_Path` · K161 · 2026-12-29）

- 入口 `KSM_SpaceMap.Find_Path(from, to, radius, pass_level, budget, buffer)` → `KSM_Path_Result`（转发到 `KSM_Path_Query` 实例 · 首次调用 lazy 建图）
- 半径定档：≤ 0.5 米 → S（节点 子格2×2）· ≤ 1.0 → M（大格）· ≤ 2.0 → L（大格2×2）· 超出 → `Path_Fail_Radius`
- 节点可通行位图：节点中心圆可站判据（clearance 快判 + 精确回落 · lazy · 每 通行能力 × 档 一张 · 6 张）
- HPA 两层 · 簇边长 16 节点 · 门户 = 簇界连续可通段的中点（跨簇一对端点）· 簇内 Dijkstra 预计算端点间距离
- 抽象图加权 A*（w = 2 · 8 向 · 禁切角 · 固定遍历序）· 预算 = 抽象图 A* 扩展节点上限（入参）
- 起点不可站 → `Path_Fail_Start` · 终点不可站 → 吸附最近可站节点（方环扫描上限 16 节点）
- 输出航点（不含起点 · 末点 = 终点）· 拉直判据 = 沿线段采样 `Point_Clear(p, 半径 + 余量)` 全程通过（余量分档：段长 ≤ 8 格 0.25 米 / > 8 格 1 格 · 采样步长 2·√(R² − r²) · 地图边界判据只认本体半径——越界判本体、不判余量）
- 快路径（K167 批 3）：L0 直给（直线可见 → 单航点）· clearance 距离场（子格级 chamfer · 按通行能力各一张 · 派生量）· 开放簇解析（全可走簇 → octile 距离 / 直线节点串）
- 航点上限 3（`KSM_Path_Buffer` 容量）· 截断或预算尽 → `Path_Partial`
- 无数据块 · 不进快照 · 不进 Tick
- 分段计时常驻（K167）：`Get_Timing()` → `KSM_Path_Timing`——建图三段（位图 / HPA / 合计）+ 查询五段（起点簇内 / 终点簇内 / 抽象 A* / 重构 / 拉直输出）+ 合计与扩展节点数 · 单位微秒 · 诊断量（不进块不进快照）· 每次 `Find_Path` 重置查询段 · 建图段取最近一次建图

## 五、与内核 / 实体服务的关系

| 面 | 做法 |
|:--|:--|
| 依赖 | 与内核同程序集——可调内核公开面；跨模块连接走装配层 |
| 身份 | 一个 `I_Dogs_Unit` 实例（键 `space.map`） |
| 状态 | 无演进状态（无数据块）；类字段只放地图只读面与内核入口 |
| View / 指令 | `Get_View()` 空串 · `Get_Command_Codes()` 空 · `Tick` 空转 |
| 与实体服务 | 不监听实体、不持有占位（`KE_Entity_Listener` 实现已退役）· 通行能力由调用方以 `pass_level` 入参给出 |

## 六、已知边界与后续

| 项 | 现状 |
|:--|:--|
| 层 / 高度 | 高度**进判定**（2026-12-28 定案）——`Get_Ground_Z(x, y)` 双线性采样 + 顶点坡度场（`gx` / `gy` 装载期预计算）· `Can_Stand` / `Resolve_Move` 的平面判定不变（墙体走 2D 通行等级）· 详见 `design-3d.md` §十 10.7 |
| 网格 A* 寻路 | **已落（2026-12-29 · K161）**——子格级 HPA 两层（簇 16 节点）· 三半径档 S 0.5 / M 1.0 / L 2.0 → 节点粒度 子格2×2 / 大格 / 大格2×2 · 节点中心可通行位图（`Can_Stand(节点中心, 档半径)`）· 通行能力 walk / fly × 档 = 6 张图（lazy）· 加权 A*（w = 2）· 航点输出（拉直 + margin 25000）· 详见 `ccbp:Project/Keel/design-3d.md` §十 10.8 |
| 胶囊 × 墙体截断 | 未落（K166）——`Resolve_Move` 运行期无消费方，墙体截断归胶囊侧 |
| 动态碰撞响应 | 移交 3D 胶囊体（本系统不再持有占位） |
