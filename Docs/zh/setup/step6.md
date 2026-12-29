# Step 6: 创建场景文件并注册到 Build Settings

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

### 6-1. 创建场景文件

使用 **Empty** 模板创建三个场景，并保存到 `Assets/YourProduct/Runtime/Scene`：

```
Scene/
├── Launcher.unity                       （Step 5）
├── MainScene/
│   ├── Title/Title.unity
│   └── Home/Home.unity
└── ModuleScene/
    └── Background/Background.unity
```

主场景是画面的内容。模块场景是多个画面共用的部分，例如背景或页眉。

> 请务必使用 **Empty** 模板。其他模板会添加不在 Lighthouse 摄像机栈中的摄像机，以及第二个 Audio Listener。为显示 3D 或 2D 世界的场景添加摄像机的方法，请参阅 [SceneCameraManager](../readme.md#scenecameramanager)。

Lighthouse 的 `SceneIdGenerator` 通过场景路径中所含的关键字来判断类型：

| 类型 | 路径中须包含的关键字 | 示例 |
|---|---|---|
| 主场景 | `MainScene` | `Assets/.../Scene/MainScene/Home/Home.unity` |
| 模块场景 | `ModuleScene` | `Assets/.../Scene/ModuleScene/Background/Background.unity` |

关键字可以出现在路径中的任何位置。路径同时包含两个关键字的场景，会得到两种类型的 ID。不使用的那个 ID 不会造成任何影响。

### 6-2. 注册场景

1. 从 Unity 菜单打开 **File > Build Profiles**，选择 **Scene List**。本指南将这个列表称为 Build Settings。
2. 将场景文件拖拽到列表中。
3. 将 `Launcher` 场景放置在 **index 0**。

```
Scene List:
  0: Assets/.../Scene/Launcher.unity          ← 必须放在首位
  1: Assets/.../Scene/MainScene/Title/Title.unity
  2: Assets/.../Scene/MainScene/Home/Home.unity
  3: Assets/.../Scene/ModuleScene/Background/Background.unity
```

> 当这个列表发生变更时，`SceneIdGenerator` 会自动重新生成 `LighthouseGenerated` 文件夹中的 `YourProductMainSceneId` / `YourProductModuleSceneId` 类。ID 的名称与场景文件的名称相同。编号由列表中的顺序决定，调整顺序后会改变。保存 ID 时，请使用 `Name`，而不是编号。

### 6-3. 手动生成

若自动生成未触发，可从以下菜单手动执行：

- **Lighthouse > Generate > Auto > Generate "MainSceneId" manually**
- **Lighthouse > Generate > Auto > Generate "ModuleSceneId" manually**
