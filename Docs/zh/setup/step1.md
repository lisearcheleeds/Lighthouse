# Step 1: 生成设置资源

## 设置指南 — 目录

- [Step 1: 生成设置资源](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及启动流程](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./step8.md)
- [Step 9: 对话框（ScreenStack）](./step9.md)

---

### 1-1. 创建文件夹和程序集定义

创建以下文件夹：

```
Assets/
└── YourProduct/
    └── Runtime/
        ├── Scene/
        ├── Scripts/
        │   ├── LighthouseGenerated/   ← 生成的场景 ID 和对话框工厂
        │   └── View/
        │       ├── Dialog/            ← 生成的对话框脚本
        │       └── Scene/             ← 生成的场景脚本
        └── StaticResources/
```

在 `Assets/YourProduct/Runtime/Scripts` 中创建名为 `YourProduct.Runtime` 的程序集定义，内容如下：

```json
{
    "name": "YourProduct.Runtime",
    "references": [
        "Lighthouse.Runtime",
        "LighthouseExtends.Addressable.Runtime",
        "LighthouseExtends.Animation.Runtime",
        "LighthouseExtends.Font.Runtime",
        "LighthouseExtends.InputLayer.Runtime",
        "LighthouseExtends.Language.Runtime",
        "LighthouseExtends.ScreenStack.Runtime",
        "LighthouseExtends.TextMeshPro.Runtime",
        "LighthouseExtends.TextTable.Runtime",
        "LighthouseExtends.UIComponent.Runtime",
        "UniTask",
        "VContainer",
        "Unity.InputSystem",
        "Unity.TextMeshPro",
        "UnityEngine.UI"
    ]
}
```

> 程序集定义是必需的。Unity 不会自动引用 Lighthouse 的程序集，因此程序集定义以外的脚本无法使用它们（`CS0246`）。出于同样的原因，生成的脚本也必须位于这个文件夹中。  
> 即使保留了对未安装的包的引用，也不会有问题。

### 1-2. 生成 GenerateSettings

从 Unity 菜单选择 **Lighthouse > Settings > GenerateSettings**。

将生成 `Assets/Settings/Lighthouse/GenerateSettings.asset`。

在 Inspector 中配置以下字段：

| 字段 | 说明 | 本指南中的值 |
|---|---|---|
| Product Name Space | 生成的类的根命名空间 | `YourProduct` |
| Generated File Directory Asset | 场景 ID 的输出文件夹。为空时不会生成场景 ID | `Scripts/LighthouseGenerated` |
| Main Scene Id Prefix | MainSceneId 类名的前缀 | `YourProduct` |
| Module Scene Id Prefix | ModuleSceneId 类名的前缀 | `YourProduct` |
| Scene Script Output Directory Asset | 场景脚本的输出文件夹 | `Scripts/View/Scene` |
| Scene Script Templates | 用于生成场景脚本的模板资源 | 保持默认 |

将对应的文件夹拖拽到这两个文件夹字段中。

### 1-3. 生成 SceneEditSettings

从 Unity 菜单选择 **Lighthouse > Settings > SceneEditSettings**。

将生成 `Assets/Settings/Lighthouse/SceneEditSettings.asset`。

> **说明：** `SceneEditSettings` 也可能在编辑器启动时自动生成。  
> 如果文件已存在，则不会被覆盖。

在 Inspector 中确认并配置以下字段：

| 字段 | 说明 | 默认值 |
|---|---|---|
| Enable Scene Edit Process | 启用/禁用场景编辑时的自动更新 | `true` |
| Canvas Scene Editor Only Object | 编辑 Canvas 场景时使用的编辑器专用对象 Prefab（见下文） | 无 |
| Editor Only Object Name | 放置在场景中的对象名称 | `__EditorOnly__` |

### 1-4. 创建 CanvasSceneObject 和 CanvasSceneEditorOnlyObject Prefab

应用中只有一个 UI 摄像机和一个 EventSystem，由所有场景共用。将它们制作为 Prefab 后，在编辑器中编辑场景时也能使用同一个摄像机。

**1. 创建 `CanvasSceneObject.prefab`**，位置为 `Assets/YourProduct/Runtime/StaticResources/LighthouseImplement`：

```
CanvasSceneObject        LHCanvasSceneObject
├── SceneCamera          Camera, SceneCamera, UICameraFallback
└── EventSystem          EventSystem, InputSystemUIInputModule
```

| 组件 | 字段 | 值 |
|---|---|---|
| Camera | Projection | Orthographic |
| Camera | Background Type | Solid Color |
| Camera | Culling Mask | `UI`。如果包含其他图层，3D 对象会被绘制两次 |
| SceneCamera | Scene Camera Type | `CameraUI` |
| SceneCamera | Bind Camera | 同一 GameObject 上的 Camera |
| UICameraFallback | Background Color | 黑色。两个场景中任意一个拥有专用摄像机时，在场景跳转期间 UI 会绘制在该颜色之上 |
| LHCanvasSceneObject | Ui Camera | `SceneCamera` |
| LHCanvasSceneObject | Ui Event System | `EventSystem` |

> 通过 **GameObject > UI (Canvas) > Event System** 创建的 EventSystem 会带有正确的输入模块。整个应用需要且只能有一个 Audio Listener。如果场景的摄像机上没有 Audio Listener，请保留 Unity 为新摄像机添加的那一个。

**2. 在同一文件夹中创建 `CanvasSceneEditorOnlyObject.prefab`**，其中包含第一个 Prefab：

```
CanvasSceneEditorOnlyObject      DefaultCanvasSceneEditorOnlyObject
└── CanvasSceneObject            （CanvasSceneObject.prefab 的实例）
```

将这个子对象设置到 `DefaultCanvasSceneEditorOnlyObject` 的 **Lh Canvas Scene Object**。

**3. 将 `CanvasSceneEditorOnlyObject.prefab` 设置到** `SceneEditSettings` 的 **Canvas Scene Editor Only Object**。

> 打开包含 `CanvasMainSceneBase` 或 `CanvasModuleSceneBase` 的场景（[Step 8](./step8.md)）时，编辑器会在其中放置此 Prefab，因此在编辑时也可以通过 UI 摄像机查看该场景的 UI。该对象不会随场景保存，在 Play Mode 中也不存在。`CanvasSceneObject.prefab` 在 [Step 4](./step4.md) 中还会用于运行时。
