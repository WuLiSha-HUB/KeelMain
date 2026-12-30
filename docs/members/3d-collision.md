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
| 动量驱动移动（2026-12-28 定案）：速度合力积分 · 位置积分 · 坡面重力 | — |
| 组 × 组 碰撞：窄相位 + 事件槽位触发 | 游戏规则（弹反 / 伤害 / 架势 → 游戏本体） |
| 槽位触发的同步请求出口（`K3D_Slot_Sink`） | 事件派发本身（KEV · K142） |

**第一期不做：** 宽相位（全对 O(N²) · 上界筛已定，见 §八）· 世界变换旋转（仅平移）· 阵营过滤（camp 只记录）。

**2026-12-25 定案（批1–批4 已落）：** 上界筛 · 台账清除接口 · 接触点 / 方向 · `KEV_Event` 通用载荷（K156 / K157）· 速度块 4014–4016 与 `Mass`（K158）· 体积碰撞响应（位置修正 + 动量交换 · 1 轮 · K160）→ 本文件 §五 / §八 · `ccbp:Project/Keel/design-3d.md` §十。

**2026-12-28 定案（已落 · K155）：** 动量驱动移动——合力模型（速度变化 = 输入 / 行走阻力 / 坡面重力 / 碰撞冲量合力）· 恒定功率定速（`V_T = P/(μ·m)`）· 行走阻力仅触地 · 地面高度 `Get_Ground_Z` + 顶点坡度场 · 积分在胶囊体服务内 → 本文件 §五 / §八 · `ccbp:Project/Keel/design-3d.md` §十 10.6 / 10.7。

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
- 结算粒度：组 × 组 一次存在期只结算一次（已结算组对台账 · 上限 64 对）；碰撞时槽位双方各触发一次；大型 Boss 吃多判 = 多组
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
| `K3D_Blocks` | 块 ID 与容量常量（4000–4019 · 槽 4096 / 组对 64） |
| `K3D_Math` | 定点数学——唯一查表件 `Isqrt(long)`（常量表 1024 + 定点线性插值 · 无三角函数） |
| `K3D_Move_Constants` | 移动内核常量——`Gravity`（1000000 千分位/秒² = 10 格/秒²）· `Ground_Touch_Tolerance`（5000 千分位 = 5 世界单位）· `Path_Max_Points`（3 点 · 路径块每槽点数）· `Static_Mu_Ratio`（1500 · 最大静摩擦 = 动摩擦 × 1.5） |
| `K3D_Block_Spec` | 块规格（`Is_Long` / `Is_String` 三类型：int / long / string） |
| `K3D_Create_Result` | `Create_OK` / `Create_Slot_Full` / `Create_Pack_Not_Found` / `Create_Group_Not_Found` |
| `K3D_Destroy_Result` | `Destroy_OK` / `Destroy_Not_Found` |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()` · 构造 `K3D_Group_Unit(K3D_Pack[])` · `Bind_Data(I_Data_Space)` · `Bind_Core(I_Core)` · `Bind_Sink(K3D_Slot_Sink)` |
| 建 / 销 | `Create_Group(pack_key, group_key, camp, owner, key_born, key_dead, key_hit, out slot)` → `K3D_Create_Result` · `Destroy_Group(slot)` → `K3D_Destroy_Result` |
| 世界原点 | `Set_Group_Origin(slot, x, y, z)` → bool |
| 路径 | `Set_Group_Path(slot, K3D_Point[] points, point_count, is_endpoint)` → bool · `Get_Group_Path_Count(slot)` → int（剩余点数 · 0 = 耗尽） |
| 查询 | `Has_Group(slot)` → bool · `Get_Group_Count()` → int · `Get_Group_Frame(slot)` → int · `Get_Group_Origin(slot)` → `K3D_Point` · `Clear_Pair_Records(slot)` → int（清该槽台账条目 · 对称） |
| 地图 | `Bind_Map(I_Map map)`——地面高度 / 坡度来源（贴地判定 · 坡面重力 · 行走阻力） |

**动量参数增补（2026-12-28 · K155 · K164 改名）：** `K3D_Group_Type` 新增可选构造参数（缺省 0）——`Power` · `Max_Force`（最大出力 · `a_max = Max_Force × 1000 / Mass` · K164 由 `Accel_Max` 改名）· `Friction_Mu` · `Brake_Gain` · `Stop_Speed` · `Turn_Speed` · `Tilt_Ratio`；`KE_Entity_Template` 新增 `Height`（两球心距）。

**形态规范校验（构造期拒装）：** `Ball_Count ≤ 2` · `Capsules.Length ≤ 1` · 双球须同径且直立（两球心 XY 一致、仅 Z 不同）——单球 / 双球单胶囊两种动量形态；多球 / 多胶囊拒装。`Mass > 0` 且活跃的槽进入动量推进（`Advance_Motion`）。

**模板派生（K155 · 2026-12-28）：** `K3D_Group_Type.Build_Entity_Type(group_key, KE_Entity_Template template, mass, power…, tilt_ratio = 500)`——模板两参 `Radius` / `Height` → 双球单胶囊直立形态（下球心 (0,0,R) · 上球心 (0,0,R+H) · 胶囊 (0,1) · 组原点 = 下球底点 · `Bound_Radius = H + 2R`）。

**倾斜（K155 · 2026-12-28）：** 贴地 ∧ `Mass > 0` ∧ `Tilt_Ratio > 0` ∧ 双球 → `Get_World_Ball` 走 `Get_Tilted_Ball`（支点 = 下球底点 · `axis = normalize((1000−r)·ẑ + r·N̂)` · 下球心 = 底点 + R·axis · 上球心 = 下球心 + axis·H）；`Get_World_Capsule` / `Overlaps_Group_Pair` 经 `Get_World_Ball` 同源；`Tilt_Ratio` 缺省 500。

## 四、数据面

**住数据区块（随整区打包、进快照）：** 段 `4000–4099`，本批占用 `4000–4019`；登记表 → `docs/data-blocks.md`。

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
| 4017 | `Slot_Path_Points` | long | 36864（4096 × 9） | 路径点（3 点 × X / Y / Z · 千分位定点 · 第 0 点 = 当前目标） |
| 4018 | `Slot_Path_Count` | int | 4096 | 路径剩余点数（0..3 · 0 = 耗尽无目标） |
| 4019 | `Slot_Path_End_Flag` | int | 4096 | 剩余末点为真终点（1 = 是 · 制动窗只在此启用） |

- 槽号 `1..4096`，`0` = 空哨兵；取号现扫最小空号（空闲集合不落盘 · 同 Entity / KST 先例）
- 已结算组对台账：槽销毁时压缩剔除涉及该槽的条目（保序）；满 64 对再现新对 → 出声并拒结算
- **住系统字段（静态，不进快照）：** 包表 `K3D_Pack[]`（装配期注入、只读）

**装配期校验（抛异常拒装）：** 包表 null / 包键重复 / 组键包内重复 / 帧数 < 1 / 活跃区间越界或倒置 / 球数 < 1 / 球半径 < 0 / 局部位置长度 ≠ 帧数 × 球数 × 3 / 胶囊球号越界 / 胶囊两球不同径。

## 五、行为规格

- **创建** → 查包键 / 组键（未登记拒并出声）→ 取最小空槽（满 → `Create_Slot_Full` 出声）→ 写槽 → 同步触发生成时槽位
- **销毁** → 同步触发销毁时槽位（Key 先取）→ 清槽（含三 Key）→ 组对台账压缩剔除该槽条目 → 活跃数减一
- **每帧 Tick（槽号升序 · 硬确定性）：**
  0. **位移 + 贴地**（K155）——全部活跃槽按当前速度做位置积分（写回 `Slot_Origin`）；贴地态在落点取地面高度 / 坡度 → z 锁到地面（`底 = gz`）；离地态按落底判据（底 ≤ gz + 容差）转贴地
  1. **速度变化（静止门槛 / 能量池 · K164）**——贴地分两支：`speed == 0` → 静止分支（力域门槛：`F_tot = Max_Force·û + Mass·a_t` 与 `F_s = μ_s·Mass·g_n/1000` 比，超了才给瞬时初速 `dv = (|F_tot| − F_s)×16/Mass` 沿 `F_tot` 方向）；`speed > 0` → 能量池（`Δv² = 输入项 − 2·Gravity·Δh − 2·f_mag·d` → `v_new = Isqrt(v² + Δv²)`，≤ 0 → v = 0；方向 `v_try = v + (a_in + a_t)×16/1000` 归一后乘 `v_new`；`Δv² == 0` 且试探为零 → 自由滑行不改写）。离地只加重力。写回速度块（下一帧生效）
     · **路径输入 a_in（K165）**——仅贴地且剩余点数 > 0 时朝第 0 点推进：到达判据 `d² ≤ Bound_Radius²`（真终点另需 `|v| ≤ Stop_Speed`）→ 吃掉第 0 点、余点左移、剩余点数减一；真终点末点在制动窗内（`d² ≤ D0²` · `D0 = V_T × 1000 / Brake_Gain`）`v_des = d × Brake_Gain`，窗外巡航 `V_T = Power × 1000 × 1000 / (Mass × Friction_Mu × Gravity)`；`a_lim = min(Max_Force × 1000 / Mass, Power × 1000 / (Mass × max(speed, 1)))`；速度已达 `v_des` 即不推（闭环限速）；耗尽（剩余点数 0）→ `a_in = 0`。朝向（`Slot_Heading`）本轮预留，不消费
  2. **接触对收集**——对每对活跃槽 (i < j) 依序短路：活跃 → 帧区间 → 已结算台账 → **上界筛**（原点距平方 > `Bound_Radius` 之和平方即跳过）→ 窄相位（球 × 球 · 胶囊 × 球 · 球 × 胶囊 · 胶囊 × 胶囊）任一命中 → 记组对台账 + 留存几何（穿透深度 / 单位法线 / 接触点 / 方向）· 本帧接触上限 = `Pair_Capacity` 64（满拒 + 出声）
  3. **位置修正 + 动量交换**（K160 · 1 轮 · 按收集序）——`Fix_Position`：`Volume_Collide` 双方皆 true 才进，质量反比分摊穿透深度沿法线分离（`Mass = 0` 不可推 → 全量推对侧 · 双方皆 0 跳过）；`Exchange_Momentum`：完全非弹性（e = 0）法向冲量（`vn ≥ 0` 跳过 · 无切向冲量 · 无转动 · 几何取收集时定值不回算）
  4. **统一发碰撞时槽位**——事件顺序 = 槽号升序 + 槽内 Key `Ordinal` 升序；方向取收集时定值（对侧取反）
  5. **碰撞即毁处置**——事件之后逐接触对销毁 `Collide_Destroy` 一方（含销毁时槽位 · 已销毁跳过）
  6. **帧推进**——`Slot_Frame` + 1；达帧数：循环 → 回 0；一次性 → 销毁
- **槽位触发**：Key 空 = 不响应；非空且接收方未绑定 → 出声（不静默丢弃）；否则转成 `KEV_Event` 同步回调 `K3D_Slot_Sink.On_Slot`——归属实体自 `Slot_Owner` 现取（`0` = 无归属）· 碰撞时槽位带接触点（中点）与方向（带事件方 → 被命中方 · 未归一化）· Born / Dead 几何全零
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
