# run-editor-e4-check.ps1 — 编辑器 E4 地形编辑验收判据实跑（阶段 2 · K125 · 阶段 3 · K130 · 阶段 4 · K136）
#
# 用法（任意目录）：
#   pwsh tools/run-editor-e4-check.ps1 [-Configuration Debug]
#
# 判据来源：docs/editor.md §14.7（六条 · 须能变红）· §14.8 阶段 2 出口（GUI 与 CLI 各刷一笔往返一致）
#
#   判据 1 往返一致 —— map-set 写回 → 重装读出值与写入一致（terrain / pass / height 三层各一条）
#   判据 2 邻槽位不动 —— 只动目标槽位：同字节另一半与邻位字节原样（三层）
#   判据 3 文件长度不变 —— 写前写后字节数相等
#   判据 4 采样集确定性 —— 同一命令两次执行字节相同（A→B→A 回同哈希）
#   判据 5 越界拒绝并出声计数 —— 图外 / 值域外退 1 + 出声、哈希不变；高度越界钳制计数
#   判据 6 一次调用一次落盘 —— 连续 3 次调用 → 每次字节均变
#   退出码面 —— 参数不足 / 未知层退 2 · 成功退 0
#
# 阶段 3（K130）· CLI `map-brush` 采样边界 + 负例（在 `stage3` 新副本上跑）：
#   采样同集 —— terrain circle_2 中心 → 13 点逐点读回 == 目标值、环外邻点不动（公式与 GUI 同源 Get_Points）
#   确定性 —— 同命令两次字节相同
#   出界跳过 —— 贴角 circle_2 (0,0) → 6 点（展开出图不计数不报错）
#   合法边界 —— terrain 角 (Size_X-1, Size_Y-1) rect_3_3 → 4 点 · pass 最大子格 point → 1 点 · height 角顶点 (Size_X, Size_Y) circle_1 → 3 点
#   拒绝面 —— 中心图外 / 顶点图外 / 值域外全拒 各退 1 出声且哈希不变 · 未知笔刷类型 / 参数不足退 2
#
# 阶段 4（K136）· CLI `map-op` 平整化 + 负例（在 `stage4` 新副本上跑）：
#   平整化 —— 造高度差（map-set height 中心 5000）→ map-op flatten height circle_1 → 圈内 5 点 == 锚点 5000 · 圈外不动 · 长度不变
#   确定性 —— 同命令两次字节相同
#   一次一落盘 —— 换中心造差后 flatten → 字节变化
#   拒绝面 —— 层非 height / 中心图外 各退 1 出声且哈希不变 · 未知行为 / 未知层 / 未知笔刷类型 / 参数不足 退 2
#
# GUI 侧一笔落盘由 `--editor-smoke` 的 `editor_smoke_brush_apply` 段承担（同一写面 · 同源）——
# 本脚本只跑 CLI 面；GUI 面 → tools/run-editor-smoke.ps1。阶段 3 的「同一笔 GUI 与 CLI 同集」由两侧共用
# `ED_Map_Brush.Get_Points` 承载：GUI 冒烟断言 circle_2 写 13 点，本脚本按同一图谱自行枚举 13 点逐点对照。
#
# 🔴 全部动作在系统临时目录的副本上做——仓库 `Data/` 只读，不写入。
# 工作副本（`$env:TEMP\keel_e4_<时间戳>`）跑完保留供复查；确认后可手动清理。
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

# 地图文件布局：头文本直到 `#Binary` 行尾，其后紧接三段二进制体（Body = 首字节下标）。
# 头是 ASCII，字符下标与字节下标一致。
function Read_Map_Layout([string]$path) {
    $bytes = [System.IO.File]::ReadAllBytes($path)
    $text = [System.Text.Encoding]::UTF8.GetString($bytes)
    $marker = $text.IndexOf("#Binary")
    if ($marker -lt 0) {
        throw "地图文件缺 #Binary 段：$path"
    }
    $line_end = $text.IndexOf("`n", $marker)
    if ($line_end -lt 0) {
        throw "地图文件 #Binary 行未换行：$path"
    }
    $size_x = 0
    $size_y = 0
    if ($text -match "Size_X:(\d+)") { $size_x = [int]$Matches[1] }
    if ($text -match "Size_Y:(\d+)") { $size_y = [int]$Matches[1] }
    if ($size_x -le 0 -or $size_y -le 0) {
        throw "地图头缺 Size_X / Size_Y：$path"
    }
    $terrain_stride = [int][Math]::Floor(($size_x + 1) / 2)
    return [pscustomobject]@{
        Bytes = $bytes
        Body = $line_end + 1
        Size_X = $size_x
        Size_Y = $size_y
        Terrain_Stride = $terrain_stride
        Pass_Len = $size_x * $size_y * 4
        Terrain_Len = $terrain_stride * $size_y
        Vertex_Stride = $size_x + 1
        Vertex_Len = ($size_x + 1) * ($size_y + 1) * 2
    }
}

function Get_Pass_Value($map, [int]$sx, [int]$sy) {
    $offset = $map.Body + $sy * $map.Size_X + [int][Math]::Floor($sx / 4)
    $shift = ($sx % 4) * 2
    return (([int]$map.Bytes[$offset]) -shr $shift) -band 3
}

function Get_Terrain_Value($map, [int]$gx, [int]$gy) {
    $offset = $map.Body + $map.Pass_Len + $gy * $map.Terrain_Stride + [int][Math]::Floor($gx / 2)
    $cell = [int]$map.Bytes[$offset]
    if (($gx % 2) -eq 0) {
        return $cell -band 0x0F
    }
    return ($cell -shr 4) -band 0x0F
}

function Get_Height_Value($map, [int]$vx, [int]$vy) {
    $offset = $map.Body + $map.Pass_Len + $map.Terrain_Len + ($vy * $map.Vertex_Stride + $vx) * 2
    return [int][BitConverter]::ToInt16($map.Bytes, $offset) * 250
}

function Get_Changed_Indices($before_bytes, $after_bytes) {
    $list = New-Object System.Collections.ArrayList
    $limit = [Math]::Min($before_bytes.Length, $after_bytes.Length)
    for ($i = 0; $i -lt $limit; $i = $i + 1) {
        if ($before_bytes[$i] -ne $after_bytes[$i]) {
            $null = $list.Add($i)
        }
    }
    return $list
}

function Get_File_Hash([string]$path) {
    return (Get-FileHash $path -Algorithm SHA256).Hash
}

# ---- 第 1 段：构建 ----
Write-Output "editor_e4_stage2 ｜ 构建开始 ｜ 配置 $Configuration"
dotnet build $solution -c $Configuration -v quiet -nologo
if ($LASTEXITCODE -ne 0) {
    Write-Output "editor_e4_stage2 ｜ FAIL ｜ 构建未通过 ｜ dotnet build 退出码 $LASTEXITCODE"
    exit 1
}
Write-Output "editor_e4_stage2 ｜ 构建完成"

# ---- 第 2 段：工作副本 ----
$stamp = Get-Date -Format "yyyyMMddHHmmss"
$work_root = Join-Path $env:TEMP ("keel_e4_" + $stamp)
$work_data = Join-Path $work_root "Data"
Copy_Data $work_data
Write-Output "editor_e4_stage2 ｜ 工作副本 $work_root"

$map_file = Join-Path $work_data "map_base.bin"
$map0 = Read_Map_Layout $map_file
$len0 = $map0.Bytes.Length
$size_x = $map0.Size_X
$size_y = $map0.Size_Y
Ok "地图布局 ｜ $size_x×$size_y ｜ $len0 B ｜ 二进制体偏移 $($map0.Body)"

$gx = [int]($size_x / 2)
$gy = [int]($size_y / 2)
$sx = $gx * 4 + 1
$sy = $gy * 4 + 1
$vx = $gx
$vy = $gy

# ---- 判据 1 / 2 / 3 · terrain 往返 ----
$terrain_before = Get_Terrain_Value $map0 $gx $gy
$terrain_value = 0
if ($terrain_before -eq 0) {
    $terrain_value = 1
}
$terrain_result = Invoke_Cli $work_data @("map-set", "terrain", $gx.ToString(), $gy.ToString(), $terrain_value.ToString())
if ($terrain_result.Code -ne 0) {
    Fail "terrain map-set 退出码 $($terrain_result.Code) ｜ $($terrain_result.Text.Trim())"
}
else {
    Ok "terrain map-set 退 0（格 $gx,$gy 由 $terrain_before 写成 $terrain_value）"
}
if ($terrain_result.Text.Contains("拒绝 0") -eq $false -or $terrain_result.Text.Contains("钳制 0") -eq $false) {
    Fail "terrain 回执数字不符（期望含 拒绝 0 与 钳制 0）｜ $($terrain_result.Text.Trim())"
}
else {
    Ok "terrain 回执数字 ｜ 拒绝 0 ｜ 钳制 0"
}
$map1 = Read_Map_Layout $map_file
$terrain_after = Get_Terrain_Value $map1 $gx $gy
if ($terrain_after -ne $terrain_value) {
    Fail "terrain 往返不一致：读回 $terrain_after ｜ 期望 $terrain_value"
}
else {
    Ok "terrain 往返一致：格 $gx,$gy 读回 $terrain_after"
}
$changed = Get_Changed_Indices $map0.Bytes $map1.Bytes
$expect_offset = $map1.Body + $map1.Pass_Len + $gy * $map1.Terrain_Stride + [int][Math]::Floor($gx / 2)
$neighbor_before = Get_Terrain_Value $map0 ($gx + 1) $gy
$neighbor_after = Get_Terrain_Value $map1 ($gx + 1) $gy
if ($changed.Count -ne 1 -or $changed[0] -ne $expect_offset) {
    Fail "terrain 改动字节不符：改了 $($changed.Count) 处（期望 1 处 @$expect_offset）"
}
elseif ($neighbor_before -ne $neighbor_after) {
    Fail "terrain 同字节邻格被改：$neighbor_before → $neighbor_after"
}
else {
    Ok "terrain 邻槽位不动 ｜ 改 1 字节 @$expect_offset ｜ 邻格 $neighbor_after 不变"
}
if ($map1.Bytes.Length -ne $len0) {
    Fail "terrain 写后文件长度变了：$($map1.Bytes.Length) ≠ $len0"
}
else {
    Ok "文件长度不变 ｜ $len0 B"
}

# ---- 判据 4 · 采样集确定性 ----
$hash_terrain = Get_File_Hash $map_file
$repeat = Invoke_Cli $work_data @("map-set", "terrain", $gx.ToString(), $gy.ToString(), $terrain_value.ToString())
$hash_repeat = Get_File_Hash $map_file
if ($repeat.Code -ne 0 -or $hash_repeat -ne $hash_terrain) {
    Fail "同一命令两次执行字节不同（退 $($repeat.Code) ｜ $hash_repeat ≠ $hash_terrain）"
}
else {
    Ok "同一命令两次执行字节相同 ｜ $hash_terrain"
}
$other_value = $terrain_value + 1
$switch = Invoke_Cli $work_data @("map-set", "terrain", $gx.ToString(), $gy.ToString(), $other_value.ToString())
$back = Invoke_Cli $work_data @("map-set", "terrain", $gx.ToString(), $gy.ToString(), $terrain_value.ToString())
$hash_back = Get_File_Hash $map_file
if ($switch.Code -ne 0 -or $back.Code -ne 0 -or $hash_back -ne $hash_terrain) {
    Fail "A→B→A 未回同一字节（哈希 $hash_back ≠ $hash_terrain）"
}
else {
    Ok "A→B→A 回同哈希 ｜ $hash_back"
}

# ---- 判据 1 / 2 / 3 · pass 往返 ----
$map_cur = Read_Map_Layout $map_file
$pass_before = Get_Pass_Value $map_cur $sx $sy
$pass_value = ($pass_before + 1) % 4
$pass_result = Invoke_Cli $work_data @("map-set", "pass", $sx.ToString(), $sy.ToString(), $pass_value.ToString())
if ($pass_result.Code -ne 0) {
    Fail "pass map-set 退出码 $($pass_result.Code) ｜ $($pass_result.Text.Trim())"
}
else {
    Ok "pass map-set 退 0（子格 $sx,$sy 由 $pass_before 写成 $pass_value）"
}
$map2 = Read_Map_Layout $map_file
$pass_after = Get_Pass_Value $map2 $sx $sy
if ($pass_after -ne $pass_value) {
    Fail "pass 往返不一致：读回 $pass_after ｜ 期望 $pass_value"
}
else {
    Ok "pass 往返一致：子格 $sx,$sy 读回 $pass_after"
}
$changed = Get_Changed_Indices $map_cur.Bytes $map2.Bytes
$expect_offset = $map2.Body + $sy * $map2.Size_X + [int][Math]::Floor($sx / 4)
$sub_neighbor_before = Get_Pass_Value $map_cur ($sx + 1) $sy
$sub_neighbor_after = Get_Pass_Value $map2 ($sx + 1) $sy
if ($changed.Count -ne 1 -or $changed[0] -ne $expect_offset) {
    Fail "pass 改动字节不符：改了 $($changed.Count) 处（期望 1 处 @$expect_offset）"
}
elseif ($sub_neighbor_before -ne $sub_neighbor_after) {
    Fail "pass 同字节邻子格被改：$sub_neighbor_before → $sub_neighbor_after"
}
else {
    Ok "pass 邻槽位不动 ｜ 改 1 字节 @$expect_offset ｜ 邻子格 $sub_neighbor_after 不变"
}
if ($map2.Bytes.Length -ne $len0) {
    Fail "pass 写后文件长度变了：$($map2.Bytes.Length) ≠ $len0"
}
else {
    Ok "pass 写后文件长度不变 ｜ $len0 B"
}

# ---- 判据 1 / 2 / 3 · height 往返 ----
$height_before = Get_Height_Value $map2 $vx $vy
$height_value = 1500
if ($height_before -eq $height_value) {
    $height_value = 2000
}
$height_result = Invoke_Cli $work_data @("map-set", "height", $vx.ToString(), $vy.ToString(), $height_value.ToString())
if ($height_result.Code -ne 0) {
    Fail "height map-set 退出码 $($height_result.Code) ｜ $($height_result.Text.Trim())"
}
else {
    Ok "height map-set 退 0（格点 $vx,$vy 由 $height_before 写成 $height_value）"
}
$map3 = Read_Map_Layout $map_file
$height_after = Get_Height_Value $map3 $vx $vy
if ($height_after -ne $height_value) {
    Fail "height 往返不一致：读回 $height_after ｜ 期望 $height_value"
}
else {
    Ok "height 往返一致：格点 $vx,$vy 读回 $height_after"
}
$changed = Get_Changed_Indices $map2.Bytes $map3.Bytes
$expect_offset = $map3.Body + $map3.Pass_Len + $map3.Terrain_Len + ($vy * $map3.Vertex_Stride + $vx) * 2
$outside = 0
foreach ($index in $changed) {
    if ($index -ne $expect_offset -and $index -ne ($expect_offset + 1)) {
        $outside = $outside + 1
    }
}
if ($changed.Count -lt 1 -or $changed.Count -gt 2 -or $outside -gt 0) {
    Fail "height 改动字节不符：改了 $($changed.Count) 处，越界 $outside 处（期望 ⊆ @$expect_offset,+1）"
}
elseif ((Get_Height_Value $map3 ($vx + 1) $vy) -ne (Get_Height_Value $map2 ($vx + 1) $vy)) {
    Fail "height 邻格点被改"
}
else {
    Ok "height 邻槽位不动 ｜ 改 $($changed.Count) 字节 @$expect_offset ｜ 邻格点不变"
}
if ($map3.Bytes.Length -ne $len0) {
    Fail "height 写后文件长度变了：$($map3.Bytes.Length) ≠ $len0"
}
else {
    Ok "height 写后文件长度不变 ｜ $len0 B"
}
$quant_result = Invoke_Cli $work_data @("map-set", "height", $vx.ToString(), $vy.ToString(), "999")
$map_quant = Read_Map_Layout $map_file
if ($quant_result.Code -ne 0 -or (Get_Height_Value $map_quant $vx $vy) -ne 750) {
    Fail "height 量化截断不符：读回 $(Get_Height_Value $map_quant $vx $vy)（期望 999 → 750）"
}
else {
    Ok "height 量化截断 ｜ 999 → $(Get_Height_Value $map_quant $vx $vy)"
}

# ---- 判据 5 · 越界拒绝并出声计数 ----
$hash_before_reject = Get_File_Hash $map_file
$reject_out = Invoke_Cli $work_data @("map-set", "terrain", "-1", "0", "1")
$hash_after_reject = Get_File_Hash $map_file
if ($reject_out.Code -ne 1) {
    Fail "图外 map-set 退出码 $($reject_out.Code)（期望 1）"
}
elseif ($reject_out.Text.Contains("拒绝") -eq $false) {
    Fail "图外 map-set 未出声（回执缺「拒绝」）｜ $($reject_out.Text.Trim())"
}
elseif ($hash_after_reject -ne $hash_before_reject) {
    Fail "图外 map-set 改了文件字节"
}
else {
    Ok "图外拒绝 ｜ 退 1 ｜ 出声 ｜ 哈希不变"
}
$reject_value = Invoke_Cli $work_data @("map-set", "pass", "0", "0", "9")
if ($reject_value.Code -ne 1) {
    Fail "值域外 map-set 退出码 $($reject_value.Code)（期望 1）"
}
elseif ($reject_value.Text.Contains("拒绝") -eq $false) {
    Fail "值域外 map-set 未出声（回执缺「拒绝」）｜ $($reject_value.Text.Trim())"
}
else {
    Ok "值域外拒绝 ｜ 退 1 ｜ 出声"
}
$clamp_out = Invoke_Cli $work_data @("map-set", "height", $vx.ToString(), $vy.ToString(), "10000000")
$map_clamp = Read_Map_Layout $map_file
if ($clamp_out.Code -ne 0 -or $clamp_out.Text.Contains("钳制 1") -eq $false) {
    Fail "高度钳制回执不符（期望退 0 且含 钳制 1）｜ $($clamp_out.Text.Trim())"
}
elseif ((Get_Height_Value $map_clamp $vx $vy) -ne 8191750) {
    Fail "高度钳制读回不符：$(Get_Height_Value $map_clamp $vx $vy)（期望 8191750）"
}
else {
    Ok "高度钳制 ｜ 退 0 ｜ 钳制 1 ｜ 读回 8191750"
}

# ---- 退出码面 · 参数错 ----
$arg_short = Invoke_Cli $work_data @("map-set", "terrain", "1")
if ($arg_short.Code -ne 2) {
    Fail "参数不足退出码 $($arg_short.Code)（期望 2）"
}
else {
    Ok "参数不足退 2"
}
$arg_layer = Invoke_Cli $work_data @("map-set", "foobar", "0", "0", "1")
if ($arg_layer.Code -ne 2) {
    Fail "未知层退出码 $($arg_layer.Code)（期望 2）"
}
else {
    Ok "未知层退 2"
}

# ---- 判据 6 · 一次调用一次落盘 ----
$map_before_six = Read_Map_Layout $map_file
$hash_cursor = Get_File_Hash $map_file
$chained = 0
for ($n = 0; $n -lt 3; $n = $n + 1) {
    $cell_x = $gx + 2 + $n
    $cell_value = 0
    if ((Get_Terrain_Value $map_before_six $cell_x $gy) -eq 0) {
        $cell_value = 1
    }
    $one = Invoke_Cli $work_data @("map-set", "terrain", $cell_x.ToString(), $gy.ToString(), $cell_value.ToString())
    $hash_next = Get_File_Hash $map_file
    if ($one.Code -eq 0 -and $hash_next -ne $hash_cursor) {
        $chained = $chained + 1
    }
    $hash_cursor = $hash_next
}
if ($chained -ne 3) {
    Fail "一次调用一次落盘：3 次调用中字节变化的 $chained 次"
}
else {
    Ok "一次调用一次落盘 ｜ 3 次调用 3 次字节变化"
}

# ==== 阶段 3 · 笔刷（K129）采样边界 + 负例 ====
$work3 = Join-Path $work_root "stage3"
Copy_Data $work3
$map3_file = Join-Path $work3 "map_base.bin"
$m3_0 = Read_Map_Layout $map3_file
$s3x = $m3_0.Size_X
$s3y = $m3_0.Size_Y

# ---- 采样同集 · terrain circle_2 中心 → 13 点（公式与 GUI 同源 Get_Points） ----
$c3x = [int]($s3x / 2)
$c3y = [int]($s3y / 2)
$v3 = 1
if ((Get_Terrain_Value $m3_0 $c3x $c3y) -eq 1) { $v3 = 2 }
$b3 = Invoke_Cli $work3 @("map-brush", "terrain", "circle_2", $c3x.ToString(), $c3y.ToString(), $v3.ToString())
if ($b3.Code -ne 0) {
    Fail "map-brush terrain circle_2 退出码 $($b3.Code) ｜ $($b3.Text)"
}
elseif ($b3.Text.Contains("点 13") -eq $false) {
    Fail "map-brush terrain circle_2 点数不符（期望 点 13）｜ $($b3.Text)"
}
else {
    Ok "map-brush terrain circle_2 退 0 ｜ 点 13"
}
$m3_1 = Read_Map_Layout $map3_file
$ring_bad = 0
$ring_in = 0
for ($dy = -3; $dy -le 3; $dy = $dy + 1) {
    for ($dx = -3; $dx -le 3; $dx = $dx + 1) {
        $cur = Get_Terrain_Value $m3_1 ($c3x + $dx) ($c3y + $dy)
        $old = Get_Terrain_Value $m3_0 ($c3x + $dx) ($c3y + $dy)
        if (($dx * $dx + $dy * $dy) -le 4) {
            $ring_in = $ring_in + 1
            if ($cur -ne $v3) { $ring_bad = $ring_bad + 1 }
        }
        elseif ($cur -ne $old) { $ring_bad = $ring_bad + 1 }
    }
}
if ($ring_bad -ne 0 -or $ring_in -ne 13) {
    Fail "笔刷采样集与圆半径 2 图谱不符：环内 $ring_in（期望 13）｜ 不符 $ring_bad"
}
else {
    Ok "笔刷采样集 == 圆半径 2 图谱 ｜ 13 点全写 · 环外邻点不动"
}

# ---- 采样集确定性 · 同命令两次字节相同 ----
$bh_a = Get_File_Hash $map3_file
$b3_repeat = Invoke_Cli $work3 @("map-brush", "terrain", "circle_2", $c3x.ToString(), $c3y.ToString(), $v3.ToString())
$bh_b = Get_File_Hash $map3_file
if ($b3_repeat.Code -ne 0 -or $bh_a -ne $bh_b) {
    Fail "笔刷同命令两次字节不同（退 $($b3_repeat.Code)）"
}
else {
    Ok "笔刷采样集确定性 ｜ 同命令同哈希"
}

# ---- 出界跳过 · 贴角 circle_2 (0,0) → 6 点 ----
$m3_2 = Read_Map_Layout $map3_file
$b3_edge = Invoke_Cli $work3 @("map-brush", "terrain", "circle_2", "0", "0", "0")
$m3_3 = Read_Map_Layout $map3_file
$edge_bad = 0
$edge_in = 0
for ($dy = 0; $dy -le 2; $dy = $dy + 1) {
    for ($dx = 0; $dx -le 2; $dx = $dx + 1) {
        $cur = Get_Terrain_Value $m3_3 $dx $dy
        if (($dx * $dx + $dy * $dy) -le 4) {
            $edge_in = $edge_in + 1
            if ($cur -ne 0) { $edge_bad = $edge_bad + 1 }
        }
        elseif ($cur -ne (Get_Terrain_Value $m3_2 $dx $dy)) { $edge_bad = $edge_bad + 1 }
    }
}
if ($b3_edge.Code -ne 0 -or $b3_edge.Text.Contains("点 6") -eq $false -or $edge_in -ne 6 -or $edge_bad -ne 0) {
    Fail "贴角 circle_2 出界跳过不符 ｜ 退 $($b3_edge.Code) ｜ 环内 $edge_in（期望 6）｜ 不符 $edge_bad ｜ $($b3_edge.Text)"
}
else {
    Ok "贴角 circle_2 → 6 点（出界跳过 · 不计数不报错）"
}

# ---- 合法边界 · 三层最大下标含边界 ----
$b3_corner = Invoke_Cli $work3 @("map-brush", "terrain", "rect_3_3", ($s3x - 1).ToString(), ($s3y - 1).ToString(), "0")
if ($b3_corner.Code -ne 0 -or $b3_corner.Text.Contains("点 4") -eq $false) {
    Fail "terrain 角 (Size_X-1, Size_Y-1) rect_3_3 不符（期望 点 4）｜ $($b3_corner.Text)"
}
else {
    Ok "terrain 最大下标合法 ｜ rect_3_3 → 4 点"
}
$pass3_x = $s3x * 4 - 1
$pass3_y = $s3y * 4 - 1
$pv3 = 3
$b3_pass = Invoke_Cli $work3 @("map-brush", "pass", "point", $pass3_x.ToString(), $pass3_y.ToString(), $pv3.ToString())
$m3_4 = Read_Map_Layout $map3_file
if ($b3_pass.Code -ne 0 -or $b3_pass.Text.Contains("点 1") -eq $false -or (Get_Pass_Value $m3_4 $pass3_x $pass3_y) -ne $pv3) {
    Fail "pass 最大子格 ($pass3_x,$pass3_y) point 不符（读回 $(Get_Pass_Value $m3_4 $pass3_x $pass3_y)）｜ $($b3_pass.Text)"
}
else {
    Ok "pass 最大子格合法 ｜ point → 1 点 ｜ 读回 $pv3"
}
$hv3 = 1000
$b3_h = Invoke_Cli $work3 @("map-brush", "height", "circle_1", $s3x.ToString(), $s3y.ToString(), $hv3.ToString())
$m3_5 = Read_Map_Layout $map3_file
if ($b3_h.Code -ne 0 -or $b3_h.Text.Contains("点 3") -eq $false -or (Get_Height_Value $m3_5 $s3x $s3y) -ne $hv3) {
    Fail "height 角顶点 ($s3x,$s3y) circle_1 不符（期望 点 3 · 读回 $(Get_Height_Value $m3_5 $s3x $s3y)）｜ $($b3_h.Text)"
}
else {
    Ok "height 最大顶点合法（含边界）｜ circle_1 → 3 点 ｜ 读回 $hv3"
}

# ---- 拒绝面 · 中心图外 / 顶点图外 / 值域外全拒 / 类型非法 / 参数错 ----
$bh_before_reject = Get_File_Hash $map3_file
$b3_out = Invoke_Cli $work3 @("map-brush", "terrain", "circle_2", $s3x.ToString(), "0", "1")
$bh_after_reject = Get_File_Hash $map3_file
if ($b3_out.Code -ne 1 -or $b3_out.Text.Contains("拒绝") -eq $false -or $bh_before_reject -ne $bh_after_reject) {
    Fail "笔刷中心图外未拒：退 $($b3_out.Code) ｜ $($b3_out.Text)"
}
else {
    Ok "中心图外拒绝 ｜ 退 1 ｜ 出声 ｜ 哈希不变"
}
$b3_out2 = Invoke_Cli $work3 @("map-brush", "height", "point", ($s3x + 1).ToString(), "0", "0")
$bh_after_reject2 = Get_File_Hash $map3_file
if ($b3_out2.Code -ne 1 -or $b3_out2.Text.Contains("拒绝") -eq $false -or $bh_after_reject2 -ne $bh_before_reject) {
    Fail "height 顶点图外未拒：退 $($b3_out2.Code) ｜ $($b3_out2.Text)"
}
else {
    Ok "顶点图外拒绝（Size_X+1 越界）｜ 退 1 ｜ 哈希不变"
}
$b3_range = Invoke_Cli $work3 @("map-brush", "pass", "point", "1", "1", "9")
$bh_after_range = Get_File_Hash $map3_file
if ($b3_range.Code -ne 1 -or $b3_range.Text.Contains("拒绝") -eq $false -or $bh_after_range -ne $bh_before_reject) {
    Fail "值域外全部被拒时未退 1：退 $($b3_range.Code) ｜ $($b3_range.Text)"
}
else {
    Ok "值域外全拒 ｜ 退 1 ｜ 出声 ｜ 哈希不变"
}
$b3_type = Invoke_Cli $work3 @("map-brush", "terrain", "circle_9", "10", "10", "1")
if ($b3_type.Code -ne 2) {
    Fail "未知笔刷类型退出码 $($b3_type.Code)（期望 2）"
}
else {
    Ok "未知笔刷类型退 2"
}
$b3_short = Invoke_Cli $work3 @("map-brush", "terrain", "point")
if ($b3_short.Code -ne 2) {
    Fail "map-brush 参数不足退出码 $($b3_short.Code)（期望 2）"
}
else {
    Ok "map-brush 参数不足退 2"
}

# ---- 内建负例：比对器可红（改 1 字节须检出 1 处） ----
$flipped = [byte[]]$map0.Bytes.Clone()
$flipped[$map0.Body] = $flipped[$map0.Body] -bxor 0xFF
$neg_changed = Get_Changed_Indices $map0.Bytes $flipped
if ($neg_changed.Count -ne 1 -or $neg_changed[0] -ne $map0.Body) {
    Fail "比对器负例未转红（检出 $($neg_changed.Count) 处）"
}
else {
    Ok "比对器负例：改 1 字节 → 检出 1 处"
}

# ==== 阶段 4 · 行为封装（K135 / K136）平整化 + 负例 ====
$work4 = Join-Path $work_root "stage4"
Copy_Data $work4
$map4_file = Join-Path $work4 "map_base.bin"
$m4_0 = Read_Map_Layout $map4_file
$s4x = $m4_0.Size_X
$s4y = $m4_0.Size_Y
$len4 = $m4_0.Bytes.Length
$c4x = [int]($s4x / 2)
$c4y = [int]($s4y / 2)
$anchor4 = 5000

# ---- 造高度差：中心点 5000，邻点 0 ----
$set4 = Invoke_Cli $work4 @("map-set", "height", $c4x.ToString(), $c4y.ToString(), $anchor4.ToString())
if ($set4.Code -ne 0) {
    Fail "阶段 4 造高度差失败（map-set height 退 $($set4.Code)）｜ $($set4.Text)"
}
$m4_1 = Read_Map_Layout $map4_file

# ---- 平整化 · 圈内 5 点 == 锚点 · 圈外不动 · 长度不变 ----
$op4 = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_1", $c4x.ToString(), $c4y.ToString())
$m4_2 = Read_Map_Layout $map4_file
$flat_bad = 0
$flat_in = 0
for ($dy = -2; $dy -le 2; $dy = $dy + 1) {
    for ($dx = -2; $dx -le 2; $dx = $dx + 1) {
        $cur = Get_Height_Value $m4_2 ($c4x + $dx) ($c4y + $dy)
        $old = Get_Height_Value $m4_1 ($c4x + $dx) ($c4y + $dy)
        if (($dx * $dx + $dy * $dy) -le 1) {
            $flat_in = $flat_in + 1
            if ($cur -ne $anchor4) { $flat_bad = $flat_bad + 1 }
        }
        elseif ($cur -ne $old) { $flat_bad = $flat_bad + 1 }
    }
}
if ($op4.Code -ne 0 -or $flat_in -ne 5 -or $flat_bad -ne 0 -or $m4_2.Bytes.Length -ne $len4) {
    Fail "平整化不符 ｜ 退 $($op4.Code) ｜ 圈内 $flat_in（期望 5）｜ 不符 $flat_bad ｜ 长度 $($m4_2.Bytes.Length)（期望 $len4）｜ $($op4.Text)"
}
else {
    Ok "平整化 ｜ 圈内 5 点 == 锚点 $anchor4 ｜ 圈外不动 ｜ 长度不变"
}
if ($op4.Text.Contains("行为 flatten") -eq $false -or $op4.Text.Contains("拒绝 0") -eq $false) {
    Fail "map-op 回执缺字段 ｜ $($op4.Text)"
}
else {
    Ok "map-op 回执 ｜ 行为 / 层 / 笔刷 / 中心 / 拒绝 / 钳制 齐备"
}

# ---- 确定性 · 同命令两次字节相同 ----
$h4_a = Get_File_Hash $map4_file
$op4_repeat = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_1", $c4x.ToString(), $c4y.ToString())
$h4_b = Get_File_Hash $map4_file
if ($op4_repeat.Code -ne 0 -or $h4_a -ne $h4_b) {
    Fail "map-op 同命令两次字节不同（退 $($op4_repeat.Code)）"
}
else {
    Ok "map-op 确定性 ｜ 同命令同哈希"
}

# ---- 一次调用一次落盘 · 换中心造差后 flatten → 字节变化 ----
$c4b_x = $c4x + 10
$c4b_y = $c4y + 10
$null = Invoke_Cli $work4 @("map-set", "height", $c4b_x.ToString(), $c4b_y.ToString(), "3000")
$h4_c = Get_File_Hash $map4_file
$op4_b = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_1", $c4b_x.ToString(), $c4b_y.ToString())
$h4_d = Get_File_Hash $map4_file
if ($op4_b.Code -ne 0 -or $h4_c -eq $h4_d) {
    Fail "map-op 一次调用未落盘（退 $($op4_b.Code) ｜ 哈希 $h4_c → $h4_d）"
}
else {
    Ok "map-op 一次调用一次落盘 ｜ 字节变化"
}

# ---- 拒绝面 · 层非 height / 中心图外 退 1 出声且哈希不变 ----
$h4_rej = Get_File_Hash $map4_file
$op4_layer = Invoke_Cli $work4 @("map-op", "flatten", "terrain", "circle_1", $c4x.ToString(), $c4y.ToString())
$h4_rej2 = Get_File_Hash $map4_file
if ($op4_layer.Code -ne 1 -or $op4_layer.Text.Contains("拒绝") -eq $false -or $h4_rej -ne $h4_rej2) {
    Fail "层非 height 未拒：退 $($op4_layer.Code) ｜ $($op4_layer.Text)"
}
else {
    Ok "层非 height 拒绝 ｜ 退 1 ｜ 出声 ｜ 哈希不变"
}
$op4_out = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_1", ($s4x + 1).ToString(), "0")
$h4_rej3 = Get_File_Hash $map4_file
if ($op4_out.Code -ne 1 -or $op4_out.Text.Contains("拒绝") -eq $false -or $h4_rej -ne $h4_rej3) {
    Fail "中心图外未拒：退 $($op4_out.Code) ｜ $($op4_out.Text)"
}
else {
    Ok "中心图外拒绝 ｜ 退 1 ｜ 出声 ｜ 哈希不变"
}

# ---- 参数错面 · 未知行为 / 未知层 / 未知笔刷类型 / 参数不足 退 2 ----
$op4_name = Invoke_Cli $work4 @("map-op", "nope", "height", "circle_1", "10", "10")
if ($op4_name.Code -ne 2) {
    Fail "未知行为退出码 $($op4_name.Code)（期望 2）"
}
else {
    Ok "未知行为退 2"
}
$op4_layer_key = Invoke_Cli $work4 @("map-op", "flatten", "nope", "circle_1", "10", "10")
if ($op4_layer_key.Code -ne 2) {
    Fail "未知层退出码 $($op4_layer_key.Code)（期望 2）"
}
else {
    Ok "未知层退 2"
}
$op4_brush = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_9", "10", "10")
if ($op4_brush.Code -ne 2) {
    Fail "未知笔刷类型退出码 $($op4_brush.Code)（期望 2）"
}
else {
    Ok "未知笔刷类型退 2"
}
$op4_short = Invoke_Cli $work4 @("map-op", "flatten", "height", "circle_1", "10")
if ($op4_short.Code -ne 2) {
    Fail "map-op 参数不足退出码 $($op4_short.Code)（期望 2）"
}
else {
    Ok "map-op 参数不足退 2"
}

# ---- 汇总 ----
$verdict = "PASS"
if ($failures.Count -gt 0) {
    $verdict = "FAIL"
    for ($i = 0; $i -lt $failures.Count; $i = $i + 1) {
        Write-Output "  [red] $($failures[$i])"
    }
}
Write-Output "editor_e4_stage2 ｜ 往返 3 ｜ 邻槽 3 ｜ 长度 ｜ 确定性 ｜ 越界拒绝 2 ｜ 钳制 1 ｜ 一次一落盘 3 ｜ $verdict ｜ 工作副本 $work_root"
Write-Output "editor_e4_stage3 ｜ 采样同集 13 ｜ 确定性 ｜ 出界跳过 6 ｜ 合法边界 3 ｜ 拒绝 5 ｜ $verdict ｜ 工作副本 $work_root"
Write-Output "editor_e4_stage4 ｜ 平整化 5 点 ｜ 确定性 ｜ 一次一落盘 ｜ 拒绝 2 ｜ 参数错 4 ｜ $verdict ｜ 工作副本 $work_root"

if ($verdict -eq "PASS") {
    exit 0
}
exit 1
