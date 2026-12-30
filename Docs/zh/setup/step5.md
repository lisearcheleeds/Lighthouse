# Step 5: Launcher 场景及启动流程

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

### 5-1. 创建 Launcher 场景

Launcher 场景是应用程序的**入口场景**。  
Unity 启动时最先加载，是 VContainer 生成 `RootLifetimeScope` 的起点。  
场景本身不放置游戏逻辑，尽量保持空场景。

通过 **File > New Scene** 使用 **Empty** 模板创建场景，并保存为 `Assets/YourProduct/Runtime/Scene/Launcher.unity`。

Lighthouse **将 Build Settings 中 index 0 的场景视为 Launcher 场景**（参见 [Step 6](./step6.md)）。无需设置场景名称。

### 5-2. 启动与重启的流程

启动和重启的流程由 Lighthouse 的 `IApplicationLauncher`（实现为 `ApplicationLauncher`）负责。  
产品只需实现 `IApplicationLaunchProcess`，编写各个步骤中要执行的逻辑。

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  * 仅首次              ├── 等待正在执行的场景跳转完成
  ├── OnLaunch()                             ├── 画面上场景的 SaveSceneState()
  ├── 跳转到第一个场景                       ├── OnPreReboot()
  │     (GetEntryTransitionData)             ├── 场景的 OnLeave() 和 OnUnload()
  └── 卸载 Launcher 场景                     ├── 以 Single 方式加载 Launcher 场景
                                             ├── OnFirstLaunch()  * 仅在尚未成功过时
                                             ├── OnLaunch()
                                             ├── 跳转到第一个场景
                                             └── 卸载 Launcher 场景
```

- `Launch()` / `Reboot()` 会在跳转到第一个场景以及卸载 Launcher 场景**完成之后**才结束。
- `IApplicationLaunchProcess` 的各步骤和首次跳转抛出的异常会原样传递给调用方。不会自动重试。
- `Launch()` 只能调用一次。如果启动失败（例如网络断开），应用会停留在空的 Launcher 场景。请用 `Reboot()` 重新开始。
- `Reboot()` 不会重新创建 Root / Product 的 LifetimeScope（它们保持 `DontDestroyOnLoad` 状态）。

`IApplicationLaunchProcess` 需要指定产品的首个场景，因此在 [Step 8](./step8.md) 中实现。

> 不要将 `IApplicationLauncher` 注入到 `IApplicationLaunchProcess` 的实现中，否则会产生循环依赖。

### 5-3. 重启

在返回标题画面、跳转过程中发生异常等情况下，调用 `IApplicationLauncher.Reboot()`。

```csharp
try
{
    await sceneManager.TransitionScene(new HomeScene.HomeTransitionData());
}
catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))
{
    // 跳转过程中发生异常后，无法保证场景与数据的一致性，因此重启
    await applicationLauncher.Reboot();
}
```

- 跳转途中应用（在编辑器中为 Play Mode）结束时，跳转会抛出 `OperationCanceledException`。这不是失败，请像上面的示例那样把它排除在重启之外。
- 无法开始的请求（例如在其他跳转或重启执行过程中的调用）会以 `LHSceneTransitionRefusedException` 被拒绝（参见[列表](../readme.md#被拒绝的请求)）。此时什么都没有改变，因此也请把它排除。
- 在场景跳转过程中调用时，会等待跳转结束后再重启。因此，请**不要**在 `OnEnter` 等场景跳转处理内部 await `Reboot()`（跳转无法结束，会一直等待）。从这些地方调用时，请使用 `Reboot().Forget()`。

全部规则请参阅[启动与重启](../readme.md#启动与重启)。

### 5-4. 完整启动流程

```
Unity 启动
  └── 加载 Launcher 场景（index 0）
        └── VContainerSettings 自动实例化 RootLifetimeScope Prefab
              └── RootEntryPoint.Start()
                    └── 将 ProductLifetimeScope Prefab 实例化为子作用域
                          └── ProductEntryPoint.StartAsync()
                                ├── 向场景管理器注册父作用域
                                ├── 初始化语言
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── 跳转到第一个场景 → 卸载 Launcher 场景
```

### 从 1.0.x 迁移

在 1.0.x 的设置指南中，产品侧实现了 `ILauncher` / `Launcher`，并直接调用 Unity 的 `SceneManager`。从 1.1.0 开始由 Lighthouse 完成这些工作。请按如下方式替换。

1. 删除产品的 `ILauncher` / `Launcher`，将其中的逻辑移到 `IApplicationLaunchProcess` 的实现中。
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - `TransitionNextScene()` 的跳转目标 → `GetEntryTransitionData()`
   - 在 `Reboot()` 中 `PreReboot()` 之前进行的清理 → `OnPreReboot()`
2. 在 `ProductLifetimeScope` 中注册 `ApplicationLauncher`。
3. 将 `ProductEntryPoint` 以及调用重启的代码改为使用 `IApplicationLauncher`。
4. 确认 Launcher 场景位于 Build Settings 的 index 0。
