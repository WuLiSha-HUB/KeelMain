# tools — 仓库脚本

| 工具 | 用途 |
|:--|:--|
| `publish-console.ps1` | 发布 Keel_Console 到 `public/console`（Release，每次清空重发） |
| `run-editor-smoke.ps1` | 编辑器双入口冒烟（CLI + Godot 两条路径逐条断言，全绿退 0） |

## publish-console.ps1

```powershell
pwsh tools/publish-console.ps1                    # Release（默认）
pwsh tools/publish-console.ps1 -Configuration Debug
```

产物落 `public/console/`（`public/` 不入库，`.gitignore` 已排除）；每次先清空目标目录再发布，故该目录恒为最新一份。

## run-editor-smoke.ps1

```powershell
pwsh tools/run-editor-smoke.ps1 -GodotConsole "C:\...\Godot_v4.7.2-stable_mono_win64_console.exe"
$env:GODOT_CONSOLE = "C:\...\..._console.exe"; pwsh tools/run-editor-smoke.ps1
```

一次跑齐两条入口：先 `dotnet build Keel_Editor.sln`（headless 沿用旧 DLL，改码后必须先构建），再走 CLI 路径（`load` 摘要须含「状态: 就绪」与指纹、`check` 须无 `[FAIL]`），最后走 Godot 路径（`--headless --editor-smoke` 须退出码 0 且摘要行 PASS）。逐条断言并输出 `editor_smoke ｜ 双入口 PASS/FAIL`，全绿退 0、任一红退 1 并逐条打印红项。

Godot 控制台路径不写死——由 `-GodotConsole` 或环境变量 `GODOT_CONSOLE` 提供，两者皆缺则明确报错退出（不猜路径）。

🔴 **解释器要求 PowerShell 7（`pwsh`）**——PS 5.1 会把 native stderr（Godot 的 WARNING 行）判成 `NativeCommandError` 并因 `$ErrorActionPreference = "Stop"` 中断；5.1 不作验证口径。
