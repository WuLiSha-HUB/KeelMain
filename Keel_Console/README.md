# Keel_Console — 独立观测工具

Keel 自身的观测面：不引 Godot，与 Godot 测试宿主并列，是「KeelMain 不绑引擎」的第二个实证点。

**形态：GUI（WinForms）** —— 开发期工具，只在开发机（Windows）运行，不随游戏发布。
**定位：纯消费者** —— 零 Keel 工程引用；扫观测目录发现实例、连命名管道拉观测输出与日志。

## 工程入口

| 项 | 位置 |
|:--|:--|
| 解决方案 | `Keel_Console.sln`（双工程） |
| 编译工程 | `Keel_Console/Keel_Console.csproj`（`net10.0-windows` + `UseWindowsForms`） |
| 入口 | `Keel_Console/Keel_Console_App.cs`（无参 GUI / 有参 CLI） |
| 主窗口 | `Keel_Console/KC_Main_Window.cs`（`KC_` 前缀 = console 类命名约定） |
| 观测目录 | `<用户数据目录>/KeelGames/keel_obs/`（实例卡所在） |
| 观测通道 | 命名管道 `keel_obs_<pid>_<序号>`（协议 → `design-observation.md` §七） |

## 功能（K12 初版 2026-11-24 · K14 观测台重排 2026-11-25 · K26/K27 详情页三段 2026-11-27）

| 面 | 内容 |
|:--|:--|
| 发现 | `KC_Discovery` 扫观测目录 + 按本机进程表判活（Pid + 启动时刻，容差 2 s） |
| 连接 | `KC_Channel_Client` 命名管道短连接 + 响应块读取（哨兵 `#End`） |
| 概览页 | `KC_Home_Page` 上实例列表 / 下 console 自信息；1 s 定时刷新 |
| 详情页 | `KC_Detail_Page` 三段——Core 参数键值行 / Unit 表格 / Log 表格，各按内容增量更新 |
| Core 解析 | `KC_Core_Snapshot`——Core Info 规范串分三段落解析（版本头 / Core / Units） |
| Core 渲染 | `KC_Core_Panel`——键值行（版本头 + Core 各项 + Units 独立行），行只建一次、值变才改 |
| Unit 表格 | `KC_Unit_List_View`——四列 Type / UnitID / Name / TypeID；行级 diff（缺则建 / 多则删 / 错位重插） |
| Log 表格 | `KC_Log_List_View`——五列 Type / Frame / Time / From / Context；追加式（截头或切实例才重建） |
| Log 解析 | `KC_Log_Entry`——日志条目五段解析 |
| 控制 | 工具栏「刷新 / 开 debug / 关 debug」 |
| CLI | `list`（列活实例）· `info <pid>`（拉内核参数快照）· `log <pid>`（拉日志缓冲） |
| 格式常量 | `KC_Text`——console 侧自持的标题 / KV / 保留字符表（不引 Keel 工程，按先例复述；格式 → `design-persist.md`） |

测试：`Keel_Console.Tests`（xunit.v3，25 用例——卡解析 / 发现层 / 通道客户端 / Core 快照 / Log 条目等）。
