# Keel_Main — 框架实现

接口树 `Keel_Tree` 的实现本体：引 Tree，不引其他实现，引擎无关。

## 形态

| 项 | 定案 |
|:--|:--|
| TFM | `net10.0` |
| 引用 | 仅 `Keel_Tree` + BCL；零第三方 NuGet；不引 GodotSharp |
| public 面 | **等于 Tree 契约面**——Tree 未声明的功能不得以 public 出现，细节一律 internal |
| 版本 | 框架版本（内部各模块同版本，一起发布、一起验收） |
| 测试 | `Keel_Main.Tests`——契约测试 + 单元测试 |

## 规则

1. 只实现 Tree 已声明的契约；要新增对外能力，先改 Tree（Tree 先行）
2. 对外交付走 `public/<批次>/` 裸 dll（**不做 NuGet 包**）；仓库内一律 ProjectReference
3. 装配归宿主——本工程不提供组合根、不做反射发现、不做运行时热插拔

## 待定义

- 内部模块划分与模块清单（project.md 待决 2，莎逐条定义）
