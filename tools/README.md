# tools — 仓库脚本

| 工具 | 用途 |
|:--|:--|
| `publish-console.ps1` | 发布 Keel_Console 到 `public/console`（Release，每次清空重发） |
| `run-editor-smoke.ps1` | 编辑器双入口冒烟（CLI + Godot 两条路径逐条断言，全绿退 0） |
| `run-editor-e2-check.ps1` | 编辑器 E2 验收判据实跑（K81——往返 / 坏包不落盘 / 整除 / check 全绿） |
| `run-editor-e4-check.ps1` | 编辑器 E4 地形编辑验收判据实跑（K125 阶段 2 `map-set` · K130 阶段 3 `map-brush` 采样边界 + 负例 · K136 阶段 4 `map-op` 平整化 + 负例） |
| `run-asset-import.ps1` | 资产导入（Godot `--import`）+ `Assets/Props` 下 GLB 导入产物核对（K151） |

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

## run-editor-e4-check.ps1

```powershell
pwsh tools/run-editor-e4-check.ps1                      # Debug（默认）
pwsh tools/run-editor-e4-check.ps1 -Configuration Debug
```

E4 地形编辑阶段 2 判据实跑（K125）——先 `dotnet build Keel_Editor.sln`，再在系统临时目录的副本上跑 CLI `map-set` 的六条判据（往返一致 · 邻槽位不动 · 文件长度不变 · 采样集确定性 · 越界拒绝出声计数 · 一次调用一次落盘），并断言退出码（0 / 1 / 2）与回执数字（拒绝 / 钳制）。仓库 `Data/` 只读不写入；工作副本 `$env:TEMP\keel_e4_<时间戳>` 跑完保留。全绿退 0、任一红退 1。GUI 面一笔落盘由 `run-editor-smoke.ps1` 的 `editor_smoke_brush_apply` 段承担（同一写面）。
阶段 3（K130）在 `stage3` 新副本上跑 CLI `map-brush` 的采样边界 + 负例（采样同集 13 点逐点对照 · 确定性 · 贴角出界跳过 6 点 · 三层最大下标合法边界 · 拒绝面五项 · 比对器内建负例），摘要行 `editor_e4_stage3`。
负例转红实跑（本轮记录）：`ED_Map_Brush.Get_Points` 圆形判 `>` 改 `>=` → 4 条 FAIL + exit 1 → 复原后全绿。
阶段 4（K136）在 `stage4` 新副本上跑 CLI `map-op` 的平整化 + 负例（造高度差 5000 → `flatten height circle_1` → 圈内 5 点 == 锚点 · 圈外不动 · 长度不变 · 回执字段 · 确定性 · 一次一落盘 · 拒绝面 2 · 参数错 4），摘要行 `editor_e4_stage4`。负例转红实跑：`Op_Flatten.Apply` 锚点改 0 → 平整化 FAIL（不符 5）+ exit 1 → 复原后全绿。

## run-asset-import.ps1

```powershell
pwsh tools/run-asset-import.ps1 -GodotConsole "C:\...\Godot_v4.7.2-stable_mono_win64_console.exe"
$env:GODOT_CONSOLE = "C:\...\..._console.exe"; pwsh tools/run-asset-import.ps1
```

资产导入（K151）——`godot --headless --path Keel_Editor/Keel_Editor --import`（GLB / 贴图 → `Keel_Editor/Keel_Editor/.godot/imported/`；`.import` 入库、导入产物不入库），再逐件核对 `Assets/Props` 下每件 `.glb` 的 `.import` 所指产物存在。摘要行 `asset_import ｜ 模型 N ｜ 产物 N ｜ 退出码 X ｜ PASS/FAIL`；全绿退 0、任一红退 1。换机 / 清 `.godot` 后跑一次即可复现导入态。
