# editor.md — Keel 编辑器（工程形态与 E1 / E2 设计）

> 定位：Keel 生态**第一个消费方**（工具，非游戏）——地图与实体数据的可视化 / Agent 友好编辑。
> 边界：内核/系统模块 → `design-*.md`；数据集格式 → `docs/entity-set.md` · `docs/map-file.md`；实体池 → `docs/members/entity.md`；资产口径 → `docs/asset-spec.md`。
> 状态：设计定稿（2026-12-08 莎裁）· E1 已落码并验收通过（2026-12-09，五条判据实跑）· **E2 设计定稿（2026-12-09，§十三）**，施工拆解 K73–K81 · **界面基线 v2（2026-12-15 莎裁，`editor-ui.md`）——骨架重构，E2 界面施工按 v2 执行** · **E4 设计定稿（2026-12-18，§十四）——地形编辑，施工拆解 K111–K136** · **E4 四阶段全部落码并验收（2026-12-25，K111–K136）**。
> 🔴 命名闸门：本文件内出现的类名 / 方法名均**待莎确认后方可写码**（§九）。

---

## 一、定位与已否决方案

| 是 | 不是 |
|:--|:--|
| Keel 的第一个消费方——用真实数据链路验证内核 | 第一个正式游戏项目（游戏消费方待定，见 `project.md` 待决 8） |
| 与运行期同源的渲染与数据装载 | HTML / 浏览器方案 |
| 双入口工具：CLI（Agent）+ GUI（人） | 一次性写全的编辑器 |

**HTML 方案否决（2026-12-08 莎裁）：**

| 断点 | 后果 |
|:--|:--|
| 资产管线与真实运行不同构 | 编辑器所见非运行所得，预览失去意义 |
| 格式解析须另写一份 | 与 `KRT_Map` / `KRT_Data_Set` 双份实现，必然漂移 |

判据来源：`Coder/skill` 方法 5 §6「工具 / 预览器与产品同源」。

## 二、工程形态（三工程）

```
Keel/
├─ Keel_Main/                内核 + 运行环境（被 Core 引用）
├─ Keel_Console/             观测工具
├─ TG_Game/                  TestGame 逻辑层
├─ TG_View/                  TestGame 外观层
└─ Keel_Editor/
     ├─ Keel_Editor_Core/    纯 C#：装载 · 校验 · 类型表 · 导出（🔴 零 Godot）
     ├─ Keel_Editor_Cli/     控制台入口——Core 的薄壳（Agent 面）
     └─ Keel_Editor/         Godot GUI 入口——Core + 渲染 / 拾取 / 镜头
```

| 工程 | 引用 | TFM | 职责 |
|:--|:--|:--|:--|
| `Keel_Editor_Core` | `Keel_Main` | `net10.0` | 唯一数据面：装载三包 · 十三条校验 · 类型 / 资产查询 · 标准格式导出 |
| `Keel_Editor_Cli` | Core | `net10.0` | 四命令薄壳，零 UI |
| `Keel_Editor` | Core + GodotSharp | `net10.0` | 渲染 / 拾取 / 镜头 / 面板 |

**为什么必须拆 Core：** 双入口若各写一份装载与校验，就是三份实现（GUI、CLI、`KRT_*`）。Core 零 Godot → CLI 是毫秒级 dotnet 进程，Agent 每改一次数据都能跑全量校验；Godot `--headless` 仍需起引擎（秒级），**不能替代 CLI**。

**不引 `TG_Game` / `TG_View`：** 工具不依赖测试游戏；`Keel_Host` 上收留到 E3 需要帧泵时再议（2026-12-08 莎裁：不假设功能）。

**已知债务（显式登记）：** 无——地形 / 装饰物 / 单位占位的渲染双份已消：TG_View 的 3D 世界模块（`TG_View_World3D` / `TG_View_Deco_Reader`）已删除，TG 项目冻结，编辑器是唯一渲染实现。

## 三、依赖边界（程序集 ≠ 内核运行）

| 依赖 | 危险度 | 结论 |
|:--|:--|:--|
| **程序集依赖**（引 `Keel_Main`，用 `KRT_Runtime` / `I_Map` / `I_Data_Set`） | 低 | **允许且必须**——不引就得写第二份格式解析，那正是否决 HTML 的理由 |
| **内核运行依赖**（构造 `K_Core` · `Open_Session` · `Create_*` · Tick） | 高 | **E1 / E2 一律禁止**，E3 才放开 |

**门禁（落在可执行处）：** `Keel_Editor_Core` 内不得出现 `K_Core` / `Create_Cats` / `Create_Dogs` / `Create_State` / `Create_Modal` / `Open_Session`——由 `cli check` 执行 `cs-find_ref` 扫描，命中即判红。纪律写在文档里不算门禁，写进命令才算。

## 四、数据访问路径

```
任一入口
  ├─ 定位 Data 目录（自可执行目录上溯，规则与 TG 侧一致）
  ├─ new KRT_Runtime(observation: false)
  ├─ Load_Data_Set(Data/entity_base.txt)   → I_Data_Set
  ├─ Load_Map(Data/map_base.bin)           → I_Map
  └─ Load_Deco_Set(Data/deco_base.bin)     → I_Deco_Set   ← E1 新增（§五）
```

| 面 | 复用还是新增 |
|:--|:--|
| 地图解析 | 复用 `KRT_Map`（经 `I_Runtime.Load_Map`） |
| 数据集解析 | 复用 `KRT_Data_Set`（经 `I_Runtime.Load_Data_Set`） |
| 装饰物实例 | **新增运行时装载面**——外观层的自解析已随 3D 模块删除；装载面归 `I_Runtime.Load_Deco_Set` |
| 文件 IO | 复用 `KRT_File_IO`（IO 单点） |

## 五、E1 新增的最小契约面（待命名闸门）

| 项 | 说明 |
|:--|:--|
| `I_Runtime.Load_Deco_Set(path)` / `Deco_Set` | 装饰物实例只读面：实例数 + 按序号取 `{ 类型号, X, Y, Z, 朝向, 缩放 }` |
| 失败语义 | 与地图一致：失败保留原状 + `Deco_Last_Error` + 出声 |
| 类型号解释 | 指向 `entity_base.txt` 的类型表（`deco` 类别），装载期校验类型号存在（`entity-set.md` §八-11） |
| 为什么上收 | 编辑器与外观层两个消费方都要读同一份实例体——**双份自解析 = 双份漂移** |

## 六、双入口职责

| 能力 | CLI | GUI |
|:--|:--:|:--:|
| 装载 `Data/` 三包 | ✓ | ✓ |
| `entity-set.md` §八 十三条校验 | ✓ | ✓ |
| 列类型 / 资产 / 统计 / 指纹 | ✓ | ✓ |
| 标准格式导出（实体数据集全文，可回装） | ✓ | —— |
| 地形 / 装饰物渲染（单位占位 → E3） | 装饰物 ✗（`map-render` 已注释 · 2026-12-31） | ✓ |
| 格点拾取 · 镜头 · 类型面板 | ✗ | ✓ |
| debug 几何可视化 | ✗（出参数不出画面） | ✓ |

**CLI 十命令：**

| 命令 | 作用 | 退出码 |
|:--|:--|:--|
| `load` | 装载三包，打印摘要（包名 / 协议 / 类型数 / 实例数 / 指纹） | 成功 0 · 失败非 0 |
| `list` | 按类别列类型（类型号 / 类型键 / 资产键 / 关键参数） | 0 · 装载未就绪 1 |
| `dump` | 导出实体数据集标准格式全文（`#Keel` + 四段）——**E1 预置 · E2 保存出口** | 0 · 装载未就绪 1 |
| `check` | 十三条校验 + 内核调用门禁扫描 | 全绿 0 · 任一红 1 |
| `save` | 保存两包：装载 → 建模型 → 写实体数据集与装饰物（**实体失败即中止；装饰物失败回滚实体**，避免跨文件中间态） | 成功 0 · 失败 1 |
| `place` | 放置实例 `place <类型号> <x> <y> <z> [目录]`——**只写装饰物**（不改类型表，无跨文件面） | 0 · 拒绝 1 · 参数错 2 |
| `remove` | 删除实例 `remove <序号> [目录]`——只写装饰物 | 同上 |
| `move` | 移动实例 `move <序号> <x> <y> <z> [目录]`——只写装饰物 | 同上 |
| `map-set` | 地图原子笔 `map-set <层> <x> <y> <值> [目录]`——层取 `pass`（子格，0..3）· `terrain`（格，0..Terrain_Count）· `height`（格点，千分位定点）；经 `ED_Map_Writer` 落盘 + 重装回读；回执给 层 / 点 / 值 / 拒绝数 / 钳制数 + 保存摘要 | 0 成功 · 拒绝或落盘失败 1 · 参数错 2 |
| `map-brush` | 地图笔刷落笔 `map-brush <层> <笔刷类型> <x> <y> <值> [目录]`——层同上 · 笔刷类型取 `ED_Map_Brush.Get_Type_Key` 的 16 键（`point` · `circle_1..8` · `rect_3_3..7_7`）；采样集走与 GUI 同一个 `ED_Map_Brush.Get_Points` → 逐点走该层原子写面 → 落盘；回执给 层 / 笔刷 / 中心 / 点数 / 值 / 拒绝数 / 钳制数 + 保存摘要 | 0 成功 · 写入 0 点或落盘失败 1 · 参数错 2 |
| `map-op` | 行为封装 `map-op <行为名> <层> <笔刷类型> <x> <y> [目录]`——行为名取 `ED_Map_Op_Registry.Get_Type_Key` 的键（`flatten`）；层 / 笔刷类型同上；经 `ED_Map_Op.Apply` 改模型 → 落盘；回执给 行为 / 层 / 笔刷 / 中心 / 拒绝数 / 钳制数 + 保存摘要 | 0 成功 · 行为拒绝或落盘失败 1 · 参数错 2 |
| ~~`map-render`~~ | **已注释（2026-12-31 莎裁）**——CLI 地形渲染（K99）`map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]`——相机四参取 `ED_Camera_State` 口径（千分位定点 int · 先钳制）→ 地形 PNG（只画地形）；可选字面量 `debug` = 叠加 debug 五层线框（地形网格 / 阻挡格 / 半径 / 高度 / 点击盒）；纯 CPU（零 Godot） | 0 成功 · 1 未就绪 / 渲染或写盘失败 · 2 参数错 |

> **编辑命令的落盘语义：** `place` / `remove` / `move` 是**单步即落盘**（进程短命、无跨命令内存态）；三者只影响实例表，故只重写装饰物——实体数据集不动，天然规避中间态。`save` 是唯一会同时重写两份的入口，它带备份与回滚。`map-set` 只写地图一份，一次调用 = 一次落盘（阶段 2 · K125）；`map-brush` 同此（阶段 3 · K129）——把一笔的采样集逐点写入后落盘一次。

**`dump` 的时点（对齐工程既有语义）：** 工程内 `dump` 恒指「把整体内存态导成一份可供外部消费的文本」——探针 `Dump_All`（帧内取证）· `TG_Dump.Write_Pack`（运行终态比对）。E1 无内核（§三），导出物与输入文件逐行同形，**E1 阶段无消费点**；本命令按 **E2 保存出口预置**——E2 的编辑结果住 Core 内存，那时 dump 才是「内存态 → 文本 → 落盘」的保存面。E1 验收（§九）不含本命令。

**`dump` 的射程（显式边界）：** 只导出实体数据集——地图与装饰物主体是二进制格点 / 实例体（`docs/map-file.md`），文本化即失真，不导；`#EntitySet` 的 `Name` 行不导（查询面无此字段，回装时不被读取；E2 保存面落地前须定「加 `I_Entity_Set.Name`」或「包名不属编辑面」）。其余三段（`#Assets` / `#Types` / `#Params`）与源文件逐行同形。四命令均接受可选数据目录参数，缺省按 `Data/` 上溯定位。

> 界面布局 / 窗口机制 / 主区域 / 主题与字体 → `docs/editor-ui.md`（2026-12-08 定调）。

## 七、E1 功能清单

> 界面形态以 `editor-ui.md` **布局基线 v2**（2026-12-15）为准；本表只述功能与判据语义，不述布局。

| # | 功能 | 判据 |
|:--:|:--|:--|
| 1 | 启动装载三包 | 状态栏 / CLI 摘要显示包名 / 协议 / 类型数 / 装饰物实例数 / 指纹 |
| 2 | 地形渲染 | 地形网格线（逻辑格顶点正交线段）+ 顶点高度位移（逻辑格 1:1） |
| 3 | 装饰物渲染 | 类型有资产 → 实例化；无资产 → 程序化占位 + **逐条出声** |
| 4 | ~~单位占位~~ | ~~按类型键渲染几何体（E1 无运行期实体）~~ → **移 E3**（2026-12-09 莎裁：先有新建与调节，再有观测需求） |
| 5 | debug 可视化 | 阻挡格 + 半径圆柱 + 高度线框；命令行开关 + 运行期热键 |
| 6 | 镜头 | RTS 斜视角：WASD 平移 · 中键拖拽 · 滚轮缩放 |
| 7 | 格点拾取 | 射线 → 格坐标 → 地形号 / 通行 / 顶点高度 |
| 8 | 类型面板 | 七类分组列类型键，点选高亮该类型的全部摆放实例 |
| 9 | ~~界面错误槽~~ | ~~装载失败在界面顶部显示 `Last_Error`~~ → **不做**（2026-12-09 莎裁）；装载失败的可见性由控制台 ERROR 级输出 + CLI 摘要「状态: 未就绪」承担 |

**E1 不做：** 任何写操作 · 内核启动 · 测试运行 · 类型树编辑 · 真实美术资产。

## 八、事实层与声明层（诚实标注）

| 层 | 事实来源 | E1 | E3 起 |
|:--|:--|:--:|:--:|
| 格点阻挡 | 地图通行等级图（子格 4×4，`I_Map.Get_Pass_Level`） | ✅ **硬对照**（子格面） | 同 |
| 空间半径 | SpaceMap 运行时实际值 | ⚠ 只能取类型参数（声明） | ✅ **硬对照** |
| 外观高度 | `height` 参数——逻辑侧从不消费 | ✅ 声明对照 | 同（**软对照**，与逻辑无关） |

**配色口径：** 半径圆柱 = 硬对照色 · 高度线框 = 软对照色 · 阻挡格 = 硬对照色。E1 截图不得被解读成「碰撞验证通过」。

## 九、验证判据（须能变红）

| # | 判据 | 负例（期望转红） |
|:--:|:--|:--|
| 1 | 渲染实例数 == `Deco_Set.实例数` | 数量不符即红 |
| 2 | ~~指纹与快照头 `Map_Hash` 一致~~ → **移 E3**（2026-12-09 莎裁：E1 无内核、无快照头；需要时再做） | 改地图一字节 → 不一致即红 |
| 3 | `entity_base.txt` 类型号改出重复 / 超水位 → `check` 报对应码 | 静默通过即红 |
| 4 | 缺失资产逐条出声（不静默回落占位） | 无声即红 |
| 5 | `cli load` / `cli check` 退出码正确 | 失败返 0 即红 |
| 6 | Godot `--editor-smoke`（含 `--editor-debug`）摘要行 + 退出码 0 | 无摘要或非 0 即红 |
| 7 | 界面基线 v2：五区齐备 · 窗口规格驱动 · 同键单例 · 模式切换 · 相机四参钳制 | 分层判据 → `editor-ui.md` §十二 |

> **E1 实跑五条**：1 / 3 / 4 / 5 / 6（#2 移 E3；§七-4 单位占位移 E3；§七-9 界面错误槽不做）。判据 1 / 3 / 4 的取证点分散在 K61 / K69 / K68 的实测记录与冒烟摘要行。

> 执行面：`pwsh tools/run-editor-smoke.ps1 -GodotConsole <godot console 路径>`——一次跑齐 CLI 与 Godot 两条入口，逐条断言退出码与摘要行（脚本说明 → `tools/README.md`）。判据 5 / 6 的实际执行点即本脚本。

## 十、分阶段

| 阶段 | 内容 | 前置 |
|:--|:--|:--|
| **E1** | 只读查看器（§七）+ CLI 四命令 | —— |
| **E2** | 编辑：放置 / 删除 / 移动 · 保存三段格式 · 类型号水位维护 | E1 验收通过（设计正文 → §十三） |
| **E3** | 测试运行：编辑数据 → 同进程单内核 → 指定帧 → 回编辑；**含单位占位渲染（§七-4）与状态栏指纹 ↔ 快照头 `Map_Hash` 对照（§九-2）** | E2；`Keel_Host` 上收评估 |

**与 F3 的关系：** E1 / E2 不需要多内核（编辑态无内核）；E3 只需「测试态一个内核」，与编辑态互斥。F3 只在「边编辑边实时预览」时才需要，不在 E1–E3 射程。

## 十一、命名闸门确认

| 项 | 提议 | 说明 |
|:--|:--|:--|
| 工程 / 程序集 | `Keel_Editor_Core` · `Keel_Editor_Cli` · `Keel_Editor`（目录） | 莎已定目录名 |
| 类前缀 | `ED_`（Core）· `EDG_`（GUI）· `EDC_`（Cli） | 三前缀互不为字符串前缀（第三字符 `_` / `G` / `C` 各异），与 `K_` / `KRT_` / `KSM_` / `KE_` / `TG_` 并列不冲突；详见 `editor-ui.md` §七 |
| 装饰物装载面 | `I_Runtime.Load_Deco_Set` / `I_Runtime.Deco_Set` / `I_Deco_Set` | 上收到 Runtime，两个消费方共用 |
| 编辑器根节点 | `EDG_Main` | 对应 `TG_View_Main` |
| 冒烟开关 | `--editor-smoke` · `--editor-debug` | 与 `--tg-smoke` / `--tg-replay` 同族 |

## 十二、类型号唯一 ID

编辑器一旦能增删类型，类型号就不能再是行序。规则见 `docs/entity-set.md` §二「类型号规则」——**号单调递增、删除不复用、水位落 `#EntitySet.Next_Type_Id`、不做墓碑**（2026-12-08 莎裁）。

代价（显式）：文件里看不出某个号曾被使用；删两次后类型号可能出现中间空洞——不影响解析，只影响阅读。

---

## 十三、E2 编辑态设计（2026-12-09 定）

> 前置：E1 已验收（v0.89）。本节是 E2 的设计正文，施工拆解 → `CCBP:Project/Keel/todo.md` K73–K81。

### 13.1 射程

| 做 | 不做 |
|:--|:--|
| 类型增删改（`#Types` / `#Params` / `#Assets` 三表） | 地图编辑（地形 / 碰撞 / 顶点高度只读） |
| `deco` 实例放置 / 删除 / 移动 | 六类实体实例编辑——E2 无内核、无实体池（沿用 §三 依赖边界） |
| 保存两包（`entity_base.txt` · `deco_base.bin`） | 多包并行管理（多包叠加属 Runtime 装载面，编辑器编辑单包） |
| 类型号 / 资产号水位维护 | 真实美术资产 |
| 类型参数编辑（界面基线 v2 · 手动应用） | 撤销 / 重做——**冻结（2026-12-15）**，稳定后再设计 |

**编辑对象**：`Data/` 下的基准两包，经 `ED_Data_Locator` 定位；编辑结果写回同两个文件。

### 13.2 包名与协议行

| 行 | 归属 |
|:--|:--|
| `#EntitySet.Name` / `#Deco.Name` | **不属编辑面**——装载时记录原文本行，保存原样写回；`I_Entity_Set` / `I_Deco_Set` 不加此属性 |
| `#Keel.Protocol` | 保存写**当前程序集协议文本**（与 `dump` 同源）；MAJOR 不符在装载期已拒，MINOR 差异随之升到当前版本——代价显式，不额外保留旧值 |
| `#Keel.Kind` | 固定值，不编辑 |

### 13.3 编辑期数据模型（`ED_Edit_Model`，Core · 零 Godot）

从只读装载面拷入的一份**可写副本**，GUI 与 CLI 共用：

| 表 | 键 | 值 |
|:--|:--|:--|
| 类型表 | 类型号 | 类型键 · 类别 · 资产号 |
| 参数表 | 类型号 | 有序参数列表 `{ 参数键, 类型字符, 值 }` |
| 资产表 | 资产号 | 资产键 · 资源路径 |
| 实例表 | 序号（追加序 = 绘制序） | `{ 类型号, X, Y, Z, 朝向, 缩放 }` |
| 水位 | —— | `Next_Type_Id` · `Next_Asset_Id` |
| 脏标记 | —— | 是否有未保存变更 |

**编号规则：**

| 项 | 规则 |
|:--|:--|
| 类型号 | 只从 `Next_Type_Id` 取，取后水位 + 1；删除不复用、不做墓碑（`entity-set.md` §二） |
| 资产号 | 取现存最大号 + 1（沿用 `ED_Deco_Migrator` 既有口径），删除不复用 |
| 参数号 | 类型内从 1 连续——删除参数后即刻重编号（§八 校验 12） |
| 参数值 | 按类型字符解析成强类型值；解析失败即拒该次编辑并出声，不静默回落 |

**装不进去就拒**：每次变更后跑受影响面的最小校验（该类型 / 该实例），不做全量 13 条；全量校验留保存前一次性执行。

### 13.4 操作语义

| 操作 | 语义 |
|:--|:--|
| 放置 | 拾取格 → 顶点高度作 `Z` → 选类型（须 `deco`）→ 追加实例（朝向 `0` · 缩放 `1000`） |
| 移动 | 改 `X` / `Y`，`Z` 按新格顶点高度**重取**（`asset-spec.md` §三「坐标已吸附地面」口径） |
| 删除 | 按序号移除实例 |
| 类型增 | 类别 + 类型键 + 资产号 + 必填参数；类型键校验 §八-4 / §八-10 |
| 类型删 | 被实例引用的类型**拒绝删除**（出声）；未引用的可删，号不再复用 |
| 类型改 | 类别不可改（改类别 = 删 + 增）；其余字段可改，改后重跑该类必填参数校验 |

**选中模型**：单选——当前选中实例序号或选中类型号，二选一；类型面板点选 = 选中类型，视口点选 = 选中实例（**点击盒判定**：与 debug 点击盒线框同源同参的 `KGV_Pick_Query` 射线求交，取最近命中；未命中盒的落点才走格判——取消选中 / 放置）。

### 13.5 保存工序

```
保存
  1 全量校验（ED_Checker 十三条 + asset-spec §十 五条）→ 任一红即拒，落盘零动作
  2 序列化
      实体：ED_Set_Dump 渲染（#Keel / Protocol / Kind / #EntitySet(Next_Type_Id) / 三段）+ 原 Name 行
      装饰物：头（#Keel / Protocol / Kind:Deco_Set / #Deco(Name 原值)）+ #Binary + 18 B × N 实例体
  3 落盘（逐文件）：Write_Durable(临时文件) → Move_Replace(临时 → 正式)
      不用 Write_Text——它会留 .last 副本，在 Data/ 里是仓库污染
  4 出声：成功与失败各出一次结论行；失败保留原文件不动
```

**工序顺序：** 先写 `entity_base.txt` 再写 `deco_base.bin`——后者的实例类型号依赖前者的类型表，顺序固定；任一文件失败即中止并出声。

**保存后判据：** 重新装载两包 → `dump` 与保存前内存态逐行相等（往返一致）。

### 13.6 IO 通道（本次收口）

| 项 | 定案 |
|:--|:--|
| 通道 | `I_Runtime` 增 `File_IO` 属性（暴露既有 `_file_io`），编辑器 Core 全走 `I_File_IO` |
| 收口范围 | **已收口（2026-12-09）**——`ED_Workspace` / `ED_Data_Locator` / `ED_Deco_Migrator` / `ED_Checker` 的数据面读写与存在判定全改走 `I_File_IO`；`ED_Set_Writer` 新落即经契约 |
| 已知例外 | `ED_Checker` 的源码目录枚举（`Directory.GetFiles`）仍用 `System.IO`——`I_File_IO` 无文件枚举面（只有 `List_Directories`）；该动作属**开发期静态扫描**（`cli check` 的门禁），不是数据面 IO，登记于此不扩契约 |
| 服务根 | `KRT_File_IO.User_Data_Dir` 指操作系统数据目录，与编辑器数据目录无关——编辑器只取其原子替换 / 读写能力，服务根不使用 |

### 13.7 撤销（冻结 · 2026-12-15）

- **框架内移除**：`ED_Edit_Stack` 整件 · `ED_Edit_Model` 的 `Push_Undo` / `Undo` / `Can_Undo` / `Clear_Undo` · `EDG_Edit_Ctrl.Undo_Edit` · 顶栏撤销钮与全部接线 · 冒烟编辑段撤销断言 · 单测两条撤销用例。
- **理由**：背着撤销做布局基线重构，对状态面压力过大（2026-12-15 莎裁）。
- **当前回退手段**：重新装载数据集——保存前未落盘的改动直接丢弃。
- **恢复条件**：编辑器骨架与参数编辑稳定后重新设计，届时重过命名闸门与判据。

### 13.8 命名契约表（🔴 待莎逐条确认，确认后方可写码）

| 面 | 提议名 | 归属 |
|:--|:--|:--|
| 编辑模型 | `ED_Edit_Model` | Core |
| ~~撤销栈~~ | ~~`ED_Edit_Stack`~~ → **冻结移除（2026-12-15）** | Core |
| 实体数据集写回 | `ED_Set_Writer` | Core |
| 装饰物二进制写回 | `ED_Deco_Writer` | Core |
| 编辑 / 保存结果 | `ED_Edit_Result`（`Edit_OK` / `Edit_Rejected` / `Save_OK` / `Save_Validate_Failed` / `Save_Write_Failed`） | Core |
| 模型方法 | `Place_Instance` · `Move_Instance` · `Remove_Instance` · `Add_Type` · `Remove_Type` · `Update_Type` · `Save`（~~`Undo` / `Can_Undo`~~ 冻结 2026-12-15） | Core |
| CLI 命令 | `place` · `remove` · `move` · `save` | Cli |
| ~~按钮栏~~ | ~~`EDG_Top_Bar`~~ → **退役（v2 顶栏 = `EDG_Frame_Top`）** | GUI |
| 界面基线 v2 新增 | 19 项（骨架 / 窗口壳 / 相机 / 配置 / 模式 / 参数行 / 浮层）→ `editor-ui.md` §十（2026-12-15 逐条确认） | GUI / Core |

### 13.9 判据（须能变红）

| # | 判据 | 负例（期望转红） |
|:--:|:--|:--|
| 1 | 往返一致：保存 → 重装 → `dump` 逐行相等 | 改一位 → 不等即红 |
| 2 | 类型号不复用：删最高号类型 → 新增 → 号 == 旧水位 + 1 | 复用旧号即红 |
| 3 | 坏包不落盘：校验红 → 保存被拒 → 两文件字节哈希前后不变 | 落盘即红 |
| 4 | 实例体整除：deco 写入字节数 % 18 == 0 | 余数非 0 即红 |
| 5 | 保存后 `cli check` 全绿 | 任一红即红 |
| 6 | ~~撤销栈空时撤销无效且出声~~ → **随撤销冻结移出（2026-12-15）** | —— |

**实跑入口：** `tools/run-editor-e2-check.ps1`——判据 1 / 3 / 4 / 5 在系统临时目录的副本上真机跑（仓库 `Data/` 不写入，工作副本跑完保留供复查）；判据 2 由 `Keel_Editor_Core.Tests` 承担（`Add_Type_Should_Take_Watermark_And_Never_Reuse`）；判据 6 随撤销冻结移出。判据 1 的口径是**编辑 → 保存 → 重装**（place 一条 → 实例体 +18 且 SHA256 变化 → remove 回退 → dump 与基线逐行相等）。

### 13.10 与 E3 的边界

E2 全程无内核（§三 依赖边界不改）；E3 才放开内核运行。E2 保存出的数据即是 E3 的输入。


---

## 十四、E4 地形编辑（原子笔 / 笔刷 / 行为）

> 状态：设计定稿（2026-12-18 莎裁）——四阶段施工（阶段 1 交互约定与 GUI 基建 → 阶段 2 原子笔 → 阶段 3 笔刷 → 阶段 4 行为封装）。
> 前置：沿用 E2 的编辑模型 / 写回 / 单步落盘链路；E4 仍无内核（§三 依赖边界不改）。
> 🔴 命名闸门：本节新名字均**待莎确认后方可写码**（§14.9）。

### 14.1 射程

| 做 | 不做 |
|:--|:--|
| 地图三层数据的原子编辑：地形号（格）· 通行等级（子格）· 顶点高度（格点） | 地图结构编辑（`Size_X` / `Size_Y` / `Cell_Size` / 地形表增删改）——只改既有槽位的值 |
| 原子笔 → 笔刷（形状 + 半径）→ 行为封装（平整化 / 悬崖 / 划线）三层 | 撤销 / 重做（沿用 §13.7 冻结） |
| GUI 视口笔刷模式 + CLI 同名命令 | 多层自动推导（悬崖行为的通行子格联动除外，见 §14.5） |
| 一次手势 / 一次调用 = 一次落盘 | 连续拖拽批量落盘 |

### 14.2 三层采样点

| 层 | 单位 | 采样点 | 采样点的世界坐标 |
|:--|:--|:--|:--|
| 通行 `pass` | 子格 | 子格心 | `(sx + 0.5) × Cell_Size / 4` |
| 地形 `terrain` | 格 | 格心 | `(gx + 0.5) × Cell_Size` |
| 高度 `height` | 格点 | 顶点 | `vx × Cell_Size` |

坐标一律世界坐标千分位定点（与 `Cell_Size` / deco 的 X / Y / Z 同单位，无第二套坐标系）。三层采样点不重合——同一半径下三层改出的边界不同，定为口径。

**可写副本装载形态（实测依据 · 1024² 地图）：** 编辑模型的三层可写副本经 `I_Map` 只读接口逐点拷入（`Get_Pass_Level` 4096² · `Get_Terrain` 1024² · `Get_Vertex_Height` 1025²），不新增批量接口。两次实跑：三层合计中位 25.4 / 27.3 ms（最小 20.7 ms），其中通行层占约 90%（中位 23.6 / 24.9 ms），地形 1.06 ms、顶点高度 0.95 ms；`Load_Map` 本身 20.7–24.6 ms；bulk 拷贝下界参照 1.9 ms。逐点拷与装载同量级、不构成交互瓶颈 ⇒ 走只读面逐点拷。

### 14.3 原子笔（最小行为）

**一笔 = 改一个采样点的一个属性为目标值。** 只是把既有数据槽位改成想要的值，不新增槽位、不改文件尺寸，故**无 add 语义**。

| 写面 | 对应落盘位 | 值域 |
|:--|:--|:--|
| `Set_Pass_Level(sx, sy, level)` | 通行图 2 bit | `Pass_Level` 四值 |
| `Set_Terrain(gx, gy, terrain_id)` | 地形半字节 | `0..Terrain_Count` |
| `Set_Vertex_Height(vx, vy, height)` | 高度 int16 | 千分位定点 ÷ `Height_Store_Unit`（250）量化 |

- 高度量化：值 ÷ 250 截断 → 钳 `±32767` → 越界计数出声；读出时 × 250 还原
- 图外采样点：拒绝并计数，不静默丢弃
- 通行等级 / 地形编号值域外：拒绝并计数，不静默截断
- 写面只动目标槽位——邻槽位（同字节的另一半字节 / 另一 2 bit）原样保留

### 14.4 笔刷（形状 + 尺寸）

**笔刷 = 形状图谱（整数偏移表）套到该层采样点阵上、中心自动展开 → 对序列逐点走原子笔。**（2026-12-22 定 · K126）

| 形状 | 参数 | 图谱（偏移 `(dx, dy)` 全集） | 尺寸取值 |
|:--|:--|:--|:--|
| `point` | 中心 | `{(0, 0)}` | 无 |
| `circle` | 中心 + 半径 `r` | `dx² + dy² ≤ r²`（近似圆盘） | `r` = 1..8（8 组） |
| `rect` | 中心 + 半宽 `hw` + 半高 `hh` | `｜dx｜ ≤ hw` 且 `｜dy｜ ≤ hh`（宽高必为奇数） | 7 组：3×3 / 3×5 / 5×3 / 5×5 / 3×7 / 7×3 / 7×7 |

- **中心 = 该层采样点下标**（`pass` 子格 / `terrain` 格 / `height` 顶点）——鼠标坐标只用于选目标格 / 目标点，不进形状数学
- **尺寸单位 = 采样点个数**（整数）——不是世界坐标；三层点阵不同（§14.2），同一尺寸三层落出的采样集不同
- **越界只检中心**：中心必在图内；展开后出图的采样点直接跳过（不计数不报错）
- 采样序列**顺序固定**（行主序：`y` 行优先、`x` 递增）——同一笔在 GUI / CLI 得到同一结果
- 输出 = 该层**行主序扁平下标**：`pass` `sy × (Size_X×4) + sx` · `terrain` `gy × Size_X + gx` · `height` `vy × (Size_X+1) + vx`
- 求值入口（形状面）：`ED_Map_Brush.Get_Points(layer, shape, center_x, center_y, half_size_x, half_size_y, size_x, size_y)` → `int[]`（中心图外 / 尺寸不在名单内 / 未知层或形状 → 空数组）
- **笔刷类型 = 16 个独立类型**（2026-12-22 定 · K127）：`ED_Map_Brush_Type` —— `Point` · `Circle_1`…`Circle_8` · `Rect_3_3` · `Rect_3_5` · `Rect_5_3` · `Rect_5_5` · `Rect_3_7` · `Rect_7_3` · `Rect_7_7`（矩形名先宽后高；不走长宽参数推断）
- 求值入口（类型面 · 界面用）：`ED_Map_Brush.Get_Points(layer, type, center_x, center_y, size_x, size_y)` → `int[]` —— 类型解析成形状 + 半尺寸后走形状面（类型表是唯一口径）
- 类型键：`ED_Map_Brush.Get_Type_Key(type)` → `string` —— 16 个小写稳定键（`point` · `circle_1`…`circle_8` · `rect_3_3`…`rect_7_7`），未知值返回空串；CLI `map-brush` 的解析唯一定名处（K129）
- 当前笔刷类型住 `ED_Map_Prop`（`Get_Brush_Type` / `Set_Brush_Type`，默认 `Point`）——与属性层 / 值同位
- GUI 拖拽 = 连续多笔，每笔独立落盘（§14.6）

### 14.5 行为封装（笔刷 + 行为类型 + 坐标）

**行为 = 决定「写什么值」，笔刷决定「写哪些槽位」。**

| 行为 | 语义 | 层 |
|:--|:--|:--|
| 平整化 | 取锚点高度值，笔刷内全部顶点写成该值 | `height` |

- 行为一次执行 = 一次落盘；行为参数命名与取值在阶段 4 过命名闸门
- 行为接口（K131，已确认 2026-12-22）：`ED_Map_Op`（`Get_Type` / `Get_Key` / `Apply(ED_Map_Edit_Model, ED_Map_Op_Args)` → `ED_Map_Edit_Result`）· `ED_Map_Op_Type`（`Flatten`）· `ED_Map_Op_Args`（`Layer` / `Brush_Type` / `Center_X` / `Center_Y` / `Value`）· `ED_Map_Op_Registry`（`Get_Type_Key` / `Get(key)`）· 行为键 `flatten`。实现体已落（K132 平整化——锚点 = 中心点当前高度 · `Layer` 非 `Height` 拒 · 空模型拒）；悬崖 / 划线已删（2026-12-25 莎裁）

### 14.6 落盘粒度与工序

- **一次单击 = 一次落盘**（GUI：左键按下即一笔 · 拖拽不成笔——K128 莎裁）· **CLI 一次调用 = 一次落盘**
- 工序沿用 §13.5：全量校验 → 序列化 → 临时文件 → `Move_Replace` → 重装回读
- 一致性：全图字节哈希前后对照 + `affected` 计数回执

### 14.7 判据（须能变红）

| # | 判据 | 负例（期望转红） |
|:--:|:--|:--|
| 1 | 往返一致：写回 → 重装 → 读出的值与写前一致 | 差一位即红 |
| 2 | 邻槽位不动：改一个槽位，同字节另一半与相邻槽位字节不变 | 变了即红 |
| 3 | 文件长度不变：写前写后字节数相等 | 不等即红 |
| 4 | 采样集确定性：同一笔两次执行得到同一组槽位 | 不同即红 |
| 5 | 越界拒绝并出声计数：图外坐标不改任何槽位 | 静默改或静默丢即红 |
| 6 | 一次手势一次落盘：拖拽 N 笔 → 落盘 N 次 | 合并或多次即红 |

> 实跑入口（阶段 2 · K125）：`pwsh tools/run-editor-e4-check.ps1`——CLI 面六判据（在系统临时目录的副本上跑，仓库 `Data/` 不写入）；GUI 面一笔落盘由 `--editor-smoke` 的 `editor_smoke_brush_apply` 段承担（`tools/run-editor-smoke.ps1`），两入口走同一写面（`ED_Map_Edit_Model` + `ED_Map_Writer`）。
>
> 阶段 3 判据（K130，同脚本 `stage3` 副本 · 摘要行 `editor_e4_stage3`）——**采样边界 + 负例**：采样同集（terrain `circle_2` 中心 → 13 点逐点读回 == 目标值、环外邻点不动；公式与 GUI 同源 `ED_Map_Brush.Get_Points`）· 确定性（同命令同哈希）· 出界跳过（贴角 `circle_2` (0,0) → 6 点）· 合法边界（terrain 角 `(Size_X-1, Size_Y-1)` `rect_3_3` → 4 点 · pass 最大子格 `point` → 1 点 · height 角顶点 `(Size_X, Size_Y)` `circle_1` → 3 点，含边界）· 拒绝面（中心图外 / 顶点图外 / 值域外全拒 退 1 出声且哈希不变 · 未知笔刷类型 / 参数不足 退 2）· 内建比对器负例。负例对照实跑：`Get_Points` 圆形判由 `>` 改 `>=` → 4 条转红 · exit 1 → 复原后全绿。
>
> 阶段 4 判据（K136，同脚本 `stage4` 副本 · 摘要行 `editor_e4_stage4`）——**平整化 + 负例**：平整化（造高度差 5000 → `map-op flatten height circle_1` → 圈内 5 点 == 锚点 · 圈外不动 · 长度不变）· 回执字段（行为 / 层 / 笔刷 / 中心 / 拒绝 / 钳制）· 确定性（同命令同哈希）· 一次一落盘 · 拒绝面 2（层非 height / 中心图外 各退 1 出声且哈希不变）· 参数错 4（未知行为 / 未知层 / 未知笔刷类型 / 参数不足 退 2）。负例对照实跑：`Op_Flatten.Apply` 锚点改 0 → 平整化转红（不符 5）· exit 1 → 复原后全绿。

### 14.8 阶段（四阶段）

| 阶段 | 内容 | 出口 |
|:--|:--|:--|
| 1 · 交互约定 + GUI 基建 | 模式登记 / 渲染约定 / 按键约定 / 视口输入按模式分派 / hover 采样点高亮 | 文档定稿 + 模式条出现「地形刷」 |
| 2 · 原子笔 | `ED_Map_Edit_Model` + 三写面（高度 → 通行 → 地形）+ 写回 + GUI 点笔 + CLI `map-set` | GUI 与 CLI 各刷一笔往返一致 |
| 3 · 笔刷 | 形状求值（point / circle / rect）+ 功能窗形状 / 尺寸 + GUI 单击刷形状（拖拽连续已裁 · K128）+ CLI `map-brush` | 同一笔 GUI 与 CLI 结果一致 |
| 4 · 行为封装 | 平整化 + CLI `map-op`（悬崖 / 划线已删——2026-12-25 莎裁） | 平整化一条判据跑通 |

### 14.9 命名闸门（🔴 待莎逐条确认）

| 面 | 提议名 | 归属 |
|:--|:--|:--|
| 地图可写模型 | `ED_Map_Edit_Model` | Core（已确认 2026-12-21 · K117；`From(I_Map)` · 属性 `Name` / `Size_X` / `Size_Y` / `Cell_Size` / `Terrain_Count` · 边界 `Is_In_Grid` / `Is_In_Sub_Grid` / `Is_In_Vertex_Grid` · 读面 `Get_Pass_Level` / `Get_Terrain` / `Get_Vertex_Height` · 地形转发 `Get_Terrain_Key` / `Get_Terrain_Atlas` / `Get_Terrain_Cost` / `Get_Terrain_Buildable`） |
| 笔刷求值 | `ED_Map_Brush` | Core（已确认 2026-12-22 · K126；`Get_Points(layer, shape, center_x, center_y, half_size_x, half_size_y, size_x, size_y)` → `int[]`）· 形状枚举 `ED_Map_Brush_Shape`（`Point` / `Circle` / `Rect`） |
| 笔刷类型（K127） | `ED_Map_Brush_Type`（`Point` · `Circle_1..8` · `Rect_3_3` / `3_5` / `5_3` / `5_5` / `3_7` / `7_3` / `7_7`）· `Get_Points(layer, type, center_x, center_y, size_x, size_y)` 六参重载 · `ED_Map_Prop.Get_Brush_Type` / `Set_Brush_Type` | Core（已确认 2026-12-22 · K127） |
| 笔刷功能窗（K127） | 节点 `EDG_Mode_Prop_Brush`（GridContainer 4 列）· 16 钮 `EDG_Mode_Prop_Brush_<类型名>` · `EDG_Mode_Prop_Brush_Echo` · `EDG_View_Input_Brush.Bind_Prop` / `EDG_View_Input_Router.Bind_Prop` · `EDG_View_Brush_Overlay.Get_Cells` · 冒烟段 `Run_Smoke_Brush_Preview` / `editor_smoke_brush_preview` | GUI（已确认 2026-12-22 · K127） |
| 地图写回 | `ED_Map_Writer` | Core（已确认 2026-12-21 · K119；`Encode(ED_Map_Edit_Model, out string)` → `byte[]`） |
| 结果枚举 | `ED_Map_Edit_Result` | Core（已确认 2026-12-21 · K118 / K120；`Edit_OK` / `Edit_Rejected` / `Save_OK` / `Save_Validate_Failed` / `Save_Write_Failed`） |
| 地图写盘入口 | `Write(model, path, io, out summary, out error)` → `ED_Map_Edit_Result` | Core（已确认 2026-12-21 · K120） |
| 高度原子写面 | `Set_Vertex_Height(vx, vy, height)` → `ED_Map_Edit_Result` · `Clamp_Count` · `Reject_Count` · `Last_Error` | Core（已确认 2026-12-21 · K118） |
| 模式键 / 显示名 | `brush` / 「地形刷」 | Core（已确认 2026-12-21 · K113） |
| hover 高亮浮层 | `EDG_View_Brush_Overlay` | GUI（已确认 2026-12-21） |
| 视口输入分派 | `EDG_View_Input_Router` | GUI（已确认 2026-12-21；处理器件 `EDG_View_Input_Handler` / `_Entity_Change` / `_Rts` → `editor-ui.md` §十） |
| CLI 命令 | `map-set` · `map-brush` · `map-op` | Cli（`map-set` 已确认 2026-12-22 · K125：`map-set <层> <x> <y> <值> [数据目录]`，层键取 `ED_Map_Prop.Get_Layer_Key` 的 `pass` / `terrain` / `height` · `map-brush` 已确认 2026-12-22 · K129：`map-brush <层> <笔刷类型> <x> <y> <值> [数据目录]`，类型键取 `ED_Map_Brush.Get_Type_Key` 的 16 键，退出码 0 / 1 / 2 · `map-op` 已确认 2026-12-25 · K135：`map-op <行为名> <层> <笔刷类型> <x> <y> [数据目录]`，行为名取 `ED_Map_Op_Registry.Get_Type_Key` 的键（`flatten`），退出码 0 / 1 / 2） |
| 行为接口（K131） | `ED_Map_Op`（`Get_Type` / `Get_Key` / `Apply(ED_Map_Edit_Model, ED_Map_Op_Args)` → `ED_Map_Edit_Result`）· `ED_Map_Op_Type`（`Flatten`）· `ED_Map_Op_Args`（`Layer` / `Brush_Type` / `Center_X` / `Center_Y` / `Value`）· `ED_Map_Op_Registry`（`Get_Type_Key` / `Get(key)`）· 行为键 `flatten` · 测试 `ED_Map_Op_Tests` | Core（已确认 2026-12-22 · K131；`Cliff` / `Line` / `ED_Map_Point` / `Path` 已删——2026-12-25 莎裁） |

---

## 十五、CLI 地形渲染（K99 · 2026-12-25）· **已注释（2026-12-31 莎裁）**

> **状态：已注释（2026-12-31 莎裁）**——实验性功能，实测法线效果较差；代码注释保留（CLI 入口 + Core 六件 + 两测试），未来以结构化字符 / md ASCII 阵列方式重构该验证接口。

> 用途：给写地图的 agent 做快速验证——相机参数 → 地形 PNG（只画地形）；可选 `debug` 叠加全部 debug 线框。
> 边界：纯计算面（Core 零 Godot · CPU 光栅）· 不动内核 · 渲染只在 Core + CLI，GUI 渲染面不接入。

### 15.1 命令与参数

| 项 | 口径 |
|:--|:--|
| 命令 | `map-render <焦点X> <焦点Y> <距离> <偏航> <俯仰> <宽> <高> <输出路径> [debug] [数据目录]` |
| 相机五参 | `ED_Camera_State` 同口径（千分位定点 int · 先 `Clamp`）· 垂直 FOV 固定 75°（Godot Camera3D 缺省） |
| debug 开关 | 末位可选字面量 `debug`——出现 = 叠加 debug 五层线框；不出现 = 纯地形画面 |
| 退出码 | 0 成功 · 1 未就绪 / 渲染失败 / 写盘失败 · 2 参数错 |
| 回执 | 一行摘要：尺寸 / 相机 / debug 开关 / 输出路径 / 字节数 |

### 15.2 渲染口径（与 GUI 同坐标面）

| 项 | 值 | 来源 |
|:--|:--|:--|
| 世界单位 | 1 格 = 1 m · 地图中心 = 原点 · 高度 × `Height_Visual_Scale` 2 | 同 `EDG_World` |
| 地形色 | 每地形图集（4 × 4 · 512²）满铺片（mask = 15）的平均不透明色 | 同 `art-asset-spec.md` §八 图集 · `ED_Terrain_Color` |
| 高度可辨 | 明度系数 = 0.70 + 0.50 × (h − h_min)/(h_max − h_min)（现扫全图高度域 · Gouraud 插值） | 新定 |
| 背景 | 无地形处 alpha = 0（透明） | 新定 |
| 逐格 | 每格两三角形（p00,p10,p11 / p00,p11,p01）· 1/z 深度缓冲 | —— |
| debug 五层 | 地形网格（黄 · 抬 0.1 m）· 阻挡格（紫 · α 0.55 · 整格全阻挡合并）· 半径盘（蓝 · α 0.55）· 高度柱（米黄 · α 0.55 · 1 px 线）· 点击盒（红）——几何 / 常量同 `EDG_Debug_Shapes`；逐实例层只对 deco 实例；装饰物实例不画 | 同 GUI debug |
| PNG | 8 bit RGBA · 无隔行 · 过滤 0 · zlib（BCL `ZLibStream`）· `ED_Png_Writer` / `ED_Png_Reader` | 新定 |

### 15.3 命名（已确认 2026-12-25）

| 面 | 名 | 归属 |
|:--|:--|:--|
| CLI 命令 | `map-render` | Cli |
| 渲染器 | `ED_Map_Renderer`（`Render(map, entity_set?, deco_set?, camera, width, height, debug, assets_dir, io, out rgba, out error)` → `ED_Render_Result`） | Core |
| 结果码 | `ED_Render_Result`（`Render_OK` / `Render_Rejected` / `Render_Write_Failed`） | Core |
| PNG 写 / 读 | `ED_Png_Writer`（`Encode` / `Write`）· `ED_Png_Reader`（`Read`） | Core |
| 地形基色 | `ED_Terrain_Color`（`Build` / `Try_Get` / `Missing_Count`） | Core |
| debug 色 | `ED_Render_Colors`（`Block` / `Terrain_Grid` / `Radius` / `Height` / `Pick`） | Core |
| 图集定位 | `ED_Data_Locator.Find_Terrain_Assets_Dir(io)` | Core |

### 15.4 判据（`ED_Map_Renderer_Tests` · `ED_Png_Tests`）

- PNG 往返：`ED_Png_Writer.Encode` → `ED_Png_Reader.Read` 宽高 / 像素逐字节一致；非法尺寸即拒
- 地形色可辨：左半 grass 右半 rock 两种地形色像素同时出现；平地不透明像素 = 地形色 × 0.70
- 高度可辨：平地明色种数 1 · 斜坡（0..200000）> 1
- debug：开 debug 出现紫色阻挡格像素且与关 debug 有差异
- 透明背景：无地形处 alpha 0

---

## 十六、全局光照与地形受光（K162 · 2026-12-29）

> 定位：GUI 视口的最小受光——单方向主光 + 环境光（固定方向；昼夜对角度的影响后续再说）；CLI 地形渲染（§十五）不在此射程。

| 项 | 口径 |
|:--|:--|
| 场景节点 | `Main.tscn` 的 `EDG_World_Light`（DirectionalLight3D）· `EDG_World_Environment`（WorldEnvironment）· 运行期零建树 |
| 光照常量 | `EDG_World`：`Light_Pitch` −50 · `Light_Yaw` −30 · `Light_Energy` 1.0 · `Light_Color` 暖白 · `Ambient_Color` / `Ambient_Energy` 0.45 · `Background_Color` 深灰 · `Shadow_Distance_Factor` 1.5 · `Shadow_Min_Distance` 50（阴影最大距离 = 地图长边 × 1.5，下限 50 m） |
| 装配 | `EDG_World.Build_Lighting()`——`Configure` 内调用（每次世界重配重设一遍） |
| 地形法线 | 每顶点取所在格点坡度（`I_Map.Get_Vertex_Slope`）→ `N = normalize(−slope_x × Height_Visual_Scale / 1000, 1, −slope_y × Height_Visual_Scale / 1000)`（逻辑 Z-up → 引擎 Y-up）· 相邻格共用同一格点法线 → 顶点法线平滑 · 几何不动 |
| 受光面 | 地形贴图面 `PerPixel` · Roughness 1.0；装饰物（资产材质副本显式 `PerPixel` · 占位柱同）受光；debug 对照层（地形网格线 / 阻挡格 / 半径 / 高度 / 拾取盒 / 笔刷浮层 / hover）保持 `Unshaded` 且 `CastShadow = Off`（不在地形上投影——`EDG_World.Disable_Shadow`） |
| 高度回显 | `Rebuild_Map(Height)` 重建地形网格 + 地形贴图面（贴图面顶点由顶点高度派生——挖低后贴图随网格走） |
| 冒烟段 | `editor_smoke_terrain_lighting`——每 surface 带法线数组 · 法线单位且朝上 · 抽样核对 == 格点坡度公式 · 地形材质非 `Unshaded` · 主光（开阴影）与环境节点存在 · 九个对照层节点 `CastShadow = Off`；`editor_smoke_brush_apply` 段 7 断言高度层落盘后地形贴图面 AABB 顶跟随顶点高度 |


---

## 十七、镜头距离裁切（K150 · 2026-12-29）

> 定位：32 m 分块 + Godot 原生 `VisibilityRange`——相机可视区外不渲染、区内不缺。视锥由 Godot 按块 AABB 自动剔除；距离由 `GeometryInstance3D.VisibilityRangeEnd` 管。

| 项 | 口径 |
|:--|:--|
| 块网格 | `EDG_Chunk_Grid`——`Cells = 32`（块 = 32 格 = 32 m · 块号行主序 `cy × 块列数 + cx`）· `Get_Count_X` / `Get_Count_Y` 向上取整 · `Get_Box` 世界包围盒（Y 取 ±64 高度余量） |
| 参与层 | 地形贴图面 · 地形网格线 · 阻挡格 · 装饰物（四个容器节点下按块建子节点 `EDG_World_<层>_Chunk_<块号>`）；半径 / 高度 / 点击盒 / hover / 笔刷浮层暂不分块 |
| 分块法 | 全图先按原规则建一份，再按面片 / 线段中点所属块分桶（材质沿用同一份对象）；块边界对齐格线、无跨块面片 |
| 视锥 | Godot 按块 AABB 自动剔除——块 AABB 逐块收紧（装饰物 `MultiMesh.CustomAabb` 取块盒，不再用全图 `Build_Bounds`） |
| 距离 | `VisibilityRangeEnd = View_Distance`（`ED_Camera_State.View_Distance` · 绝对距离 · 默认 500 m · 钳 32–2000 m）· `VisibilityRangeBegin` 留 0；`View_Distance` 变更时 `EDG_World._Process` 重算并 `Apply_Visibility_Range` |
| 配置入口 | setting 窗口第 4 条「镜头裁剪距离：500 m」——默认值取 `ED_Camera_State.View_Distance_Default` |
| 层开关 | 容器 `Visible` 管祖先可见性（`Set_Debug_Layers` 不变）——与 `VisibilityRangeEnd` 取与 |
| 读面 | `Get_Chunk_Count` · `Get_Chunk_Box` · `Get_Chunk_Visible_Range` · `Apply_Visibility_Range` |
| 冒烟段 | `editor_smoke_chunk_cull`——块数 == 块网格口径 · 四个块层挂出块节点 · 每块 `VisibilityRangeEnd` == 当前可见距离 · 可见距离 == `View_Distance`（绝对距离）· 改 `View_Distance` 后再跑一帧见距离跟随 · 逐块包围盒面积和 == 地图面积 |