# Data — 仓库样例数据

> 地图与装饰物的**样例数据目录**（装配期装载的外部静态数据 → `docs/map-file.md`）。

## 文件

| 文件 | 类型 | 消费方 | 说明 |
|:--|:--|:--|:--|
| `map_base.bin` | `Kind:Map` · 二进制 | 逻辑层（`I_Runtime.Load_Map`） | 世界底图：通行等级图（子格 2 bit）/ 地形半字节 / 顶点高度 |
| `map_base.summary.txt` | `Kind:Map_Summary` · 文本 | 人读与 diff | 尺寸 / 格距 / 障碍计数 / 高度范围 / 地形格数 |
| `map_act.bin` | `Kind:Map` · 二进制 | TG 3D ACT 测试场景（`TG_Session` 启动 `Load_Map`） | 16×16 测试图：外圈不可步行（墙）· 中心山（顶点高 250 / 500 / 750）· 地形 grass |
| `deco_base.bin` | `Kind:Deco_Set` · 二进制 | 编辑器（`I_Runtime.Load_Deco_Set`）· 外观层 | 纯外观装饰物：实例表（类型住 `entity_base.txt` 统一类型表） |
| `deco_base.summary.txt` | `Kind:Deco_Summary` · 文本 | 人读与 diff | 实例总数 / 各类型条数 |

## 由来

`map_base` / `deco_base` 由测试工程 `TG_Game/Game/TG_Map_Gen.cs` 与 `TG_Deco_Gen.cs` **确定性生成**后经
`TG_Map_Export` / `TG_Deco_Export` 一次导出。宿主首次启动时若两个 `.bin` 缺失即自动生成并落盘——
本目录存在（至少含本文件）时，导出落在仓库根；目录不存在则落到可执行目录下的 `Data/`。

`map_act.bin` 由一次性生成器（`KSM_Map_Local` → `ED_Map_Edit_Model` → `ED_Map_Writer.Encode`）写出，生成器用完即删（不驻仓）。

## 约定

- **二进制本体不入 diff 审阅**——要看内容看伴生摘要；改地图请改生成器或换编辑器导出，不手改二进制。
- 文件名固定，多地图 / 多装饰物集属后续扩展，届时按清单文件寻址。
- 文件格式规范 → `docs/map-file.md`；地图装载入口 → `I_Runtime.Load_Map`。
