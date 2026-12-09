# Keel

游戏运行期的**机制框架**——调度、命令、帧序、时间与随机源、日志、IO 这些与具体玩法无关的机制做成一份可复用的内核底座；单位、状态机、AVG 一类通用系统作为**可选装系统模块**平行演化；玩法语义与表现层全部留在各游戏项目内。

## 设计要点

| 项 | 内容 |
|:--|:--|
| **三实体分立** | Keel 生态（内核 + 系统模块）· 宿主（装配与驱动）· 外观层（表现与输入）——三者互不隶属 |
| **单程序集 + 目录分层** | 契约 / 运行环境 / 系统模块 / 内核本体同属 `Keel_Main` 一个程序集、一个命名空间，按目录分层（`Tree/` · `Runtime/` · `Systems/<系统>/` · `K_*.cs`）；分层靠目录与类前缀（`K_` 内核 · `KRT_` 运行环境 · `KSM_` / `KE_` 系统模块），由评审约束 |
| **hub 拓扑** | 系统模块挂在同一套内核契约上，模块之间不直接耦合；跨模块连接只在宿主装配层完成 |
| **与引擎无关** | `Keel_Main` / `Keel_Console` / `Keel_Editor_Core` 不引 GodotSharp，引擎知识只出现在外观层 `TG_View` 与编辑器 GUI 入口 |
| **离散可组装** | 内核一份 + 一组可选装的通用系统，被多个游戏项目按需组合 |
| **硬确定性** | 同输入 + 同帧序 = 同结果；内核运行数据只用 `bool` / `int` / `long` / `string`，浮点以 `long` 定点替代（缩放 1000、舍入截断） |
| **交付形态** | 现行 = 仓库内 `ProjectReference` 引 `Keel_Main` 一个工程；裸 dll 批次交付属**远期 F5**（触发器未到不执行） |
| **运行环境层** | 进程级 `I_Runtime`（会话工厂 + IO 服务）+ 每内核一个 `I_Session`——日志 / 帧落盘 / 观测 / 运行目录 / 类型注册表全在会话，内核只吃一个接口；内核构造 `K_Core(session, Core_Start)` |
| **键控创建与自持复原** | 单元由**类型键**创建（`Create_Cats(key)` 一族，经会话注册表取工厂）；复原输入只有快照——`#Units` 结构段按 key 重建、ID 水位块续发，块表随 `#Pack` 重建 |
| **唯一序列化格式** | 全体系一种格式——`#` 标题行 + `Key:Value`（半角冒号）+ `\|` 多值 + `#Keel` 版本头；内核只做规范输出，解析归 `Keel_Console` 与 `Keel_Editor_Core` |
| **单点文件 IO** | 一切文件访问经 `I_File_IO`（原子替换 / 坏档恢复 / 编码 / 失败出声一处实现），编辑器与宿主共用同一服务 |
| **观测面** | 内核输出三类规范串（Core Info / Space Info / 画面帧）与探针账本；console 扫观测目录发现实例、经命名管道拉取——内核不引任何呈现逻辑 |
| **编辑器是同源消费方** | 用真实数据链路（同一套格式解析器）验证内核，而非另写一份预览器 |

## 仓库结构

```
Keel_Main/          内核单体：唯一程序集 + Keel_Main.Tests
  └─ Keel_Main/
      ├─ Tree/            契约声明（接口 / 契约数据 / 枚举 / 格式常量）
      ├─ Runtime/         运行环境实现（会话 / 日志 / 帧落盘 / 观测 / 运行目录 / IO / 类型注册表 / 数据集装载）
      ├─ Systems/<系统>/  系统模块（SpaceMap / Entity …）
      └─ K_*.cs · Data_Space.cs  内核本体
Keel_Console/       独立观测工具（纯消费者，零 Keel 工程引用）+ Keel_Console.Tests
TG_Game/            TestGame 逻辑层（纯 C#；游戏本体 + 宿主基础 + 门面协议，引 Keel_Main 一个工程）
TG_View/            TestGame 外观层（Godot 工程；全仓引 GodotSharp 者之一，对 Keel 零依赖）
Keel_Editor/        编辑器（第一个消费方 · 三工程 + 测试）
  ├─ Keel_Editor_Core/      纯 C# 数据面：装载 / 校验 / 类型查询 / 编辑模型 / 写回（🔴 零 Godot）
  ├─ Keel_Editor_Cli/       控制台入口（Agent 面薄壳）
  ├─ Keel_Editor/           Godot GUI 入口（渲染 / 拾取 / 镜头 / 面板）
  └─ Keel_Editor_Core.Tests 数据面回归（xunit）
docs/               装配配置登记表与格式规范
tools/              仓库脚本（console 发布 / 编辑器双入口冒烟 / 吞吐基准）
public/             产物区（按批次分目录 · 不入库）
```

依赖方向：`TG_Game` 只引 `Keel_Main`；`TG_View` 只引 `TG_Game`（对 Keel 零依赖）；`Keel_Console` **零 Keel 工程引用**（纯消费者）；`Keel_Editor_Core` 引 `Keel_Main`（复用格式解析器），`Keel_Editor` / `Keel_Editor_Cli` 只引 Core。程序集边界只剩一条，分层方向由目录与评审约束：**内核不反向依赖系统模块**——内核不认识任何具体系统，只靠键控创建与数据块协作。

## 环境要求

| 项 | 版本 |
|:--|:--|
| .NET SDK | **10.0**（全工程目标框架 `net10.0`） |
| Godot（仅 `TG_View` 与 `Keel_Editor`） | **4.7.2-stable .NET** 版——工程用 `Godot.NET.Sdk/4.7.2`，构建时经 NuGet 还原 |
| 操作系统（开发/验收） | Windows x64 主；macOS 验收；SteamOS / Linux 走 Proton |

## 构建与验证

```powershell
dotnet build Keel_Main/Keel_Main.sln -c Release
dotnet build Keel_Console/Keel_Console.sln -c Release
dotnet build TG_Game/TG_Game.sln -c Release
dotnet build TG_View/TG_View.sln -c Release
dotnet build Keel_Editor/Keel_Editor.sln -c Release

dotnet test  Keel_Main/Keel_Main.Tests/Keel_Main.Tests.csproj
dotnet test  Keel_Console/Keel_Console.Tests/Keel_Console.Tests.csproj
dotnet test  Keel_Editor/Keel_Editor_Core.Tests/Keel_Editor_Core.Tests.csproj
```

改内核契约必带宿主两半与编辑器一起编译（签名传播面只在完整编译暴露）。端到端：

```powershell
# Godot 4.7.2-stable .NET 控制台可执行，仓库根执行
<godot-console-exe> --headless --path TG_View --tg-smoke
# 回放一次运行目录，打印终态包（与录制快照逐字节比对）
<godot-console-exe> --headless --path TG_View --tg-replay <运行目录绝对路径>
# 编辑器双入口冒烟（CLI 四命令 + Godot 界面），一次跑齐两组断言
pwsh tools/run-editor-smoke.ps1 -GodotConsole <godot-console-exe>
```

`Keel_Console` 发布到产物区（Release，每次清空重发）：

```powershell
powershell tools/publish-console.ps1
```

## 编辑器（第一个消费方）

`Keel_Editor` 用真实数据链路验证内核：装载同一份 `Data/` 三包、复用 `Runtime/` 的格式解析器，不写第二份预览器。分三阶段：

| 阶段 | 内容 | 状态 |
|:--|:--|:--|
| **E1** | 只读查看器：地形 / 装饰物渲染 · 镜头 · 格点拾取 · 类型面板 · debug 对照层 | 已验收 |
| **E2** | 编辑态：`deco` 放置 / 删除 / 移动 · 类型三表可编辑 · 两包写回 · 类型号水位维护 · 撤销 | 进行中（数据面与 CLI 已落，GUI 交互待接） |
| **E3** | 测试运行：编辑数据 → 同进程单内核 → 指定帧 → 回编辑 | 未启动 |

CLI 是 Agent 面，八条命令：

```powershell
dotnet run --project Keel_Editor/Keel_Editor_Cli -- load      # 装载摘要
dotnet run --project Keel_Editor/Keel_Editor_Cli -- list      # 按类别列类型
dotnet run --project Keel_Editor/Keel_Editor_Cli -- dump      # 导出实体数据集全文
dotnet run --project Keel_Editor/Keel_Editor_Cli -- check     # 十三条校验 + 内核调用门禁
dotnet run --project Keel_Editor/Keel_Editor_Cli -- save      # 保存两包
dotnet run --project Keel_Editor/Keel_Editor_Cli -- place <类型号> <x> <y> <z>
dotnet run --project Keel_Editor/Keel_Editor_Cli -- remove <实例序号>
dotnet run --project Keel_Editor/Keel_Editor_Cli -- move <实例序号> <x> <y> <z>
```

编辑器 **不构造内核实例**（`K_Core` / `Open_Session` / `Create_*` 在 E1 / E2 一律禁止，E3 才放开），门禁由 `cli check` 做源码扫描强制。设计正文 → [`docs/editor.md`](docs/editor.md)。

## 开发流程（契约先行）

**契约先行是编码纪律，不是程序集门槛**：能力先在契约上成形（`Tree/` 或系统模块自己的 public 面 + XML 注释），编译 0/0 后再写实现。发现要改契约就回契约设计，不在实现侧打补丁——契约是实现的来源，不是实现的镜像。

系统模块建在 `Systems/<系统>/`，类前缀单列，public 面即它的契约面，随 `Keel_Main` 同版本演进。写码前的命名须过命名闸门，新增指令号 / 数据块须先登记。流程正源 → 项目档案 `design-dev.md`。

## 版本

五个项目目录各自独立演进，版本在各自 `Directory.Build.props` 的单点 `Version`：

| 线 | 载体 |
|:--|:--|
| `Keel_Main` | 项目 `Version`——内核 + 运行环境 + **全部系统模块同版本**，一起发布、一起验收 |
| `Keel_Console` | 项目 `Version`——独立演进 |
| `TG_Game` | 项目 `Version`——独立演进（逻辑层：游戏本体 + 宿主基础 + 门面） |
| `TG_View` | 项目 `Version`——独立演进（外观层） |
| `Keel_Editor` | 项目 `Version`——独立演进（Core / Cli / GUI 同为工具线） |

运行期创建时校验内核协议 MAJOR 一致，不一致即拒（`Keel_Main` 现行程序集常量，协议串随版本头写入每一份落盘数据）。

## 装配配置登记表与格式规范

新增指令号或数据块时先登记——未登记的号不得使用，解码表缺失会让录像不可读。

| 文档 | 内容 |
|:--|:--|
| [`docs/members.md`](docs/members.md) | 系统模块登记册：结构定案 + 准入判据 + 模块规则 + 清单 |
| [`docs/members/`](docs/members) | 各通用系统的设计文档（实体服务 / 空间地图…） |
| [`docs/command-codes.md`](docs/command-codes.md) | 指令号段登记表——`Op` 的唯一解码表 |
| [`docs/data-blocks.md`](docs/data-blocks.md) | 数据块 ID 登记表——按区间分配、永不重用、类型长度一经登记不可改 |
| [`docs/data-set.md`](docs/data-set.md) | 数据集格式：类型表 + 参数表、多包叠加、两级下标、指纹 |
| [`docs/entity-set.md`](docs/entity-set.md) | 实体数据集格式：七类判据、三段结构、类型号规则、十三条校验 |
| [`docs/map-file.md`](docs/map-file.md) | 地图与装饰物文件格式：三层格点二进制 + 18 B 实例体 |
| [`docs/asset-spec.md`](docs/asset-spec.md) | 资产口径与占位几何：换算 / 锚点 / 朝向 / 缺失回落 |
| [`docs/editor.md`](docs/editor.md) · [`docs/editor-ui.md`](docs/editor-ui.md) | 编辑器工程形态与 E1 / E2 设计 · 界面定调 |

## 授权与归属

本仓库以 **Apache License 2.0** 授权——条款全文见 [`LICENSE`](LICENSE)。

分发本作品或包含本作品的分发物时，须依许可证第 4(d) 条一并呈现 [`NOTICE`](NOTICE) 中的归属声明。

| 行为 | 义务 |
|:--|:--|
| 产物中引用 Keel 并对外分发（含闭源商业分发） | 保留 NOTICE 归属声明 + 随附 LICENSE |
| 修改内核源码后再分发 | 另须在改动文件中显著声明「已修改」（§4(b)） |
| 仅在本地使用、不对外分发 | 不产生上述义务 |

已按 Apache License 2.0 取得的版本授权不可撤回；协议若在新版本收紧，仅对新版本生效。
