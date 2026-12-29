# Step 7: 生成场景脚本

## 设置指南 — 目录

- [Step 1: 生成设置资源](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及启动流程](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 连接场景并启动应用](./step8.md)
- [Step 9: 对话框（ScreenStack）](./step9.md)

---

### 7-1. 生成脚本

Lighthouse 附带了用于生成场景样板代码的编辑器窗口。

打开 **Lighthouse > Generate > Open Scene scripts generator**，为以下每个场景点击 **Generate**：

| Scene Type | Template Preset | Base Class | Scene Name |
|---|---|---|---|
| `MainScene` | 主场景用的默认模板 | `CanvasMainSceneBase` | `Title` |
| `MainScene` | 主场景用的默认模板 | `CanvasMainSceneBase` | `Home` |
| `ModuleScene` | 模块场景用的默认模板 | `CanvasModuleSceneBase` | `Background` |

场景名称必须与 [Step 6](./step6.md) 中场景文件的名称相同，因为生成的脚本会使用该名称的 ID。

带有 UI 的场景使用 `CanvasMainSceneBase` / `CanvasModuleSceneBase`，不使用 Canvas 的场景使用 `MainSceneBase` / `ModuleSceneBase`。

> 项目存在编译错误时无法使用此窗口，因为它从已编译的脚本中读取基类。

### 7-2. 生成的文件

脚本生成在 **Scene Script Output Directory Asset** 所指定的文件夹中。以场景 `Home` 为例：

| `MainScene/Home/` 中的文件 | 职责 |
|---|---|
| `HomeScene.cs` | 场景类。持有 ID 和跳转数据（`HomeScene.HomeTransitionData`），并在场景准备时和进入时调用 Presenter |
| `HomeLifetimeScope.cs` | 场景的 DI 作用域。注册其他三个类 |
| `HomePresenter.cs`、`IHomePresenter.cs` | 场景的逻辑。`Setup()` 只调用一次，`OnEnter()` 在每次进入场景时调用 |
| `HomeView.cs`、`IHomeView.cs` | 对场景 UI 的引用 |

模块场景的文件构成相同。它的场景类是 `BackgroundModuleScene`，没有跳转数据：模块场景跟随主场景的跳转。

这些文件属于产品，可以随意修改。对于已经修改过的场景，如果再次点击 **Generate**，对话框会列出将被覆盖的文件。点击 **Cancel** 时，所有文件都保持不变。

> 自行创建的抽象基类会自动出现在 **Base Class** 中。  
> 如需生成其他结构的脚本，请通过 **Assets > Create > Lighthouse > Scene Script Template** 创建模板，并添加到 `GenerateSettings` 的 **Scene Script Templates**。可用的占位符会显示在模板的 Inspector 中。
