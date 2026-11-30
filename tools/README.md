# tools — 仓库脚本

| 工具 | 用途 |
|:--|:--|
| `publish-console.ps1` | 发布 Keel_Console 到 `public/console`（Release，每次清空重发） |

## publish-console.ps1

```powershell
pwsh tools/publish-console.ps1                    # Release（默认）
pwsh tools/publish-console.ps1 -Configuration Debug
```

产物落 `public/console/`（`public/` 不入库，`.gitignore` 已排除）；每次先清空目标目录再发布，故该目录恒为最新一份。
