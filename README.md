# Keel

游戏运行期的**机制框架**——调度、命令、帧序、时间与随机源、日志、IO 这些与具体玩法无关的机制做成一份可复用的内核底座；单位、状态机、AVG 一类通用系统作为**可选装成员**平行演化；玩法语义与表现层全部留在各游戏项目内。

## 设计要点

| 项 | 内容 |
|:--|:--|
| **三实体分立** | Keel 生态（接口树 + 成员）· 宿主（装配与驱动）· 外观层（表现与输入）——三者互不隶属 |
| **协议面与实现面分离** | 内核契约全集在 `Keel_Tree`（零实现、零第三方依赖，只吃 BCL），实现在 `Keel_Main`；Main 的 public 面必须包含于 Tree 契约面 |
| **hub 拓扑** | 所有人挂在接口树上，成员之间零程序集引用；跨成员连接只存在于宿主装配 |
| **与引擎无关** | `Keel_Tree` / `Keel_Main` / `Keel_Console` 不引 GodotSharp，引擎知识只出现在测试宿主 |
| **离散可组装** | 内核一份 + 一组可选装的通用系统，被多个游戏项目按需组合 |
| **硬确定性** | 同输入 + 同帧序 = 同结果；内核运行数据只用 `bool` / `int` / `long` / `string`，浮点以 `long` 定点替代（缩放 1000、舍入截断） |
| **交付形态** | 编译为 dll 组落 `public/<批次>/`，消费项目以路径直引——目录带版本、文件名不带版本 |
| **运行环境层** | 进程级 `I_Runtime`（会话工厂）+ 每内核一个 `I_Session`——日志 / 帧落盘 / 观测 / 运行目录 / IO / 类型注册表全在会话，内核只吃一个接口；内核构造 `K_Core(session, Core_Start)` |
| **键控创建与自持复原** | 单元由**类型键**创建（`Create_Cats(key)` 一族，经会话注册表取工厂）；复原输入只有快照——`#Units` 结构段按 key 重建、ID 水位块续发，块表随 `#Pack` 重建 |
| **唯一序列化格式** | 全体系一种格式——`#` 标题行 + `Key:Value`（半角冒号）+ `\|` 多值 + `#Keel` 版本头；内核只做规范输出，解析归 `Keel_Console` |
| **观测面** | 内核输出三类规范串（Core Info / Space Info / 画面帧）与探针账本；console 扫观测目录发现实例、经命名管道拉取——内核不引任何呈现逻辑 |

## 仓库结构

```
Keel_Tree/        生态契约（接口 / 契约数据 / 枚举）——零实现、零第三方依赖
Keel_Runtime/     运行环境层（进程级 Runtime + 每内核一个 Session：日志 / 帧落盘 / 观测 / 运行目录 / IO / 类型注册表）
Keel_Main/        内核实现 + Keel_Main.Tests
Keel_Console/     独立观测工具（WinForms GUI + CLI；纯消费者，零 Keel 工程引用）
TG_Game/          TestGame 逻辑层（纯 C#；游戏本体 + 宿主基础 + 门面协议，引 Keel_Tree / Keel_Main / Keel_Runtime）
TG_View/          TestGame 外观层（Godot 工程；全仓唯一引 GodotSharp 者，对 Keel 零依赖）
docs/             装配配置登记表（成员 / 指令号 / 数据块）
tools/            仓库脚本（console 发布脚本）
public/           产物区（按批次分目录 · 不入库；`Keel_Console` 发布产物在 `public/console/`）
```

依赖方向：`Keel_Tree` 是全部工程的唯一上游；`Keel_Runtime` 与 `Keel_Main` 平级（`Tree ← Runtime ← Main`，Runtime 不得引 Main）。`Keel_<系统>/` 成员与 `Keel_Main` 平级，只引 Tree、零互相引用。`Keel_Console` **零 Keel 工程引用**（纯消费者）；`TG_Game` 引 Tree + Runtime + Main，`TG_View` 只引 `TG_Game`（对 Keel 零依赖）。

## 环境要求

| 项 | 版本 |
|:--|:--|
| .NET SDK | **10.0**（全工程目标框架 `net10.0`） |
| Godot（仅 `TG_View`） | **4.7-stable .NET** 版——工程用 `Godot.NET.Sdk/4.7.0`，构建时经 NuGet 还原 |
| 操作系统（开发/验收） | Windows x64 主；macOS 验收；SteamOS / Linux 走 Proton |

## 构建与验证

```powershell
dotnet build Keel_Tree/Keel_Tree.sln -c Release
dotnet build Keel_Runtime/Keel_Runtime.sln -c Release
dotnet build Keel_Main/Keel_Main.sln -c Release
dotnet build Keel_Console/Keel_Console.sln -c Release
dotnet build TG_Game/TG_Game.sln -c Release
dotnet build TG_View/TG_View.sln -c Release
dotnet test  Keel_Main/Keel_Main.Tests/Keel_Main.Tests.csproj
dotnet test  Keel_Console/Keel_Console.Tests/Keel_Console.Tests.csproj
```

改契约必带实现与宿主一起编译（跨项目签名变更只在完整编译触发）。宿主端到端：

```powershell
# Godot 4.7-stable .NET 控制台可执行，仓库根执行
<godot-console-exe> --headless --path TG_View --tg-smoke
# 回放一次运行目录，打印终态包（与录制快照逐字节比对）
<godot-console-exe> --headless --path TG_View --tg-replay <运行目录绝对路径>
```

`Keel_Console` 发布到产物区（Release，每次清空重发）：

```powershell
powershell tools/publish-console.ps1
```

## 开发流程（Tree 先行）

功能一律先在 `Keel_Tree` 上成形，再在各处实现——Tree 是实现的来源，不是实现的镜像。实现不得反向塑形 Tree：发现要改树就回契约设计，不在实现侧打补丁。成员不进 Tree：成员在自己程序集的 public 面上定义契约，任何变更都不触发 Tree 协议升版。

## 版本

| 线 | 载体 |
|:--|:--|
| `Keel_Tree`（协议版本） | Tree 程序集常量 + 文档头——兼容新增 MINOR、破坏性变更 MAJOR |
| `Keel_Main` | 项目 `Directory.Build.props` 的 `Version`——内部各模块同版本 |
| `Keel_Runtime` | 项目 `Version`——运行环境层独立演进（不得引 Keel_Main） |
| 各通用系统成员 | 成员项目 `Version` + 其契约程序集版本——与 Tree 协议解耦 |
| `Keel_Console` / `TG_Game` / `TG_View` | 各自 `Version`——独立演进 |

运行期启动校验 Tree 协议 MAJOR 一致，不一致即拒；成员装配时校验自己声明的协议区间，由宿主统一出声。

## 装配配置登记表

新增指令号或数据块时先登记——未登记的号不得使用，解码表缺失会让录像不可读。

| 文档 | 内容 |
|:--|:--|
| [`docs/members.md`](docs/members.md) | 成员登记册：清单 + 准入判据 + 兼容的 Tree 协议区间 |
| [`docs/command-codes.md`](docs/command-codes.md) | 指令号段登记表——`Op` 的唯一解码表 |
| [`docs/data-blocks.md`](docs/data-blocks.md) | 数据块 ID 登记表——按区间分配、永不重用、类型长度一经登记不可改 |

## 授权与归属

本仓库以 **Apache License 2.0** 授权——条款全文见 [`LICENSE`](LICENSE)。

分发本作品或包含本作品的分发物时，须依许可证第 4(d) 条一并呈现 [`NOTICE`](NOTICE) 中的归属声明。

| 行为 | 义务 |
|:--|:--|
| 产物中引用 Keel 并对外分发（含闭源商业分发） | 保留 NOTICE 归属声明 + 随附 LICENSE |
| 修改内核源码后再分发 | 另须在改动文件中显著声明「已修改」（§4(b)） |
| 仅在本地使用、不对外分发 | 不产生上述义务 |

已按 Apache License 2.0 取得的版本授权不可撤回；协议若在新版本收紧，仅对新版本生效。
