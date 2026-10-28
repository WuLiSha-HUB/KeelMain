# Keel_Host_Godot — 测试宿主

Godot 工程形态的测试宿主，是两个宿主对照实证之一：同一份 KeelMain dll，在引 GodotSharp 的宿主与不引 Godot 的观测工具里行为一致。

**状态：目录占位，工程待建。** 两点待办：

1. **TFM 兼容性实测**——Keel 定 `net10.0`；本机现有 Godot 工程用 `Godot.NET.Sdk/4.7.0` + `net8.0`。Godot 4.7 能否吃 `net10.0` 未验证，须实测后再定宿主的 TFM（若宿主只能到 net8.0，则 Keel 产物需降 TFM 或改多目标——这是技术前提级问题，不猜）。
2. **工程由 Godot 编辑器生成**——`project.godot` 与 csproj 由编辑器创建，不手写。
