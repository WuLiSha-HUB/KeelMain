# TG_View — 引擎外观层（Godot 工程）

TestGame 的引擎外观层：**只负责「看见」与「送到」**——把画面帧串渲染成界面，把玩家操作以 `TG_Intent` 交给逻辑层门面。

**本层对 Keel 零依赖**（不引 `Keel_Main`），也**不做任何世界决策**：显隐由画面帧决定，世界变更一律发生在逻辑层的 Unit 里（平台层拿不到 `I_Core`，脏调用在编译期就不成立）。

**状态：三段拆分落位（2026-11-27）——** 原 `Keel_Host_Godot` 单工程拆为 `TG_Game`（纯 C# 逻辑层：游戏本体 + 宿主基础 + 门面）+ `TG_View`（本工程：引擎外观层）。本工程只留入口脚本 + 帧解析 + 场景 + 主题。

## 本层成员（四件）

| 件 | 名字 | 说明 |
|:--|:--|:--|
| 入口脚本 | `TG_View_Main` | `_Ready` 开门面 → `_Process` 推进逻辑、刷新界面、判退出（退出请求由画面帧 `cats.cmd` 段派生）· 按 `state.3d_act` 切 Backdrop / 3D 画面 · 3D ACT 输入接线（WASD → 相机相对轴 · 左键攻击 / 右键防御 / Q 锁定 · 见下节） |
| 帧解析 | `TG_View_Frame_Reader` | 画面帧串 → 段落 / 键值；只解析不编排 · `Get_Rows` 行式取值（重复键逐行保留） |
| 3D 画面 | `TG_View_Act_World` | `#collision.group` 段 → ImmediateMesh 线框（零资产）· 千分位 ÷1000 · Keel(x,y,z)→Godot(x,z,y) · 地形 = `KGV_Terrain_Surface`（角形图集贴图面 · `#act.map` 段经 `TG_Map_View` 适配 `KGV_Map_View`）· 越肩跟随镜头 = `KGV_Camera_Follow_State / Math / View`（千分位定点 · 默认 距离 4800 / 右肩 900 / 焦点高 1800 / pitch −2292 · 鼠标转镜头 · 进入捕获鼠标 · Esc 切换捕获 / 释放）· 组键配色 hero / attack / target · 相机水平基导出（`Get_Camera_Ground_Axis`）· 捕获态导出（`Is_Mouse_Captured`） |
| 地图视图 | `TG_Map_View` | `KGV_Map_View` 适配器——从 `#act.map` 段解析（尺寸 / 格距 / 地形号 / 地形表 / 高度 / 墙）；坡度中心差分 · 墙 → 通行 0/3 |

| 资产 | 位置 |
|:--|:--|
| 场景 | `scenes/Main.tscn`（1920×1080 · 显式锚点 · 零 BoxContainer） |
| 3D 节点 | `ActWorld`（Node3D · 脚本）/ `ActCamera`（fov 50 · current）/ `ActWire`（MeshInstance3D）/ `ActEnvironment`（深底） |
| 主题 | `Themes/TG_Theme.tres`（三态按钮 + 面板样式 + 字号色板） |

**逻辑层（游戏本体 / 宿主基础 / 门面）在 `TG_Game/`** —— 换引擎只重写本工程，游戏逻辑一行不搬。

## 3D ACT 输入接线（外观层 → 门面）

> 生效条件：3D 画面可见且鼠标捕获态（Esc 切换捕获 / 释放）——释放态下输入交还界面按钮。
> 键位一律物理键码直判（`Key.W` 一族），不落 `project.godot` 的 InputMap（零配置依赖）。

| 输入 | 门面调用 | 语义 |
|:--|:--|:--|
| W / S | `Stash_Axis` | 相机水平前向 ± |
| A / D | `Stash_Axis` | 相机水平右向 ∓ |
| WASD 组合 | `Stash_Axis` | 本地矢量先归一（对角线 → 1/√2）· 模恒 1000 · 再按相机水平基展开成世界轴 |
| 鼠标左键 按下 / 松开 | `Stash_Intent(Attack_Start / Attack_End)` | 攻击 |
| 鼠标右键 按下 / 松开 | `Stash_Intent(Guard_Start / Guard_End)` | 防御 |
| Q 按下（非回声） | `Stash_Intent(Lock_Target)` · `Arg_1 = 0` | 锁定 / 取消锁定 |
| 鼠标移动 | 外观层自持 | 转镜头 yaw / pitch |
| Esc | 外观层自持 | 切换鼠标捕获 |

**轴是状态不是事件**：每宿主帧投一次（无输入即投 0）；`TG_Input_Buffer` 交换后轴值从前缓冲继承——帧泵一宿主帧补推多逻辑帧时，后续帧轴不归零。
**相机相对**：`Get_Camera_Ground_Axis` 取相机基向量投影到地面（含右肩偏置的 10.6° 偏斜）——W 的方向即画面「上」在世界里的方向。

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

冒烟链（2026-12-25 实测）：`main_menu` → `test_list`（15）→ `main_menu`（30）→ `modal.info scroll=0..7`（45 起每 39 帧一档）→ `test_list`（380）→ `state.3d_act`（395）→ hero `idle`（398）→ `attack`（411）→ `hit=1 hp=2`（412，攻击胶囊撞靶，只中一次）→ `idle`（430）→ **W 键按下（450）** → `move`（451 起每帧 posx +78 · camz −14 —— 相机水平前向含右肩偏置）→ `idle`（471 · posx 0→1560）→ Back_Main（500：销毁四单元 → 501 退出步 → 502 `main_menu`）→ `test_list`（530）→ `state.3d_act` 重入（545）→ `idle`（547，hit=0 hp=3 块重建）→ `attack`（580）→ `hit=1 hp=2`（582）→ `idle`（600）→ **D 键按下（640）** → `move`（641 起每帧 posx +14 · camz +78）→ `idle`（661 · posx 0→280 · camz 900→2460）→ 帧 700 注入鼠标横移（`Input.ParseInputEvent`）→ 相机按 yaw 偏转（headless 合成 motion 放大 ~30× → yaw ≈ −30 rad ≡ 1.416 rad）→ **W 键（720）** → `move`（721 起每帧 posx −2 · camz −80 —— 相机相对：方向与相机水平前向一致）→ `idle`（741）→ **鼠标左键按下（760）** → `attack`（761）· `hit=2 hp=1`（762）→ **W 键（768–778 · 攻击态内移动）** → 角色仍在 `attack` 态、位置按相机前向变化（每帧 posx −2 · camz −80；攻击胶囊碰撞自毁后不再写空槽）→ 松开左键（770）→ `Attack_End`（无对应转移 · 静默）→ **鼠标右键 按下 / 松开（772 / 776）** → `Guard_Start` / `Guard_End`（无对应转移 · 静默）→ `idle`（780）→ **Q 键（790）** → `Lock_Target`（op=12 · 无对应转移 · 静默）→ `quit_by_view`（831，退出意图经画面帧回传），退出码 0。

冒烟判据行 `[TG][smoke][input]`（本次实测 `w_dx=1482 w_dy=-266 d_dy=1482 rel_dx=-38 rel_dy=-1520 lmb=attack`）：`w_dx / w_dy` = W 段位移 · `d_dy` = D 段位移 · `rel_dx / rel_dy` = 相机相对段位移 · `lmb` = 左键按下后读到的角色状态名（应为 `attack`）· `atk_dx` = 攻击态内移动段位移（非 0 即攻击胶囊自毁后仍在攻击态内移动过）。WASD 段走合成按键（`Input.ParseInputEvent` → `Input.IsKeyPressed` → `Poll_Act_Axis`），不再直投 `Stash_Axis`。

冒烟 key 含 `wire=`（线框线段数：组数 2 → 152 · 组数 3 → 256 · 无组 0）· `enter=`（列表页 `Btn_Enter_Act` 在树可见 · 仅 test_list 段 True）· `camx=` / `camz=`（越肩相机位置千分位：yaw = 0 时 `camx = posx − 4795` · `camz = 位置Y + 900` · 千分位定点换算取整）。

## 工程入口

| 项 | 位置 |
|:--|:--|
| 引擎 | Godot 4.7.2-stable .NET（`mono_win64`）· 编辑器 `C:\Users\ASUS\Desktop\Work\Godot\`（`Godot_v4.7.2-stable_mono_win64.exe` / 验收走 `_console.exe`） |
| 引擎工程 | `project.godot`（`config/features` = 4.7 / C# / Forward Plus · `assembly_name` = `TG_View`） |
| 解决方案 | `TG_View.sln` |
| 编译工程 | `TG_View.csproj`（`Godot.NET.Sdk/4.7.2`） |
| 主场景 | `scenes/Main.tscn` |
| 引用 | `TG_Game`（逻辑层门面）· `Keel_Godot`（外观复用库 · 只引 SDK）——**不引 Keel_Main** |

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
