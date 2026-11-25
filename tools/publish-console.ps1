# publish-console.ps1 — 把 Keel_Console 的最新版本发布到 public/console
#
# 用法（任意目录）：
#   pwsh tools/publish-console.ps1
#   pwsh tools/publish-console.ps1 -Configuration Debug
#
# 说明：public/ 不入库（仓库根 .gitignore 已排除 /public/）；
#       每次先清空目标目录再重发——public/console 恒为最新一份。

param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

# 仓库根 = 本脚本目录（tools/）的上一级
$repo_root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo_root "Keel_Console\Keel_Console\Keel_Console.csproj"
$output = Join-Path $repo_root "public\console"

if ((Test-Path $project) -eq $false) {
    throw "找不到工程：$project"
}

if (Test-Path $output) {
    try {
        Remove-Item -Path $output -Recurse -Force -ErrorAction Stop
    }
    catch {
        throw "无法清空 $output——目标文件被占用（Keel_Console 可能正在运行）。请先关闭 Keel_Console 再发布。"
    }
}

dotnet publish $project -c $Configuration -o $output
if ($LASTEXITCODE -ne 0) {
    throw "发布失败——dotnet publish 退出码 $LASTEXITCODE"
}

$exe = Join-Path $output "Keel_Console.exe"
if ((Test-Path $exe) -eq $false) {
    throw "发布后未见可执行文件：$exe"
}

Write-Output "已发布 Keel_Console（$Configuration）→ $output"
