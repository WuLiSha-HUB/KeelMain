# run-editor-e2-check.ps1 — 编辑器 E2 验收判据实跑（K81）
#
# 用法（任意目录）：
#   pwsh tools/run-editor-e2-check.ps1 [-Configuration Debug]
#
# 判据来源：docs/editor.md §13.9（须能变红）。六条里本脚本承担四条真机判据，
# 另两条由单元测试承担（`ED_Edit_Model_Tests`：类型号不复用 / 空栈撤销被拒）。
#
#   判据 1 往返一致 —— 保存 → 重装 → dump 与保存前逐行相等（内建负例：改一位须不等）
#   判据 3 坏包不落盘 —— 装载期即坏的包：save 退 1，两文件 SHA256 前后不变
#   判据 4 实例体整除 —— deco 文件字节数 % 18 == 0（内建反例：截断 1 字节须余数非 0）
#   判据 5 保存后 check 全绿 —— cli check 退 0 且无 [FAIL]（内建反例：坏包 check 须退 1）
#
# 🔴 全部动作在系统临时目录的副本上做——仓库 `Data/` 只读，不写入。
# 工作副本（`$env:TEMP\keel_e2_<时间戳>`）跑完保留供复查；确认后可手动清理。
# 退出码：全绿 0；任一红 1，失败项逐条打印。

param(
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"

$repo_root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repo_root "Keel_Editor\Keel_Editor.sln"
$cli_exe = Join-Path $repo_root "Keel_Editor\Keel_Editor_Cli\bin\$Configuration\net10.0\Keel_Editor_Cli.exe"
$source_data = Join-Path $repo_root "Data"

if ((Test-Path $solution) -eq $false) {
    throw "找不到解决方案：$solution"
}
if ((Test-Path $source_data) -eq $false) {
    throw "找不到基准数据目录：$source_data"
}

$failures = New-Object System.Collections.ArrayList

function Fail([string]$message) {
    $null = $failures.Add($message)
    Write-Output "  [FAIL] $message"
}

function Ok([string]$message) {
    Write-Output "  [OK] $message"
}

function Copy_Data([string]$target) {
    if ((Test-Path $target) -eq $true) {
        Remove-Item $target -Recurse -Force
    }
    $null = New-Item -ItemType Directory -Path $target
    Copy-Item (Join-Path $source_data "*") $target -Force
}

function Invoke_Cli([string]$data_dir, [string[]]$cli_args) {
    $output = & $cli_exe @cli_args $data_dir 2>&1 | Out-String
    $code = $LASTEXITCODE
    return [pscustomobject]@{ Code = $code; Text = $output }
}

# 实例体长度 = `#Binary` 行之后的字节数（文件头是 ASCII 文本，字符索引与字节索引一致）
function Get_Binary_Body_Length([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    $marker = $text.IndexOf("#Binary")
    if ($marker -lt 0) {
        return -1
    }
    $line_end = $text.IndexOf("`n", $marker)
    if ($line_end -lt 0) {
        return -1
    }
    return $bytes.Length - ($line_end + 1)
}

# ---- 第 1 段：构建 ----
Write-Output "editor_e2 ｜ 构建开始 ｜ 配置 $Configuration"
dotnet build $solution -c $Configuration -v quiet -nologo
if ($LASTEXITCODE -ne 0) {
    Write-Output "editor_e2 ｜ FAIL ｜ 构建未通过 ｜ dotnet build 退出码 $LASTEXITCODE"
    exit 1
}
Write-Output "editor_e2 ｜ 构建完成"

# ---- 第 2 段：工作副本 ----
$stamp = Get-Date -Format "yyyyMMddHHmmss"
$work_root = Join-Path $env:TEMP ("keel_e2_" + $stamp)
$work_data = Join-Path $work_root "Data"
$bad_data = Join-Path $work_root "Bad"
Copy_Data $work_data
Copy_Data $bad_data
Write-Output "editor_e2 ｜ 工作副本 $work_root"

$entity_file = Join-Path $work_data "entity_base.txt"
$deco_file = Join-Path $work_data "deco_base.bin"
$bad_deco_file = Join-Path $bad_data "deco_base.bin"

# ---- 判据 4 前置：原始实例体整除 ----
$body_before = Get_Binary_Body_Length $deco_file
if ($body_before -lt 0) {
    Fail "原始 deco 缺 #Binary 段（基准数据已坏）"
}
elseif (($body_before % 18) -ne 0) {
    Fail "原始实例体 $body_before 字节不被 18 整除（基准数据已坏）"
}
else {
    Ok "原始实例体 $body_before 字节 % 18 == 0"
}

# ---- 判据 1 前置：保存前 dump 基线 + deco 类型号 ----
$dump_before = Invoke_Cli $work_data @("dump")
if ($dump_before.Code -ne 0) {
    Fail "保存前 dump 退出码 $($dump_before.Code)"
}
else {
    Ok "保存前 dump 退出码 0"
}
$deco_type = 0
foreach ($line in ($dump_before.Text -split "`n")) {
    if ($line -match "^(\d+):[^|]*\|deco\|") {
        $deco_type = [int]$Matches[1]
        break
    }
}
if ($deco_type -le 0) {
    Fail "dump 里找不到 deco 类型号（无法做编辑往返）"
}
else {
    Ok "deco 类型号 $deco_type"
}

# ---- 判据 1：编辑 → 保存 → 重装往返 ----
# 正向证据先行：place 一条新实例，落盘后重装必须看得见（行数 +1 且 deco 体长 +18）
$instances_before = [int]($body_before / 18)
$new_index = $instances_before
$hash_before = (Get-FileHash $deco_file -Algorithm SHA256).Hash
$place_result = Invoke_Cli $work_data @("place", $deco_type.ToString(), "5000", "5000", "0")
if ($place_result.Code -ne 0) {
    Fail "place 退出码 $($place_result.Code) ｜ $($place_result.Text.Trim())"
}
else {
    Ok "place 退 0（类型 $deco_type · 格中心 5000,5000）"
}
$save_result = Invoke_Cli $work_data @("save")
if ($save_result.Code -ne 0) {
    Fail "place 后 save 退出码 $($save_result.Code) ｜ $($save_result.Text.Trim())"
}
else {
    Ok "place 后 save 退 0"
}
$hash_after_place = (Get-FileHash $deco_file -Algorithm SHA256).Hash
if ($hash_before -eq $hash_after_place) {
    Fail "place + save 后 deco 文件字节未变（写盘未生效）"
}
else {
    Ok "place + save 后 deco SHA256 改变（写盘生效）"
}
$body_after_place = Get_Binary_Body_Length $deco_file
if ($body_after_place -ne ($body_before + 18)) {
    Fail "重装后实例体 $body_after_place 字节，期望 $($body_before + 18)（+1 实例）"
}
else {
    Ok "重装后实例体 $body_after_place 字节（原 $body_before + 18）"
}

# 反向证据：撤销这次编辑（remove 末位）→ save → 重装 dump 必须回到基线
$remove_result = Invoke_Cli $work_data @("remove", $new_index.ToString())
if ($remove_result.Code -ne 0) {
    Fail "remove 退出码 $($remove_result.Code) ｜ $($remove_result.Text.Trim())"
}
else {
    Ok "remove 退 0（序号 $new_index）"
}
$save_back = Invoke_Cli $work_data @("save")
if ($save_back.Code -ne 0) {
    Fail "回退 save 退出码 $($save_back.Code) ｜ $($save_back.Text.Trim())"
}
else {
    Ok "回退 save 退 0"
}
$dump_after = Invoke_Cli $work_data @("dump")
if ($dump_after.Code -ne 0) {
    Fail "保存后 dump 退出码 $($dump_after.Code)"
}
else {
    Ok "保存后 dump 退出码 0"
}
if ($dump_before.Text -ne $dump_after.Text) {
    $before_lines = $dump_before.Text -split "`n"
    $after_lines = $dump_after.Text -split "`n"
    $diff_line = 0
    $limit = [Math]::Min($before_lines.Count, $after_lines.Count)
    for ($i = 0; $i -lt $limit; $i = $i + 1) {
        if ($before_lines[$i] -ne $after_lines[$i]) {
            $diff_line = $i + 1
            break
        }
    }
    Fail "往返 dump 不相等 ｜ 首个差异行 $diff_line ｜ 行数 $($before_lines.Count)/$($after_lines.Count)"
}
else {
    Ok "往返一致：编辑并回退后，重装 dump 与基线逐行相等"
}

# 判据 1 内建负例：改一位后比对必须不等（证明比对本身有分辨力）
$tampered = $dump_after.Text
if ($tampered.Length -gt 0) {
    $replacement = "#"
    if ($tampered.Substring(0, 1) -eq "#") {
        $replacement = "X"
    }
    $tampered = $replacement + $tampered.Substring(1)
}
if ($tampered -eq $dump_after.Text) {
    Fail "负例构造失败：改首字符后文本未变"
}
else {
    Ok "往返判据负例：改一位后比对转不等（判据可红）"
}

# ---- 判据 4：保存后实例体整除 ----
$body_after = Get_Binary_Body_Length $deco_file
if ($body_after -lt 0) {
    Fail "保存后 deco 缺 #Binary 段"
}
elseif (($body_after % 18) -ne 0) {
    Fail "保存后实例体 $body_after 字节不被 18 整除"
}
else {
    Ok "保存后实例体 $body_after 字节 % 18 == 0 ｜ 实例 $($body_after / 18)"
}

# ---- 判据 5：保存后 check 全绿 ----
$check_result = Invoke_Cli $work_data @("check")
if ($check_result.Code -ne 0) {
    Fail "保存后 check 退出码 $($check_result.Code)"
}
else {
    Ok "保存后 check 退出码 0"
}
if ($check_result.Text.Contains("[FAIL]") -eq $true) {
    Fail "保存后 check 输出含 [FAIL]"
}
else {
    Ok "保存后 check 无 [FAIL]"
}

# ---- 判据 3：坏包不落盘 ----
# 坏包 = deco 字节数不被 18 整除（装载期即拒）
# 实例体为空时截断会切进文件头（坏包变成缺 #Binary 段）——此时改为尾部追加 1 字节
$bad_body = Get_Binary_Body_Length $bad_deco_file
if ($bad_body -le 0) {
    $bad_stream = [System.IO.File]::Open($bad_deco_file, [System.IO.FileMode]::Append, [System.IO.FileAccess]::Write)
    $bad_stream.WriteByte(0)
    $bad_stream.Close()
}
else {
    $bad_stream = [System.IO.File]::Open($bad_deco_file, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite)
    $bad_stream.SetLength($bad_stream.Length - 1)
    $bad_stream.Close()
}
$bad_size = Get_Binary_Body_Length $bad_deco_file
if ($bad_size -lt 0) {
    Fail "坏包构造失败：缺 #Binary 段"
}
elseif (($bad_size % 18) -eq 0) {
    Fail "坏包构造失败：截断后实例体仍被 18 整除（$bad_size）"
}
else {
    Ok "坏包构造：实例体 $bad_size 字节 余 $($bad_size % 18)（判据 4 反例成立）"
}

$bad_entity_hash_before = (Get-FileHash (Join-Path $bad_data "entity_base.txt") -Algorithm SHA256).Hash
$bad_deco_hash_before = (Get-FileHash $bad_deco_file -Algorithm SHA256).Hash

$bad_save = Invoke_Cli $bad_data @("save")
if ($bad_save.Code -eq 0) {
    Fail "坏包 save 竟然退 0（应被拒）"
}
else {
    Ok "坏包 save 退 $($bad_save.Code)（被拒）"
}

$bad_entity_hash_after = (Get-FileHash (Join-Path $bad_data "entity_base.txt") -Algorithm SHA256).Hash
$bad_deco_hash_after = (Get-FileHash $bad_deco_file -Algorithm SHA256).Hash
if ($bad_entity_hash_before -ne $bad_entity_hash_after) {
    Fail "坏包 save 后实体数据集字节变了（落盘污染）"
}
else {
    Ok "坏包 save 后实体数据集 SHA256 不变"
}
if ($bad_deco_hash_before -ne $bad_deco_hash_after) {
    Fail "坏包 save 后装饰物字节变了（落盘污染）"
}
else {
    Ok "坏包 save 后装饰物 SHA256 不变"
}

$bad_check = Invoke_Cli $bad_data @("check")
if ($bad_check.Code -eq 0) {
    Fail "坏包 check 竟然退 0（应报红）"
}
else {
    Ok "坏包 check 退 $($bad_check.Code)（判据 5 反例成立）"
}

# ---- 汇总 ----
$verdict = "PASS"
if ($failures.Count -gt 0) {
    $verdict = "FAIL"
    for ($i = 0; $i -lt $failures.Count; $i = $i + 1) {
        Write-Output "  [red] $($failures[$i])"
    }
}
Write-Output "editor_e2 ｜ 往返 / 坏包不落盘 / 整除 / check 全绿 $verdict ｜ 工作副本 $work_root"

if ($verdict -eq "PASS") {
    exit 0
}
exit 1
