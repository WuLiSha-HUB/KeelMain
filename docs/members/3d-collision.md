# 3d-collision.md — 3D 判定（系统模块）

> 类型：系统模块（`Keel_Main` 单程序集 · `Systems/Collision3D/` · 类前缀 `K3D_`）
> 定位：3D 判定框架——球基元 · 胶囊关系 · 组 × 组 碰撞判定 · 事件槽位。
> 版本：随 `Keel_Main` 同版本演进
> 状态：已落（K141 · 2026-12-23）· 命名经命名闸门确认（K139 · 2026-12-23）· 设计正文 → `ccbp:Project/Keel/design-3d.md` §五

---

## 一、定位与边界

| 是 | 不是 |
|:--|:--|
| 纯几何判定：球 / 胶囊 / 组的形状集与窄相位查询 | 物理引擎（不做速度积分） |
| 组 × 组 碰撞：窄相位 + 事件槽位触发 | 游戏规则（弹反 / 伤害 / 架势 → 游戏本体） |
| 槽位触发的同步请求出口（`K3D_Slot_Sink`） | 事件派发本身（KEV · K142） |

**第一期不做：** 宽相位（全对 O(N²)）· 世界变换旋转（仅平移）· 体积碰撞响应（位置修正 / 动量传递）· 阵营过滤（camp 只记录）。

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
| `K3D_Group_Type` | 组类型静态定义（形状集 + 逐帧轨迹 + 生命周期参数） |
| `K3D_Capsule_Def` | 胶囊关系（`Ball_A` / `Ball_B` · readonly struct） |
| `K3D_Pack` | 包——包键 + 组类型集合（装配期注入 · 不进快照） |
| `K3D_Pack_Reader` | 烘焙包读取器（`static Read(byte[] data, out K3D_Pack? pack, out string error)` → `K3D_Pack_Read_Result` · 格式解析唯一实现） |
| `K3D_Pack_Read_Result` | 读取结果（`Read_OK` / `Read_Fail_Protocol` / `Read_Fail_Kind` / `Read_Fail_Header` / `Read_Fail_Groups` / `Read_Fail_Group_Key` / `Read_Fail_Length` / `Read_Fail_Value` / `Read_Fail_Semantic`） |
| `K3D_Slot_Kind` | 槽位枚举（`Born` / `Dead` / `Hit`） |
| `K3D_Slot_Request` | 槽位触发请求（`Slot` / `Group_Slot` / `Other_Slot` / `Key` · readonly struct） |
| `K3D_Slot_Sink` | 槽位接收方接口（`On_Slot(K3D_Slot_Request)` · 装配层注入） |
| `K3D_Query` | 窄相位纯几何查询（`Overlaps_Ball_Ball` / `Overlaps_Ball_Capsule` / `Overlaps_Capsule_Capsule`） |
| `K3D_Point` / `K3D_Ball` / `K3D_Capsule` | 几何值类型（千分位定点） |
| `K3D_Blocks` | 块 ID 与容量常量（4000–4013 · 槽 4096 / 组对 64） |
| `K3D_Block_Spec` | 块规格（`Is_Long` / `Is_String` 三类型：int / long / string） |
| `K3D_Create_Result` | `Create_OK` / `Create_Slot_Full` / `Create_Pack_Not_Found` / `Create_Group_Not_Found` |
| `K3D_Destroy_Result` | `Destroy_OK` / `Destroy_Not_Found` |

**方法分组：**

| 组 | 方法 |
|:--|:--|
| 装配 | `static Get_Block_Spec()` · 构造 `K3D_Group_Unit(K3D_Pack[])` · `Bind_Data(I_Data_Space)` · `Bind_Core(I_Core)` · `Bind_Sink(K3D_Slot_Sink)` |
| 建 / 销 | `Create_Group(pack_key, group_key, camp, owner, key_born, key_dead, key_hit, out slot)` → `K3D_Create_Result` · `Destroy_Group(slot)` → `K3D_Destroy_Result` |
| 世界原点 | `Set_Group_Origin(slot, x, y, z)` → bool |
| 查询 | `Has_Group(slot)` → bool · `Get_Group_Count()` → int · `Get_Group_Frame(slot)` → int · `Get_Group_Origin(slot)` → `K3D_Point` |

## 四、数据面

**住数据区块（随整区打包、进快照）：** 段 `4000–4099`，本批占用 `4000–4013`；登记表 → `docs/data-blocks.md`。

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

- 槽号 `1..4096`，`0` = 空哨兵；取号现扫最小空号（空闲集合不落盘 · 同 Entity / KST 先例）
- 已结算组对台账：槽销毁时压缩剔除涉及该槽的条目（保序）；满 64 对再现新对 → 出声并拒结算
- **住系统字段（静态，不进快照）：** 包表 `K3D_Pack[]`（装配期注入、只读）

**装配期校验（抛异常拒装）：** 包表 null / 包键重复 / 组键包内重复 / 帧数 < 1 / 活跃区间越界或倒置 / 球数 < 1 / 球半径 < 0 / 局部位置长度 ≠ 帧数 × 球数 × 3 / 胶囊球号越界 / 胶囊两球不同径。

## 五、行为规格

- **创建** → 查包键 / 组键（未登记拒并出声）→ 取最小空槽（满 → `Create_Slot_Full` 出声）→ 写槽 → 同步触发生成时槽位
- **销毁** → 同步触发销毁时槽位（Key 先取）→ 清槽（含三 Key）→ 组对台账压缩剔除该槽条目 → 活跃数减一
- **每帧 Tick（槽号升序 · 硬确定性）：**
  1. **碰撞结算**——对每对活跃槽 (i < j)：该对已结算跳过；任一组当前帧不在活跃帧区间跳过；窄相位（球 × 球 · 胶囊 × 球 · 球 × 胶囊 · 胶囊 × 胶囊）任一命中 → 记组对台账 → 双方碰撞槽位各触发一次（`Other_Slot` = 对方槽号）→ `Collide_Destroy` 为 true 的一方立即销毁（含销毁时槽位）
  2. **帧推进**——`Slot_Frame` + 1；达帧数：循环 → 回 0；一次性 → 销毁
- **槽位触发**：Key 空 = 不响应；非空且接收方未绑定 → 出声（不静默丢弃）；否则同步回调 `K3D_Slot_Sink.On_Slot`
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
| 4 | 体积碰撞响应（位置修正 / 动量传递）——第一期只留 `Volume_Collide` 字段 |
| 5 | ~~烘焙包读取器 `K3D_Pack_Reader` 落码~~ → 已落（2026-12-24）→ `ccbp:Project/Keel/design-3d.md` §五 5.7 |
