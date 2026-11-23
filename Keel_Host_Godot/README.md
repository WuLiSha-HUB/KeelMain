# Keel_Host_Godot — 测试宿主

Godot 工程形态的测试宿主，是两个宿主对照实证之一：同一份 KeelMain dll，在引 GodotSharp 的宿主与不引 Godot 的观测工具里行为一致。

**状态：骨架已立（2026-10-29）—— 工程可编译、可启动；尚未挂任何 Keel 侧代码（等装配入口形态定案）。**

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
