# Keel_Tree — 接口树（契约本体）

对外契约的唯一载体：**零实现、零第三方依赖、零工程引用**。成员、宿主、游戏项目与框架对话，只经由本程序集。

## 形态

| 项 | 定案 |
|:--|:--|
| TFM | `net10.0` |
| 引用面 | 只含 BCL——核验以引用来源为准：`obj/project.assets.json` 的 `"libraries"` 段为空（零包），`frameworkReferences` 只有 `Microsoft.NETCore.App` |
| 内容 | 接口、契约数据结构、格式常量（`Format_Keys`）、协议版本常量；**XML 注释即契约正文**（`GenerateDocumentationFile=true`） |
| 测试 | 不配 `Tests`——零实现，用结构哨兵核验 |
| 版本 | 协议版本（对外唯一基准）：兼容新增 → MINOR+1；破坏性变更 → MAJOR+1 |

## 规则

1. **契约先于实现**——功能先在本程序集成形，`Keel_Main` / 外部成员 / 宿主再对着它落地（流程见 `Project/Keel/project.md`「开发流程（Tree 先行）」）
2. **实现不得反向塑形 Tree**——要改树就回到方案层，不在实现侧打补丁
3. **每个接口至少两个可满足者**——只有 `Keel_Main` 能满足的接口不是契约，应下沉进 Main
4. **public 面即契约全集**——不存在契约之外的 public 成员

## 待定义

- 接口族细分（project.md 待决 3）
- 端口全集（project.md 待决 5）
