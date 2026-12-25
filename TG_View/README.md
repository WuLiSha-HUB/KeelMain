# TG_View — 引擎外观层（Godot 工程）

TestGame 的引擎外观层：**只负责「看见」与「送到」**——把画面帧串渲染成界面，把玩家操作以 `TG_Intent` 交给逻辑层门面。

**本层对 Keel 零依赖**（不引 `Keel_Main`），也**不做任何世界决策**：显隐由画面帧决定，世界变更一律发生在逻辑层的 Unit 里（平台层拿不到 `I_Core`，脏调用在编译期就不成立）。

**状态：三段拆分落位（2026-11-27）——** 原 `Keel_Host_Godot` 单工程拆为 `TG_Game`（纯 C# 逻辑层：游戏本体 + 宿主基础 + 门面）+ `TG_View`（本工程：引擎外观层）。本工程只留入口脚本 + 帧解析 + 场景 + 主题。

## 本层成员（三件）

| 件 | 名字 | 说明 |
|:--|:--|:--|
| 入口脚本 | `TG_View_Main` | `_Ready` 开门面 → `_Process` 推进逻辑、刷新界面、判退出（退出请求由画面帧 `cats.cmd` 段派生）· 按 `state.3d_act` 切 Backdrop / 3D 画面 |
| 帧解析 | `TG_View_Frame_Reader` | 画面帧串 → 段落 / 键值；只解析不编排 · `Get_Rows` 行式取值（重复键逐行保留） |
| 3D 画面 | `TG_View_Act_World` | `#collision.group` 段 → ImmediateMesh 线框（零资产）· 千分位 ÷1000 · Keel(x,y,z)→Godot(x,z,y) · 越肩跟随镜头（按 `#dogs.hero` 位置 · 相机常量 距离 4.8 / 右肩 0.9 / 焦点高 1.8 / pitch −0.04 · 鼠标转镜头 yaw 0.008 / pitch 0.004 · 俯仰 −0.55..0.25 · 进入捕获鼠标 · Esc 切换捕获 / 释放）· 组键配色 hero / attack / target |

| 资产 | 位置 |
|:--|:--|
| 场景 | `scenes/Main.tscn`（1920×1080 · 显式锚点 · 零 BoxContainer） |
| 3D 节点 | `ActWorld`（Node3D · 脚本）/ `ActCamera`（fov 50 · current）/ `ActWire`（MeshInstance3D）/ `ActEnvironment`（深底） |
| 主题 | `Themes/TG_Theme.tres`（三态按钮 + 面板样式 + 字号色板） |

**逻辑层（游戏本体 / 宿主基础 / 门面）在 `TG_Game/`** —— 换引擎只重写本工程，游戏逻辑一行不搬。

## headless 冒烟

**headless 冒烟：** `--headless --tg-smoke` · **窗口截图：** `--tg-smoke --tg-shot`（四张：shot_main / shot_list / shot_info / shot_act）· **终态包落盘：** 追加 `--tg-dump <绝对路径>`

```powershell
# Godot 4.7.2-stable .NET 控制台可执行，仓库根执行
<godot-console-exe> --headless --path TG_View --tg-smoke
# 冒烟 / 回放同口径产物（K56）——两份文件哈希相等即「同输入同帧序 = 同结果」
<godot-console-exe> --headless --path TG_View --tg-smoke --tg-dump <dumps>/smoke_pack.txt
<godot-console-exe> --headless --path TG_View --tg-replay <运行目录> --tg-dump <dumps>/replay_pack.txt
```

> `--tg-dump` 写出的是**数据区整区文本**（`Kind:Data_Pack`，不含 `#Units` 快照头），写盘经 `TG_Dump` → 运行环境 `I_File_IO`（`KRT_File_IO`），与内核 IO 单点同源；未给路径即无操作。回放侧 stdout 回显受工具上限约束时，以该文件为判据。

冒烟链（2026-12-23 实测）：`main_menu` → `test_list`（15）→ `main_menu`（30）→ `modal.info scroll=0..7`（45 起每 39 帧一档）→ `test_list`（380）→ `state.3d_act`（395）→ hero `idle` → `attack`（410）→ `hit=1 hp=2`（412，攻击胶囊撞靶，只中一次）→ `idle`（430）→ `move`（450 起轴每帧重申 20 帧 · posx 80→1600）→ `idle`（471）→ Back_Main（500：销毁四单元 → 501 退出步 → 502 `main_menu`）→ `test_list`（530）→ `state.3d_act` 重入（545）→ `idle`（547，hit=0 hp=3 块重建）→ `attack`（580）→ `hit=1 hp=2`（582）→ `idle`（600）→ `move`（640 起第二轴每帧重申 20 帧 · `camz` 900→2500）→ `idle`（661）→ `quit_by_view`（831，退出意图经画面帧回传），退出码 0。冒烟 key 含 `wire=`（线框线段数：组数 2 → 152 · 组数 3 → 256 · 无组 0）· `enter=`（列表页 `Btn_Enter_Act` 在树可见 · 仅 test_list 段 True）· `camx=` / `camz=`（越肩相机位置千分位：`camx = posx − 4796` · `camz = 位置Y + 900`）· 帧 700 注入鼠标横移（`Input.ParseInputEvent`）→ 相机按 yaw 偏转（window 实测 `camx −3349 / camz −2030`）。

## 工程入口

| 项 | 位置 |
|:--|:--|
| 引擎 | Godot 4.7.2-stable .NET（`mono_win64`）· 编辑器 `C:\Users\ASUS\Desktop\Work\Godot\`（`Godot_v4.7.2-stable_mono_win64.exe` / 验收走 `_console.exe`） |
| 引擎工程 | `project.godot`（`config/features` = 4.7 / C# / Forward Plus · `assembly_name` = `TG_View`） |
| 解决方案 | `TG_View.sln` |
| 编译工程 | `TG_View.csproj`（`Godot.NET.Sdk/4.7.2`） |
| 主场景 | `scenes/Main.tscn` |
| 引用 | `TG_Game`（逻辑层门面）——**不引 Keel** |

## TFM 实测结论

| 链路 | 结论 |
|:--|:--|
| 编译 | `Godot.NET.Sdk/4.7.2` + `net10.0` → 0 错误 / 0 警告 |
| 运行（headless） | 程序集装配成功，脚本内实测 `RuntimeInformation.FrameworkDescription` = `.NET 10.0.12` |
| 运行（窗口 · Vulkan Forward+） | 同上，渲染初始化正常 |
| 编辑器构建 | `-e --headless --build-solutions --quit` → `dotnet_build_project` DONE |
| 引普通类库（2026-11-27） | Godot 工程引纯 C# `net10.0` 类库（`TG_Game`）→ 编译通过 + 运行期装配实锤（探针串实测输出） |

## 推进约束

1. **工程由编辑器认可，不靠手写妄想**——改 `.tscn` / `project.godot` 后仍须跑一次引擎确认。
2. **`.godot/` 不入库**（仓库根 `.gitignore` 已忽略），`*.uid` / `*.import` 入库。
3. 首次拉干净克隆须先跑一次 `-e --headless --build-solutions --quit`，否则 C# 脚本类注册缺失。
