# run-editor-smoke.ps1 — 编辑器双入口冒烟（CLI + Godot 两条路径）
#
# 用法（任意目录）：
#   pwsh tools/run-editor-smoke.ps1 -GodotConsole "C:\...\Godot_v4.7.2-stable_mono_win64_console.exe"
#   $env:GODOT_CONSOLE = "C:\...\..._console.exe"; pwsh tools/run-editor-smoke.ps1
#
# 判据（分层判据 · docs/editor-ui.md §十二 · K98）：
#   CLI 路径   —— `load` 退出码 0 且摘要行含「状态: 就绪」与指纹；`check` 退出码 0 且无 [FAIL]
#   Godot 路径 —— `--editor-smoke`（headless 装配层）退出码 0 且摘要行含 PASS · `editor_smoke_assembly` 行含 PASS
#   真机探针   —— `--editor-probe`（非 headless）退出码 0 且 `editor_probe` 行含 PASS
#   各段全绿退 0；任一红退 1，失败项逐条打印（不静默、不回落）。
#
# 顺序固定：先 dotnet build 再跑——headless 沿用旧 DLL，新代码一次不生效（Godot/exp §5.1）。
# Godot 控制台路径不写死：由 -GodotConsole 或环境变量 GODOT_CONSOLE 提供，缺则明确报错退出。
# 解释器要求：PowerShell 7（pwsh）——PS 5.1 会把 native stderr（Godot WARNING）判成 NativeCommandError 中断。

param(
    [string]$Configuration = "Debug",
    [string]$GodotConsole = $env:GODOT_CONSOLE
)

$ErrorActionPreference = "Stop"

# 仓库根 = 本脚本目录（tools/）的上一级
$repo_root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repo_root "Keel_Editor\Keel_Editor.sln"
$cli_exe = Join-Path $repo_root "Keel_Editor\Keel_Editor_Cli\bin\$Configuration\net10.0\Keel_Editor_Cli.exe"
$godot_project = Join-Path $repo_root "Keel_Editor\Keel_Editor"

if ((Test-Path $solution) -eq $false) {
    throw "找不到解决方案：$solution"
}
if ([string]::IsNullOrEmpty($GodotConsole) -eq $true) {
    throw "未指定 Godot 控制台——请传 -GodotConsole 或设置 GODOT_CONSOLE 环境变量"
}
if ((Test-Path $GodotConsole) -eq $false) {
    throw "Godot 控制台不存在：$GodotConsole"
}

$failures = New-Object System.Collections.ArrayList

function Fail([string]$message) {
    $null = $failures.Add($message)
    Write-Output "  [FAIL] $message"
}

function Ok([string]$message) {
    Write-Output "  [OK] $message"
}

# ---- 第 1 段：构建 ----
Write-Output "editor_smoke ｜ 构建开始 ｜ 配置 $Configuration"
dotnet build $solution -c $Configuration -v quiet -nologo
if ($LASTEXITCODE -ne 0) {
    Write-Output "editor_smoke ｜ 双入口 FAIL ｜ 构建未通过 ｜ dotnet build 退出码 $LASTEXITCODE"
    exit 1
}
Write-Output "editor_smoke ｜ 构建完成"

# ---- 第 2 段：CLI 路径 ----
Write-Output "editor_smoke ｜ CLI 路径"
$load_output = & $cli_exe load 2>&1 | Out-String
$load_code = $LASTEXITCODE
if ($load_code -ne 0) {
    Fail "cli load 退出码 $load_code"
}
else {
    Ok "cli load 退出码 0"
}
if ($load_output.Contains("状态: 就绪") -eq $false) {
    Fail "cli load 摘要行缺「状态: 就绪」"
}
else {
    Ok "cli load 摘要行 状态: 就绪"
}
if ($load_output.Contains("指纹 ") -eq $false) {
    Fail "cli load 摘要行缺指纹"
}
else {
    Ok "cli load 摘要行 指纹"
}

$check_output = & $cli_exe check 2>&1 | Out-String
$check_code = $LASTEXITCODE
if ($check_code -ne 0) {
    Fail "cli check 退出码 $check_code"
}
else {
    Ok "cli check 退出码 0"
}
if ($check_output.Contains("[FAIL]") -eq $true) {
    Fail "cli check 输出含 [FAIL]"
}
else {
    Ok "cli check 无 [FAIL]"
}

# ---- 第 3 段：Godot 路径 ----
Write-Output "editor_smoke ｜ Godot 路径"
$godot_output = & $GodotConsole --headless --path $godot_project -- --editor-smoke 2>&1 | Out-String
$godot_code = $LASTEXITCODE
if ($godot_code -ne 0) {
    Fail "godot --editor-smoke 退出码 $godot_code"
}
else {
    Ok "godot --editor-smoke 退出码 0"
}
if ($godot_output.Contains("editor_smoke") -eq $false) {
    Fail "godot 输出无 editor_smoke 摘要行"
}
else {
    Ok "godot 输出 editor_smoke 摘要行"
}
if ($godot_output.Contains("PASS") -eq $false) {
    Fail "godot 摘要行不含 PASS"
}
else {
    Ok "godot 摘要行 PASS"
}
if ($godot_output.Contains("editor_smoke_assembly") -eq $false) {
    Fail "godot 输出无 editor_smoke_assembly 摘要行"
}
else {
    Ok "godot 输出 editor_smoke_assembly 摘要行"
}
if ($godot_output -match "editor_smoke_assembly ｜.*PASS") {
    Ok "装配摘要行 PASS"
}
else {
    Fail "装配摘要行非 PASS"
}
if ($godot_output.Contains("ERROR") -eq $true) {
    Fail "godot 输出含 ERROR"
}
else {
    Ok "godot 无 ERROR"
}

# ---- 第 4 段：真机探针（非 headless——is_embedded 与窗口 id 只在真机可判） ----
Write-Output "editor_smoke ｜ 真机探针"
$probe_output = & $GodotConsole --path $godot_project -- --editor-probe 2>&1 | Out-String
$probe_code = $LASTEXITCODE
if ($probe_code -ne 0) {
    Fail "godot --editor-probe 退出码 $probe_code"
}
else {
    Ok "godot --editor-probe 退出码 0"
}
if ($probe_output.Contains("editor_probe") -eq $false) {
    Fail "godot 输出无 editor_probe 摘要行"
}
else {
    Ok "godot 输出 editor_probe 摘要行"
}
if ($probe_output.Contains("PASS") -eq $false) {
    Fail "探针摘要行不含 PASS"
}
else {
    Ok "探针摘要行 PASS"
}
if ($probe_output.Contains("ERROR") -eq $true) {
    Fail "探针输出含 ERROR"
}
else {
    Ok "探针无 ERROR"
}

# ---- 汇总 ----
$verdict = "PASS"
if ($failures.Count -gt 0) {
    $verdict = "FAIL"
    for ($i = 0; $i -lt $failures.Count; $i = $i + 1) {
        Write-Output "  [red] $($failures[$i])"
    }
}
Write-Output "editor_smoke ｜ 双入口 $verdict ｜ CLI load $load_code / check $check_code ｜ Godot $godot_code ｜ 探针 $probe_code ｜ 配置 $Configuration"

if ($verdict -eq "PASS") {
    exit 0
}
exit 1
