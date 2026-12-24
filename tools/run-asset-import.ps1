# run-asset-import.ps1 — Keel_Editor 资产导入（.glb / .png → .godot/imported）
#
# 用法（任意目录）：
#   pwsh tools/run-asset-import.ps1 -GodotConsole "C:\...\Godot_v4.7.2-stable_mono_win64_console.exe"
#   $env:GODOT_CONSOLE = "C:\...\..._console.exe"; pwsh tools/run-asset-import.ps1
#
# 判据（K151）：
#   导入段 —— `godot --headless --path Keel_Editor/Keel_Editor --import` 退出码 0 且输出无 ERROR
#   产物段 —— Assets/Props 下每件 .glb 的 .import 所指产物（.godot/imported/*.scn）存在
#   全绿退 0；任一红退 1 并逐条打印（不静默、不回落）。
# 解释器要求：PowerShell 7（pwsh）——同 run-editor-smoke.ps1。

param(
    [string]$GodotConsole = $env:GODOT_CONSOLE
)

$ErrorActionPreference = "Stop"

$repo_root = Split-Path -Parent $PSScriptRoot
$godot_project = Join-Path $repo_root "Keel_Editor\Keel_Editor"
$props_dir = Join-Path $godot_project "Assets\Props"

if ((Test-Path $godot_project) -eq $false) {
    throw "找不到编辑器工程：$godot_project"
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

# ---- 第 1 段：导入 ----
Write-Output "asset_import ｜ 导入开始"
$godot_output = & $GodotConsole --headless --path $godot_project --import 2>&1 | Out-String
$godot_code = $LASTEXITCODE
if ($godot_code -ne 0) {
    Fail "godot --import 退出码 $godot_code"
}
else {
    Ok "godot --import 退出码 0"
}
if ($godot_output.Contains("ERROR:") -eq $true) {
    Fail "godot 输出含 ERROR"
}
else {
    Ok "godot 输出无 ERROR"
}

# ---- 第 2 段：产物核对（每件 .glb → .import 的 path 所指引入产物） ----
Write-Output "asset_import ｜ 产物核对"
$models = @(Get-ChildItem -Path $props_dir -Filter "*.glb" -File)
if ($models.Count -eq 0) {
    Fail "Assets/Props 下无 .glb：$props_dir"
}
$product_count = 0
foreach ($model in $models) {
    $import_file = $model.FullName + ".import"
    if ((Test-Path $import_file) -eq $false) {
        Fail "$($model.Name) 缺 .import"
        continue
    }
    $import_text = Get-Content -Path $import_file -Raw -Encoding UTF8
    if ($import_text -match 'path="res://(?<rel>[^"]+)"') {
        $product_path = Join-Path $godot_project ($Matches['rel'] -replace "/", "\")
        if ((Test-Path $product_path) -eq $true) {
            $product_count = $product_count + 1
            Ok "$($model.Name) -> $($Matches['rel'])"
        }
        else {
            Fail "$($model.Name) 导入产物缺失：$($Matches['rel'])"
        }
    }
    else {
        Fail "$($model.Name) 的 .import 无 path"
    }
}

# ---- 汇总 ----
$verdict = "PASS"
if ($failures.Count -gt 0) {
    $verdict = "FAIL"
    for ($i = 0; $i -lt $failures.Count; $i = $i + 1) {
        Write-Output "  [red] $($failures[$i])"
    }
}
Write-Output "asset_import ｜ 模型 $($models.Count) ｜ 产物 $product_count ｜ 退出码 $godot_code ｜ $verdict"

if ($verdict -eq "PASS") {
    exit 0
}
exit 1
