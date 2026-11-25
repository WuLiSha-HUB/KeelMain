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

## 功能（2026-11-24）

| 面 | 内容 |
|:--|:--|
| 发现 | `KC_Discovery` 扫观测目录 + 心跳判活（阈值 3 s） |
| 连接 | `KC_Channel_Client` 命名管道短连接 + 响应块读取（哨兵 `__END__`） |
| 显示 | `KC_Main_Window` 左实例列表 / 右详情（Core）+ 日志；1 s 定时刷新 |
| 控制 | 工具栏「刷新 / 开 debug / 关 debug」 |
| CLI | `list`（列活实例）· `info <pid>`（拉内核参数快照）· `log <pid>`（拉日志缓冲） |

测试：`Keel_Console.Tests`（xunit.v3，4 用例——卡解析 / 缺 Pid / 扫描判活 / 通道客户端假服务端）。
