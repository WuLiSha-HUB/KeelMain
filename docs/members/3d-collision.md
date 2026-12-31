# 3d-collision.md — 3D 判定（系统模块）

> 类型：系统模块（`Keel_Main` 单程序集 · `Systems/Collision3D/` · 类前缀 `K3D_`）
> 定位：3D 判定框架——球基元 · 胶囊关系 · 组 × 组 碰撞判定 · 事件槽位。
> 版本：随 `Keel_Main` 同版本演进
> 状态：已落（K141 · 2026-12-23）· 命名经命名闸门确认（K139 · 2026-12-23）· 设计正文 → `ccbp:Project/Keel/design-3d.md` §五

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 纯几何判定：球 / 胶囊 / 组的形状集与窄相位查询 | 通用物理引擎（无刚体求解 / 无旋转；只做胶囊动量） |
| 动量驱动移动：矢量积分 + 静止力域门槛（K173）· 位置积分 · 坡面重力 | — |
| 组 × 组 碰撞：窄相位 + 事件槽位触发 | 游戏规则（弹反 / 伤害 / 架势 → 游戏本体） |
| 费米胶囊 × 费米胶囊不可重叠解算 · 费米胶囊 × 不可通行子格墙截断（K166） | 地形 / 高度判定（墙无限高 · 2D 通行等级） |
| 槽位触发的同步请求出口（`K3D_Slot_Sink`） | 事件派发本身（KEV · K142） |

**第一期不做：** 宽相位（全对 O(N²) · 上界筛已定，见 §八）· 世界变换旋转（仅平移）· 阵营过滤（camp 只记录）。

**2026-12-25 定案（批1–批4 已落）：** 上界筛 · 台账清除接口 · 接触点 / 方向 · `KEV_Event` 通用载荷（K156 / K157）· 速度块 4014–4016 与 `Mass`（K158）· 体积碰撞响应（位置修正 + 动量交换 · 1 轮 · K160）→ 本文件 §五 / §八 · `ccbp:Project/Keel/design-3d.md` §十。

**2026-12-28 定案（已落 · K155）：** 动量驱动移动——合力模型（速度变化 = 输入 / 行走阻力 / 坡面重力 / 碰撞冲量合力）· 恒定功率定速（`V_T = P/(μ·m)`）· 行走阻力仅触地 · 地面高度 `Get_Ground_Z` + 顶点坡度场 · 积分在胶囊体服务内 → 本文件 §五 / §八 · `ccbp:Project/Keel/design-3d.md` §十 10.6 / 10.7。**（K164 以能量池 + 静止力域门槛取代合力模型与恒定功率定速；K169 删巡航限速 / 制动窗 / `a_lim` / `Brake_Gain`；K173 运动分支改矢量步——能量池降为派生读数）**

**2026-12-31 定案（已落 · K166）：** 胶囊两类（费米 = `Volume_Collide` 不可重叠 · 玻色 = 可重叠且承担一切对外事件）· 费米 × 费米每帧解算不入台账 · 事件对走事件台账 64 · 费米胶囊 × 墙 = 无限大物体（`Resolve_Move` 截断 + 被挡轴速度清零 · 通行能力读组类型 `Pass_Level` · K174 改）→ `ccbp:Project/Keel/design-3d.md` §十 10.2 / 10.3 / 10.5b。

**2026-12-31 定案（已落 · K171）：** 费米胶囊恢复系数 e = `K3D_Move_Constants.Fermi_Restitution`（200 千分位 = 20% 反弹 · 碰后相对法向分离速度 = e × 碰前接近速度 · 只法向）· 墙侧 e = 0（被挡轴清零 · 另一轴原样保留 = 贴墙矢量拆分 · 法线 = 被挡轴 · 纯正交网格）→ `ccbp:Project/Keel/design-3d.md` §十 10.5a / 10.5b。

## 二、模型

```
包（K3D_Pack）＝ 包键 + 组类型集合（装配期注入 · 不进快照）
  └ 组类型（K3D_Group_Type）：组键 · kind · 体积碰撞 · 碰撞即毁 · 帧数 · 循环 · 活跃帧区间
      · 球半径表 + 每帧局部坐标（绝对坐标 · 不存增量）· 胶囊关系表（球号对 · 同径）
      └ 组实体（槽位 1..4096 · 数据区块）：归属实体 · 阵营 · 世界原点 · 帧游标 · 三槽位 Key
```

- 基础单位 = 球（半径 + 每帧局部坐标 · `long` 千分位定点）
- 胶囊 = 两同径球 + 关系（几何派生：半径 R 的球沿 A→B 扫掠体；轴向每帧由两端点算，不存方位角）
- 组 = 判定互动单位（机制只判 组 × 组）
- 结算粒度：**事件对**（玻色参与）一次存在期只结算一次（事件台账 · 上限 64 对）；**费米对**（双方 `Volume_Collide`）每帧解算、不入台账、不发事件；大型 Boss 吃多判 = 多组
- 落盘：烘焙包格式（`Kind:Collision_Pack` · 文本头 + 二进制体）→ `ccbp:Project/Keel/design-3d.md` §五 5.7（K146 定案）；读取器 `K3D_Pack_Reader`（静态 · 已落 · 2026-12-24）

## 三、契约面

| 类型 | 职责 |
|:--|:--|
| `K3D_Group_Unit` | Unit 壳（`I_Dogs_Unit`，键 `collision.group`）+ 组槽位池与对外方法 |
| `K3D_Group_Type` | 组类型静态定义（形状集 + 逐帧轨迹 + 生命周期参数 + `Mass` · `Bound_Radius` 派生） |
| `K3D_Capsule_Def` | 胶囊关系（`Ball_A` / `Ball_B` · readonly struct） |
| `K3D_Pack` | 包——包键 + 组类型集合（装配期注入 · 不进快照） |
| `K3D_Pack_Reader` | 烘焙包读取器（`static Read(byte[] data, out K3D_Pack? pack, out string error)` → `K3D_Pack_Read_Result` · 格式解析唯一实现） |
| `K3D_Pack_Read_Result` | 读取结果（`Read_OK` / `Read_Fail_Protocol` / `Read_Fail_Kind` / `Read_Fail_Header` / `Read_Fail_Groups` / `Read_Fail_Group_Key` / `Read_Fail_Length` / `Read_Fail_Value` / `Read_Fail_Semantic`） |
| `K3D_Slot_Kind` | 槽位枚举（`Born` / `Dead` / `Hit`） |
| `K3D_Slot_Request` | 槽位触发请求（`Slot` / `Group_Slot` / `Other_Slot` / `Key` + `Contact_X/Y/Z` / `Dir_X/Y/Z` · readonly struct · **模块内部结构，不外传**） |
| `K3D_Slot_Sink` | 槽位接收方接口（`On_Slot(KEV_Event)` · 装配层注入 · 载荷是通用事件 `KEV_Event`） |
| `K3D_Query` | 窄相位纯几何查询（`Overlaps_Ball_Ball` / `Overlaps_Ball_Capsule` / `Overlaps_Capsule_Capsule` + 带最近点对的带 out 重载） |
| `K3D_Point` / `K3D_Ball` / `K3D_Capsule` | 几何值类型（千分位定点） |
| `K3D_Blocks` | 块 ID 与容量常量（4000–4016 · 4020–4026 · 槽 4096 / 事件组对 64 / 费米接触预算 64 / 注入缓冲 256） |
| `K3D_Math` | 定点数学——唯一查表件 `Isqrt(long)`（常量表 1024 + 定点线性插值 · 无三角函数） |
| `K3D_Move_Constants` | 移动内核常量——`Gravity`（1000000 千分位/秒² = 10 格/秒²）· `Ground_Touch_Tolerance`（5000 千分位 = 5 世界单位）· `Static_Mu_Ratio`（1500 · 最大静摩擦 = 动摩擦 × 1.5） |
| `K3D_Block_Spec` | 块规格（`Is_Long` / `Is_String` 三类型：int / long / string） |
| `K3D_Create_Result` | `Create_OK` / `Create_Slot_Full` / `Create_Pack_Not_Found` / `Create_Group_Not_Found` |
| `K3D_Destroy_Result` | `Destroy_OK` / `Destroy_Not_Found` |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()` · 构造 `K3D_Group_Unit(K3D_Pack[])` · `Bind_Data(I_Data_Space)` · `Bind_Core(I_Core)` · `Bind_Sink(K3D_Slot_Sink)` |
| 建 / 销 | `Create_Group(pack_key, group_key, camp, owner, key_born, key_dead, key_hit, out slot)` → `K3D_Create_Result` · `Destroy_Group(slot)` → `K3D_Destroy_Result` |
| 世界原点 | `Set_Group_Origin(slot, x, y, z)` → bool |
| 移动方向 | `Set_Group_Move_Dir(slot, dir_x, dir_y)` → bool（写方向块 · 单位方向矢量 · 模 1000 · `(0, 0)` = 无输入） |
| 查询 | `Has_Group(slot)` → bool · `Get_Group_Count()` → int · `Get_Group_Frame(slot)` → int · `Get_Group_Origin(slot)` → `K3D_Point` · `Clear_Pair_Records(slot)` → int（清该槽台账条目 · 对称） |
| 地图 | `Bind_Map(I_Map map)`——地面高度 / 坡度来源（贴地判定 · 坡面重力 · 行走阻力）· 同建 `KSM_Map_Data` 供墙截断（`Resolve_Move`） |
| 注入 | `Append_Inject(slot, jx, jy, jz)` → bool——追加一条注入动量到缓冲块（满 256 → 拒 + 出声）；入口只由 `KE_Entity_Service.Inject_Momentum` 调（K174） |

> **K174：K3D 不再依赖 Entity**——`Bind_Entity_Source(KE_Entity_Source)` 退役（该绑定从未被调用）；通行能力改读组类型属性 `K3D_Group_Type.Pass_Level`（枚举 `Pass_Level` · 缺省 `Pass_Free`）。依赖方向：Entity 持 `K3D_Group_Unit` 引用，反向零引用。

**动量参数增补（2026-12-28 · K155 · K164 改名 · K169 删 `Brake_Gain` · K170 删 `Stop_Speed`）：** `K3D_Group_Type` 新增可选构造参数（缺省 0）——`Power` · `Max_Force`（最大出力 · `a_max = Max_Force × 1000 / Mass` · K164 由 `Accel_Max` 改名）· `Friction_Mu` · `Turn_Speed` · `Tilt_Ratio`；`KE_Entity_Template` 新增 `Height`（两球心距）。

**形态规范校验（构造期拒装）：** `Ball_Count ≤ 2` · `Capsules.Length ≤ 1` · 双球须同径且直立（两球心 XY 一致、仅 Z 不同）——单球 / 双球单胶囊两种动量形态；多球 / 多胶囊拒装。`Mass > 0` 且活跃的槽进入动量推进（`Advance_Motion`）。

**模板派生（K155 · 2026-12-28）：** `K3D_Group_Type.Build_Entity_Type(group_key, KE_Entity_Template template, mass, power…, tilt_ratio = 500)`——模板两参 `Radius` / `Height` → 双球单胶囊直立形态（下球心 (0,0,R) · 上球心 (0,0,R+H) · 胶囊 (0,1) · 组原点 = 下球底点 · `Bound_Radius = H + 2R`）。

**倾斜（K155 · 2026-12-28）：** 贴地 ∧ `Mass > 0` ∧ `Tilt_Ratio > 0` ∧ 双球 → `Get_World_Ball` 走 `Get_Tilted_Ball`（支点 = 下球底点 · `axis = normalize((1000−r)·ẑ + r·N̂)` · 下球心 = 底点 + R·axis · 上球心 = 下球心 + axis·H）；`Get_World_Capsule` / `Overlaps_Group_Pair` 经 `Get_World_Ball` 同源；`Tilt_Ratio` 缺省 500。

## 四、数据面

**住数据区块（随整区打包、进快照）：** 段 `4000–4099`，本批占用 `4000–4016` · `4020–4026`（`4017–4019` 退役）；登记表 → `docs/data-blocks.md`。

| ID | 名字 | 类型 | 长度 | 含义 |
|:--:|:--|:--|:--:|:--|
| 4000 | `Slot_Flags` | int | 4096 | bit0 = 活跃 |
| 4001 | `Slot_Pack` | int | 4096 | 包序号（下标 + 1） |
| 4002 | `Slot_Type` | int | 4096 | 组类型序号（包内下标 + 1） |
| 4003 | `Slot_Frame` | int | 4096 | 当前帧游标（0 起） |
| 4004 | `Slot_Camp` | int | 4096 | 阵营（运行时隶属，不参与过滤） |
| 4005 | `Slot_Owner` | int | 4096 | 归属实体 `Entity_ID`（`0` = 无） |
| 4006 | `Slot_Origin` | long | 12288（4096 × 3） | 世界原点（X / Y / Z 千分位定点） |
| 4007 | `Slot_Key_Born` | string | 4096 | 生成时槽位 Key |
| 4008 | `Slot_Key_Dead` | string | 4096 | 销毁时槽位 Key |
| 4009 | `Slot_Key_Hit` | string | 4096 | 碰撞时槽位 Key |
| 4010 | `Used_Count` | int | 1 | 活跃槽数（免全表扫） |
| 4011 | `Pair_A` | int | 64 | 已结算组对台账甲槽号 |
| 4012 | `Pair_B` | int | 64 | 已结算组对台账乙槽号 |
| 4013 | `Pair_Count` | int | 1 | 已结算组对台账计数 |
| 4014 | `Velocity_X` | long | 4096 | 组槽位速度 X（千分位定点 · 创建 / 清槽归零） |
| 4015 | `Velocity_Y` | long | 4096 | 组槽位速度 Y |
| 4016 | `Velocity_Z` | long | 4096 | 组槽位速度 Z |
| 4017–4019 | （退役） | — | — | 原 `Slot_Path_Points` / `Slot_Path_Count` / `Slot_Path_End_Flag`（K165 · K170 退役，ID 不重用） |
| 4020 | `Slot_Move_Dir_X` | int | 4096 | 单位方向矢量 X（千分位定点 · 模 1000 · 创建 / 清槽归零） |
| 4021 | `Slot_Move_Dir_Y` | int | 4096 | 单位方向矢量 Y（千分位定点 · 模 1000） |
| 4022 | `Inject_Slot` | int | 256 | 注入缓冲：目标胶囊槽号（K174） |
| 4023 | `Inject_J_X` | long | 256 | 注入缓冲：动量矢量 X（千分位定点 · K174） |
| 4024 | `Inject_J_Y` | long | 256 | 注入缓冲：动量矢量 Y（K174） |
| 4025 | `Inject_J_Z` | long | 256 | 注入缓冲：动量矢量 Z（K174） |
| 4026 | `Inject_Count` | int | 1 | 注入缓冲计数（落盘后清零 · K174） |

- 槽号 `1..4096`，`0` = 空哨兵；取号现扫最小空号（空闲集合不落盘 · 同 Entity / KST 先例）
- 已结算组对台账：槽销毁时压缩剔除涉及该槽的条目（保序）；满 64 对再现新对 → 出声并拒结算
- **住系统字段（静态，不进快照）：** 包表 `K3D_Pack[]`（装配期注入、只读）

**装配期校验（抛异常拒装）：** 包表 null / 包键重复 / 组键包内重复 / 帧数 < 1 / 活跃区间越界或倒置 / 球数 < 1 / 球半径 < 0 / 局部位置长度 ≠ 帧数 × 球数 × 3 / 胶囊球号越界 / 胶囊两球不同径。

## 五、行为规格

- **创建** → 查包键 / 组键（未登记拒并出声）→ 取最小空槽（满 → `Create_Slot_Full` 出声）→ 写槽 → 同步触发生成时槽位
- **销毁** → 同步触发销毁时槽位（Key 先取）→ 清槽（含三 Key）→ 组对台账压缩剔除该槽条目 → 活跃数减一
- **每帧 Tick（槽号升序 · 硬确定性 · 费米 / 玻色分机制 · 2026-12-31 定案）：**
  0. **位移 + 能量解算**（K155 / K164 / K166）——全部活跃槽（`Mass > 0`）按当前速度做位置积分（写回 `Slot_Origin`）：水平位移过 `KSM_Grid_Query.Resolve_Move` 截断（墙 = 无限大物体 · 半径 `Ball_Radii[0]` · 通行能力经 `KE_Entity_Source.Get_Pass_Level(owner)` 现取，未绑 / 无归属 / 查空 → `walk`）→ **被挡轴速度分量清零 · 另一轴原样保留**（贴墙矢量拆分 · K171）；贴地态在落点取地面高度 / 坡度 → z 锁到地面（`底 = gz`）；离地态按落底判据（底 ≤ gz + 容差）转贴地
  1. **速度变化（静止门槛 / 矢量步 · K173）**——贴地分两支：`speed == 0` → 静止分支（力域门槛：`F_tot = Max_Force·û + Mass·a_t` 与 `F_s = μ_s·Mass·g_n/1000` 比，超了才给瞬时初速 `dv = (|F_tot| − F_s)×16/Mass` 沿 `F_tot` 方向）；`speed > 0` → 矢量步（`a = a_in + a_t − f_mag·v/|v|` → `v' = v + a×16/1000`，模与方向同源；`speed' = Isqrt(|v'|²)` → `< Min_Move_Speed` → v = 0（回静止分支）· `> Max_Move_Speed` → 等比缩到上限；`a == 0` → 速度矢量原样保留）。离地只加重力。写回速度块（下一帧生效）
     · **方向输入 a_in（K170 / K173）**——读方向块（单位方向矢量 · 模 1000）：`a_in` 模 = `min(a_max, Power × 1000 / (Mass × |v|))`（`a_max = Max_Force × 1000 / Mass`）· 方向 = 方向块；`(0, 0)` = 无输入 → `a_in = 0`；无驱动类型（`Power` / `Max_Force` ≤ 0）不给输入；不二次归一（模 1000 由外部宿主保证）。朝向（`Slot_Heading`）本轮预留，不消费
  2. **费米 × 费米接触（每帧 · 不入台账 · 不发事件）**——槽号升序双循环 (i < j)：活跃 → 帧区间 → 双方 `Volume_Collide` → **上界筛** → 窄相位 → 进费米接触预算（`Fermi_Pair_Capacity` 64 · 满拒 + 出声）→ `Fix_Position`（质量反比分摊穿透深度 · `Mass = 0` 不可推 · 修正位移同样过墙截断）+ `Exchange_Momentum`（恢复系数 e = `Fermi_Restitution` = 200 · 只法向 · K171）· 1 轮 · 按收集序
  3. **玻色事件对收集**——槽号升序双循环 (i < j)：活跃 → 帧区间 → 至少一方玻色 → 事件台账 gate（已结算跳过）→ **上界筛** → 窄相位 → 记事件台账 + 进 64 事件对预算（`Pair_Capacity` · 满拒 + 出声）· 留存几何（穿透深度 / 单位法线 / 接触点 / 方向）
  4. **统一发碰撞时槽位**——事件顺序 = 槽号升序 + 槽内 Key `Ordinal` 升序；方向与法线取收集时定值（对侧取反 · 法线为单位法线 · 退化 `(0, 0, 1000)`）
  5. **注入动量落盘（K174）**——缓冲块逐条（`Inject_Slot` / `Inject_J_*` · 容量 256）→ 空槽 / `Mass ≤ 0` 跳过 → `Δv = J × 1000 / Mass` → 写速度块（同槽多条按追加序累加）→ 夹 `Max_Move_Speed` → 计数清零。直接速度修正：不走静止门槛 / 摩擦 / 方向试探
  6. **碰撞即毁处置**——事件之后逐接触对销毁 `Collide_Destroy` 一方（含销毁时槽位 · 已销毁跳过）
  7. **帧推进**——`Slot_Frame` + 1；达帧数：循环 → 回 0；一次性 → 销毁
- **费米胶囊不发事件**——创建期带 Hit Key 一律出声并忽略（费米胶囊只承担物理；一切对外事件由玻色胶囊承担）
- **槽位触发**：Key 空 = 不响应；非空且接收方未绑定 → 出声（不静默丢弃）；否则转成 `KEV_Event` 同步回调 `K3D_Slot_Sink.On_Slot`——归属实体自 `Slot_Owner` 现取（`0` = 无归属）· 碰撞时槽位带接触点（中点）· 方向（带事件方 → 被命中方 · 未归一化）· 单位法线（同向 · 退化 `(0, 0, 1000)`）· Born / Dead 几何全零
- **窄相位**：定点整数 · Int128 中间量 · 截断向零 · 不开方 · 零浮点（相切算相交）
- **查询语义**：未命中一律返 `0` / 空 / 零坐标且不出声

### 5.1 画面帧片段（`Get_View()`）

`#collision.group` 段——组号升序，重复键行（每行一条）：

| 键 | 值形态 |
|:--|:--|
| `组数` | 活跃组数（全集自证） |
| `组` | `槽号\|组键\|类别\|当前帧\|球数\|胶囊数` |
| `球` | `组槽号\|球号\|世界X\|世界Y\|世界Z\|半径`（世界坐标 = 局部 + 组世界原点） |
| `胶囊` | `组槽号\|球号A\|球号B` |

空集仍输出段头 + `组数:0`。行键重复——单键覆盖式解析器只取末行，绘制消费方按行式解析。

## 六、与内核 / 其它模块的关系

- 分类：**Dogs**——一个 `I_Dogs_Unit` 实例（键 `collision.group`）；状态全住块，类字段只放包表与注入依赖
- View：`Get_View()` 每帧输出全部活跃组的世界几何（`#collision.group` 段）· `Get_Unit_Info()` 空串 · 指令：`Get_Command_Codes` 空
- 事件派发（KEV · K142）：实现 `K3D_Slot_Sink`，装配层经 `Bind_Sink` 注入；跨模块连接走装配层
- 内核零改动（`Tree/` 无新增）· 装配层按 `Get_Block_Spec()` 开辟块

## 七、待定

| # | 事项 |
|:--:|:--|
| 1 | ~~带参执行的参数结构~~ → 已定（K141）：`K3D_Slot_Request` 四字段（`Slot` / `Group_Slot` / `Other_Slot` / `Key`）；Key → 方法分派表归事件派发（K142） |
| 2 | 宽相位是否上——第一期全对（O(N²)）；上宽相位时另定（不影响契约面） |
| 3 | 世界变换旋转（姿态）——第一期仅平移；后续加旋转需定点三角函数查表（`design-3d.md` §三） |
| 4 | ~~体积碰撞响应（位置修正 / 动量传递）——第一期只留 `Volume_Collide` 字段~~ → 已定并已落（2026-12-25 §10.5 · 2026-12-28 §10.6 · K160 · 2026-12-29） |
| 5 | ~~烘焙包读取器 `K3D_Pack_Reader` 落码~~ → 已落（2026-12-24）→ `ccbp:Project/Keel/design-3d.md` §五 5.7 |

---

## 八、全局判定面定案（2026-12-25 · 批1–批4 全落）

> 正文 → `ccbp:Project/Keel/design-3d.md` §十。本节只列契约面增补。
> 已落：`Bound_Radius` · `Clear_Pair_Records` · 上界筛 · 接触点 / 方向 · `KEV_Event`（K156 / K157）· `Mass` · `Velocity_X/Y/Z`（4014–4016）（K158）· 位置修正 + 动量交换（K160 · 2026-12-29 · 公式 → `design-3d.md` §十 10.5）。

**类型增补（`K3D_Group_Type` 属性）**

| 属性 | 类型 | 语义 |
|:--|:--|:--|
| `Bound_Radius` | `long` · 派生 | 全帧上界半径 = `max over (帧, 球) of (局部位置模长 + 球半径)`——构造时算 · 不进块 |
| `Volume_Collide` | `bool`（现字段沿用） | 不可重叠标志——双方皆 true 才进位置修正 + 动量交换 · 2026-12-25 莎裁沿用旧名（`Overlap_Block` 不用） |
| `Mass` | `long` 定点 | 质量（`0` = 不可推动） |

**块增补**

| ID | 名字 | 类型 | 长度 | 含义 |
|:--:|:--|:--|:--:|:--|
| 4014 | `Velocity_X` | long | 4096 | 速度 X（千分位定点） |
| 4015 | `Velocity_Y` | long | 4096 | 速度 Y |
| 4016 | `Velocity_Z` | long | 4096 | 速度 Z |

**方法增补**

| 方法 | 语义 |
|:--|:--|
| `Clear_Pair_Records(int slot)` → `int` | 清该槽涉及的全部已结算组对条目（对称：对方一并清）· 返回清除条数 · 只此一个清除接口 |

**签名变更**

| 项 | 原 | 新 |
|:--|:--|:--|
| `KEV_Effect_Delegate` | `(K3D_Slot_Request request)` | `(KEV_Event e)` |
| `K3D_Slot_Sink.On_Slot` | `(K3D_Slot_Request request)` | `(KEV_Event e)` |
| `K3D_Slot_Request` | 四字段 | 加接触点 / 方向 / 归属 entity——**模块内部结构，不外传** |

**新结构 `KEV_Event`（事件派发模块 · 全局通用）**

| 字段 | 类型 | 说明 |
|:--|:--|:--|
| `Key` | `string` | 槽位 Key |
| `Source_Entity` | `int` | 归属实体（`0` = 无归属） |
| `Target_Entity` | `int` | 对方归属实体（`0` = 无归属） |
| `Contact_X` / `Contact_Y` / `Contact_Z` | `long` | 接触点（两形状最近点对中点 · Born / Dead 槽位全零） |
| `Dir_X` / `Dir_Y` / `Dir_Z` | `long` | 方向 `c2 − c1`（带事件方 → 被命中方）· **未归一化** |

**筛序（Tick 内）**

```
① 活跃 → ② 帧区间 → ③ 台账 → ④ 上界筛 → ⑤ 窄相位 → ⑥ 记台账 + Hit 槽位 + Collide_Destroy
```

**帧内序**（2026-12-28）：全部胶囊 位移 + 贴地 → 速度变化（合力）→ 接触对 → 位置修正（1 轮）→ 统一发事件 · 事件顺序 = 槽号升序 + 槽内字符 Ordinal 升序 · 速度改动下一帧生效（一帧延迟）。
