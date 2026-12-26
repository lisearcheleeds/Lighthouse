# Step 5: Launcher 场景及 Launcher 实现

## 设置指南 — 目录

- [Step 1: 生成设置资产](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及 Launcher 实现](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./step8.md)

---

### Launcher 场景的职责

Launcher 场景是应用程序的**入口场景**。  
Unity 启动时最先加载，是 VContainer 生成 `RootLifetimeScope` 的起点。  
场景本身不放置游戏逻辑，尽量保持空场景。

Lighthouse **将 Build Settings 中 index 0 的场景视为 Launcher 场景**（参见 [Step 6](./step6.md)）。无需设置场景名称。

```
Build Settings:
  0: Launcher      ← 启动时最先加载的场景
  1: （各游戏场景）
```

### 启动与重启的流程

启动和重启的流程由 Lighthouse 的 `IApplicationLauncher`（实现为 `ApplicationLauncher`）负责。  
产品只需实现 `IApplicationLaunchProcess`，编写各个时机要执行的处理。

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  ※仅首次               ├── 等待正在执行的场景跳转完成
  ├── OnLaunch()                             ├── OnPreReboot()
  ├── 跳转到第一个场景                       ├── ISceneManager.PreReboot()
  │     (GetEntryTransitionData)             ├── 以 Single 方式加载 Launcher 场景
  └── 卸载 Launcher 场景                     ├── OnFirstLaunch()  ※仅在从未成功过时
                                             ├── OnLaunch()
                                             ├── 跳转到第一个场景
                                             └── 卸载 Launcher 场景
```

- `Launch()` / `Reboot()` 会在跳转到第一个场景以及卸载 Launcher 场景**完成之后**才结束。
- 各处理中的异常会原样传递给调用方。不会自动重试。
- `Reboot()` 不会重新创建 Root / Product 的 LifetimeScope（它们保持 `DontDestroyOnLoad` 状态）。

### 实现 IApplicationLaunchProcess

```csharp
public interface IApplicationLaunchProcess
{
    UniTask OnFirstLaunch(CancellationToken cancellationToken);  // 应用运行期间只需执行一次的处理
    UniTask OnLaunch(CancellationToken cancellationToken);       // 每次启动和重启时执行的处理
    UniTask OnPreReboot(CancellationToken cancellationToken);    // 重启前产品侧的清理
    TransitionDataBase GetEntryTransitionData();                 // 最先跳转到的场景
}
```

实现示例：

```csharp
public sealed class LaunchProcess : IApplicationLaunchProcess
{
    UniTask IApplicationLaunchProcess.OnFirstLaunch(CancellationToken cancellationToken)
    {
        // 仅首次启动时需要的处理（构建缓存等）
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
    {
        // 每次启动时需要的处理（加载主数据等）
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
    {
        // 重启前的清理（断开通信、丢弃游戏状态等）
        return UniTask.CompletedTask;
    }

    TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
    {
        return new SplashTransitionData();
    }
}
```

> 不要将 `IApplicationLauncher` 注入到 `IApplicationLaunchProcess` 的实现中，否则会产生循环引用。

### DI 注册与启动

将 `ApplicationLauncher` 和产品的 `IApplicationLaunchProcess` 实现注册到 `ProductLifetimeScope`（参见 [Step 4](./step4.md)）。

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

从 `ProductEntryPoint` 调用 `Launch()`。

```csharp
await applicationLauncher.Launch(cancellation);
```

### 重启

在返回标题画面、跳转过程中发生异常等情况下，调用 `IApplicationLauncher.Reboot()`。

```csharp
try
{
    await sceneManager.TransitionScene(new HomeTransitionData());
}
catch (Exception e) when (e is not OperationCanceledException)
{
    // 跳转过程中发生异常后，无法保证场景与数据的一致性，因此重启
    await applicationLauncher.Reboot();
}
```

- 跳转途中应用（在编辑器中为 Play Mode）结束时，跳转会抛出 `OperationCanceledException`。这不是失败，请像上面的示例那样把它排除在重启之外。
- 在场景跳转过程中调用时，会等待跳转结束后再重启。因此，请**不要**在 `OnEnter` 等场景跳转处理内部 await `Reboot()`（跳转无法结束，会一直等待）。从这些地方调用时，请使用 `Reboot().Forget()`。
- 在重启过程中再次调用 `Reboot()`，会一同等待正在执行的重启完成。重启不会重复执行。
- 在 `Launch()` 执行过程中调用 `Reboot()` 会抛出 `InvalidOperationException`。`Launch()` 因异常结束后可以调用 `Reboot()`。
- 调用两次 `Launch()` 会抛出 `InvalidOperationException`。
- 无需直接调用 `ISceneManager.PreReboot()`。在场景跳转过程中调用会抛出 `InvalidOperationException`。

### 完整启动流程

```
Unity 启动
  └── 加载 Launcher 场景（index 0）
        └── VContainerSettings 自动生成 RootLifetimeScope Prefab
              └── RootEntryPoint.Start()
                    └── 将 ProductLifetimeScope Prefab 作为子作用域生成
                          └── ProductEntryPoint.StartAsync()
                                ├── 向场景管理器注册父作用域
                                ├── 语言初始化
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── 跳转到第一个场景 → 卸载 Launcher 场景
```

### 从 1.0.x 迁移

在 1.0.x 的设置指南中，产品侧实现了 `ILauncher` / `Launcher`，并直接调用 Unity 的 `SceneManager`。在 1.1.0 中按如下方式替换。

1. 删除产品的 `ILauncher` / `Launcher`，将其处理移到 `IApplicationLaunchProcess` 的实现中。
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - `TransitionNextScene()` 的跳转目标 → `GetEntryTransitionData()`
   - 在 `Reboot()` 中 `PreReboot()` 之前进行的清理 → `OnPreReboot()`
2. 在 `ProductLifetimeScope` 中注册 `ApplicationLauncher`。
3. 将 `ProductEntryPoint` 以及调用重启的地方替换为 `IApplicationLauncher`。
4. 确认 Launcher 场景位于 Build Settings 的 index 0。
