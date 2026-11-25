# tools — 仓库脚本与基准

| 工具 | 用途 |
|:--|:--|
| `keel-bench/` | 纯内核吞吐基准——推满帧池后 `Dispose` 排空，测各装配档的帧/秒 |
| `publish-console.ps1` | 发布 Keel_Console 到 `public/console`（Release，每次清空重发） |

## keel-bench

```bash
dotnet run --project tools/keel-bench/keel-bench.csproj -c Release
```

五档场景，每档 20 万帧，首轮热身、次轮取结果：

| 场景 | 装配 | 首次实测（2026-11-24 · 20 逻辑核 · .NET 10.0.12） |
|:--|:--|:--|
| `empty` | 无单元、空帧（纯调度开销） | 392–417 万帧/秒 |
| `one_cats` | 1 个 cats | 409–420 万 |
| `four_kinds` | state + modal + dogs + cats 各 1 | 374–382 万 |
| `three_slots` | 每帧 3 槽全满（3 次指令派发） | 285–296 万 |
| `three_slots_probe` | 3 槽 + 每帧一条探针 | 66–96 万（**波动大 ±30%**——每帧拼串分配，受 GC 影响；不作稳定性判据） |

**读数注意：** 未登记系统段的指令会走「出声 + 跳过」分支，`Trace` 日志开销可达两个数量级——压测前必须注册对应的空处理者，否则测的是日志不是内核。

**归档值不代表平台下限**：低端机 / 单核环境需重测。真遇主线程饥饿先调内核线程优先级，不是加帧数配额（见 `design-tick.md` §6.2）。

## publish-console.ps1

```powershell
pwsh tools/publish-console.ps1                    # Release（默认）
pwsh tools/publish-console.ps1 -Configuration Debug
```

产物落 `public/console/`（`public/` 不入库，`.gitignore` 已排除）；每次先清空目标目录再发布，故该目录恒为最新一份。
