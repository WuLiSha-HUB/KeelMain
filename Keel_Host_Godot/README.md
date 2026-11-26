# Keel_Host_Godot — 测试宿主

Godot 工程形态的测试宿主，是两个宿主对照实证之一：同一份 KeelMain dll，在引 GodotSharp 的宿主与不引 Godot 的观测工具里行为一致。

**状态：选单四步已落 + UI 按游戏形态重做（2026-11-24）—— 场景全落 `Main.tscn`（1920×1080 显式摆位）、`Themes/KeelTheme.tres` 主题化、三面板分层（主菜单 / 列表 / 信息遮罩窗口），信息页滑动 5 秒全程；2026-11-25 随帧契约变更扩至 8 事件槽 + 每玩家 2 轴区，输入暂存与命令路由同步重写（演示指令 `Owner` 改 0 = 1 号玩家）；2026-11-26 序列化格式全链落地，`Host_Frame_Reader` 按新格式解析（`#` 标题 + 半角冒号）。**

## 选单演示（宿主自带演示成员，不进成员登记册）

| 成员 | 名字 | 说明 |
|:--|:--|:--|
| 帧泵 | `Host_Frame_Pump` | 固定 16 ms；慢帧不跳，单次最多补 8 帧 |
| 输入暂存 | `Host_Input_Buffer` | AB 双缓冲；事件槽按到达序装填（满则丢弃计数）；轴按 `Owner × 2` 覆盖写入 |
| 命令路由 | `Host_Command_Router` | 系统段 2；四条指令 → 控制面动作 |
| 画面帧解析 | `Host_Frame_Reader` | 串 → 段落 / 键值；只解析不编排 |
| 主菜单态 | `Main_Menu_State` | `state.main_menu` |
| 测试列表态 | `Test_List_State` | `state.test_list`；条目住 `Block_Test_Items`，8 格固定槽位 |
| 人员信息模态 | `Info_Modal` | `modal.info`；滚动 5 秒到底自行出栈 |
| 号段单点 | `Data_Ids` | 指令号 / 块 ID / 系统段 / 槽位数 |
| 场景 | `scenes/Main.tscn` | 1920×1080 · 显式锚点 · 零 BoxContainer |
| 主题 | `Themes/KeelTheme.tres` | 三态按钮 + 面板样式 + 字号色板 |
| 入口 | `Main.cs` | 装配 + `_Process` 驱动 + 画面帧驱动显隐 + 关闭链 |

**headless 冒烟：** `--headless --keel-smoke` · **窗口截图：** `--keel-smoke --keel-shot`

验收实录（2026-11-24）：`main_menu` → `test_list` → `main_menu` → `modal.info scroll=0..7`（每 39 帧一档，全程 4.99 s）→ `info=False`，退出码 0；三态截图目视通过。

## 工程入口

| 项 | 位置 |
|:--|:--|
| 引擎 | Godot 4.7-stable .NET（`mono_win64`）· 编辑器 `C:\Users\ASUS\Desktop\Work\Godot\Godot_v4.7-stable_mono_win64\`（验收走 `_console.exe`） |
| 引擎工程 | `project.godot`（`config/features` = 4.7 / C# / Forward Plus） |
| 解决方案 | `Keel_Host_Godot.sln` |
| 编译工程 | `Keel_Host_Godot.csproj`（`Godot.NET.Sdk/4.7.0`） |
| 主场景 | `scenes/Main.tscn` |
| 引用 | `Keel_Tree`（编程面）+ `Keel_Main`（装配用，仅限宿主入口文件）——装配形态见 project.md 待决 1 |

## TFM 实测结论（project.md 待决 0 已解）

| 链路 | 结论 |
|:--|:--|
| 编译 | `Godot.NET.Sdk/4.7.0` + `net10.0` → 0 错误 / 0 警告 |
| 运行（headless） | 程序集装配成功，脚本内实测 `RuntimeInformation.FrameworkDescription` = `.NET 10.0.12` |
| 运行（窗口 · Vulkan Forward+） | 同上，渲染初始化正常 |
| 编辑器构建 | `-e --headless --build-solutions --quit` → `dotnet_build_project` DONE |

**结论：Godot 4.7 吃 `net10.0`，Keel 的 TFM 定案不降版本。**

## 推进约束

1. **工程由编辑器认可，不靠手写妄想**——本骨架的文件为手写，但每条都经编辑器 `first_scan_filesystem` + `dotnet_build_project` 实跑验证；后续改 `.tscn` / `project.godot` 仍须跑一次引擎确认。
2. **`.godot/` 不入库**（仓库根 `.gitignore` 已忽略），`*.uid` / `*.import` 入库。
3. 首次拉干净克隆须先跑一次 `-e --headless --build-solutions --quit`，否则 C# 脚本类注册缺失。
