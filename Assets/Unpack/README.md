# Unpack（不打包资产目录）

本目录用于存放**不参与最终构建打包**的资产，例如：

- `ArtPacks/`：当前未被引用的美术素材包、美术原稿与参考图
- `Legacy/`：已废弃但暂留备查的旧版配置、旧预制体副本
- `Scenes/`：未加入 Build Settings 的测试场景与原型场景

## 使用约定

1. **为什么不会被打进包体**：本目录位于 `Assets/Resources/` 之外，且其下的场景不加入 `EditorBuildSettings`。只要不被构建场景（`MainScene.unity`）或 `Assets/Resources/` 中的预制体/配置直接或间接引用，Unity 打包时会自动排除此目录中的所有资源。
2. **启用某项资产时**：如需正式使用其中的图片、音效或预制体，请将其（连同 `.meta` 文件）移入 `Assets/Art/`、`Assets/Audio/` 或 `Assets/Resources/Prefabs/` 等正式目录，避免构建包反向依赖 `Unpack/`。
3. **不要放运行时 `.cs` 脚本**：Unity 默认会编译 `Assets/` 下的所有 `.cs` 文件，调试或编辑器脚本请放至 `Assets/Scripts/Debug/` 或 `Assets/Scripts/Editor/`。
