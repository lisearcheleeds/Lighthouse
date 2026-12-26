# Lighthouse — 功能参考

## 目录

- [场景系统](#场景系统)
  - [注册](#注册)
  - [SceneGroup](#scenegroup)
  - [TransitionDataBase](#transitiondatabase)
  - [场景基类](#场景基类)
  - [SceneBase 生命周期](#scenebase-生命周期)
  - [过渡类型](#过渡类型)
  - [过渡阶段管线](#过渡阶段管线)
  - [场景拦截](#场景拦截)
  - [返回导航](#返回导航)
  - [当前主场景](#当前主场景)
  - [被拒绝的请求](#被拒绝的请求)
  - [被取消的过渡](#被取消的过渡)
  - [启动与重启](#启动与重启)
  - [SceneCameraManager](#scenecameramanager)
  - [Play Mode 起始场景（仅限编辑器）](#play-mode-起始场景仅限编辑器)
  - [进入 Play Mode 时的编译保护（仅限编辑器）](#进入-play-mode-时的编译保护仅限编辑器)
- [ScreenStack](#screenstack)
  - [IScreenStackModule API](#iscreenstackmodule-api)
  - [调用失败时](#调用失败时)
  - [IScreenStackData](#iscreenstackdata)
  - [ScreenStackBase 生命周期](#screenstackbase-生命周期)
  - [Suspend / Resume](#suspend--resume)
  - [ScreenStackModuleProxy](#screenstackmoduleproxy)
  - [代码生成](#代码生成)
- [Addressable](#addressable)
- [Animation](#animation)
- [Language](#language)
- [Font](#font)
- [TextTable](#texttable)
- [TextMeshPro](#textmeshpro)
- [InputLayer](#inputlayer)
- [UIComponent](#uicomponent)

---

## 场景系统

**包名：** `com.lisearcheleeds.lighthouse`  
**额外依赖包：** VContainer · UniTask

场景系统是框架的核心。以栈的方式管理场景，并通过异步阶段管线执行过渡。

### 注册

在作为场景父级的作用域中注册以下全部内容。如果有遗漏，VContainer 会在启动时以异常的形式报告。

```csharp
// Lighthouse 的类
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// 产品的类：ISceneGroupProvider 和 IApplicationLaunchProcess
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

// ICanvasSceneObject（UI 摄像机）和 IInputBlocker。这两者是 UIComponent 包中的 LHCanvasSceneObject 和 LHInputBlocker
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
```

这些类和 Prefab 在 [设置指南](./setup.md) 中创建。

---

### SceneGroup

`SceneGroup` 是表示同时加载与卸载的场景集合的类。由一个或多个**主场景**及其对应的**模块场景**组合而成。

```csharp
// 示例：SceneGroup 的定义（实现 ISceneGroupProvider 并注册到 DI）
new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
{
    { YourProductMainSceneId.Home,    new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Setting, new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Detail,  new[] { YourProductModuleSceneId.Header } },
});
```

`SceneGroup` 的主场景会在进入该组时全部加载，并一直保留到离开该组为止。因此可以通过调整组的粒度来平衡性能与内存占用。

模块场景则跟随当前显示的主场景加载。下一个主场景不使用的模块，即使在同一组内也会被卸载，需要时再重新加载。在上面的示例中，每次从 `Detail` 过渡到 `Home` 都会加载 `Footer`。如果希望组内的过渡不加载任何场景，请让各主场景使用相同的模块。

未显示的主场景处于停用状态，因此不会调用 `Update`。而 VContainer 的入口点（`ITickable` 等）不属于任何游戏对象，只要场景处于加载状态就会一直运行。请让它们在 `OnEnter` 之前和 `OnLeave` 之后不做任何事。

---

### TransitionDataBase

指定过渡目标的数据类的基类。每次过渡都需要创建对应的派生类。

```csharp
public class HomeTransitionData : TransitionDataBase
{
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    // 将 CanTransition 设为 false 后，过渡和返回都不会前往此数据（会被跳过，不会抛出异常）
    // 将 CanBackTransition 设为 false 可将其从返回导航栈中排除

    // 若过渡前需要异步处理，可重写此方法
    // 抛出 LHSceneInterceptException 可重定向到其他场景
    public override async UniTask LoadSceneState(
        TransitionDirectionType direction, CancellationToken ct)
    {
        // 示例：检查认证并重定向到登录页面
        if (!await authService.IsLoggedIn(ct))
            throw new LHSceneInterceptException(new LoginTransitionData());
    }
}
```

| 属性 / 方法 | 说明 |
|---|---|
| `MainSceneId` | 过渡目标的主场景 ID |
| `CanTransition` | 设为 `false` 时不会前往此数据。`TransitionScene` 不做任何操作直接返回（不抛出异常），`BackScene` 会将其排除在返回候选之外 |
| `CanBackTransition` | 设为 `false` 时从 BackScene 的候选中排除 |
| `LoadSceneState(direction, ct)` | 过渡前的异步处理。拦截也在此处执行 |

---

### 场景基类

#### MainSceneBase\<TTransitionData\>

主场景所挂载的 MonoBehaviour 基类。

```csharp
public class HomeScene : MainSceneBase<HomeTransitionData>
{
    // 必须是放置该组件的场景的 ID
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    protected override async UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        // 使用过渡数据进行初始化
    }

    // 若需要在离开前保存状态，可重写此方法
    // 在这里无法重定向到其他场景（只能在 TransitionDataBase.LoadSceneState 中进行）
    public override UniTask SaveSceneState(CancellationToken ct) => UniTask.CompletedTask;
}
```

`OnEnter` 会启用放置该组件的游戏对象，`OnLeave` 会停用它。请把场景要显示的内容全部放在它的下面。场景文件中的其他根对象会一直保持启用，即使正在显示同一组的其他场景。

#### CanvasMainSceneBase\<TTransitionData\>

适用于拥有 UI Canvas 的主场景的基类。自动控制 `CanvasGroup` 的 Alpha 值（加载时=0，进入时=1，离开时=0）。需要 `CanvasGroup` 和 `SceneCanvasInitializer` 组件。

`SceneCanvasInitializer` 会把 UI 摄像机分配给列表中的 Canvas。**Plane Distance** 是这些 Canvas 与该摄像机的距离，对列表中的所有 Canvas 生效。为 `0` 时，每个 Canvas 保持自己的值。

#### ModuleSceneBase

多个主场景共享的模块场景（Header、Footer 等）的基类。根据 `SceneTransitionDiff` 自动切换游戏对象的 Active 状态。

每次过渡都会调用这些钩子，一直显示在画面上的模块也不例外。

- `Cross`：依次为 `OnEnter`、`InAnimation` 与 `OutAnimation`、`OnLeave`。在同一个 `SceneGroup` 内，出现或消失的模块也会被调用全部钩子
- `Exclusive`：依次为 `OutAnimation`、`OnLeave`、`OnEnter`、`InAnimation`

因此，在 `OnEnter` 中启用、在 `OnLeave` 中停用的内容，在 `Cross` 过渡之后会处于停用状态，即使模块仍然显示在画面上。在 `OnEnter` 中开始的订阅，会在 `OnLeave` 取消之前再开始一次。这类成对的处理请放在 `OnSetup` 和 `OnDestroy` 中。模块是否真的出现或消失，可以通过 `SceneTransitionDiff` 判断。以动画为例：

```csharp
// 一直显示的 Header 不播放动画
public override void ResetInAnimation(ISceneTransitionContext context)
{
    if (IsNew(context))
    {
        animator.ResetInAnimation();
    }
}

protected override UniTask InAnimation(ISceneTransitionContext context)
{
    return IsNew(context) ? animator.InAnimation() : UniTask.CompletedTask;
}

protected override UniTask OutAnimation(ISceneTransitionContext context)
{
    var isLeaving = context.SceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId);
    return isLeaving ? animator.OutAnimation() : UniTask.CompletedTask;
}

bool IsNew(ISceneTransitionContext context)
{
    return context.SceneTransitionDiff.ActivateSceneModuleIds.Contains(ModuleSceneId);
}
```

#### CanvasModuleSceneBase

带有 `CanvasGroup` Alpha 控制的模块场景基类。

---

### SceneBase 生命周期

所有场景基类所拥有的生命周期钩子。

| 方法 | 时机 | 备注 |
|---|---|---|
| `OnSetup()` | 仅首次进入时 | 一次性初始化。可以使用已注入的对象 |
| `OnLoad()` | Unity 加载场景之后、渲染之前 | 默认调用 `gameObject.SetActive(false)` |
| `OnEnter(context, ct)` | 进入时 | 每次都会调用。在此处接收 TransitionData |
| `InAnimation(context)` | 进入动画播放时 | 还有 `OnBeginInAnimation` / `OnCompleteInAnimation` |
| `OutAnimation(context)` | 离开动画播放时 | 还有 `OnBeginOutAnimation` / `OnCompleteOutAnimation` |
| `OnLeave(context, ct)` | 离开时 | 重启前也会调用。此时 `context.SceneTransitionDiff.NextMainSceneId` 为 `null` |
| `OnUnload()` | 场景组卸载时 | 重启前也会调用 |
| `OnSceneTransitionFinished(diff)` | 过渡的最后，动画之后 | `IsTransition` 仍为 `true`。若要从这里开始下一次过渡，请等到它变为 `false` |
| `ResetInAnimation(context)` | 加载阶段之后以及 `OnEnter` 之后 | 设置 InAnimation 的初始状态。每次过渡都会调用 |

从 `context`（`ISceneTransitionContext`）可以访问 `TransitionData`、`SceneTransitionDiff`、`TransitionDirectionType`、`TransitionType`、`CurrentHistoryEntryId`、`NextHistoryEntryId` 等。

#### 在哪里加载数据

| 位置 | 时机 | 下一个场景的状态 |
|---|---|---|
| 过渡数据的 `LoadSceneState` | 每次过渡时，离开当前场景之前 | 如果不在同一组，则尚未加载。过渡数据不会被注入任何对象 |
| `OnSetup()` | 首次 `OnEnter` 之前 | 不可见 |
| 重写的 `OnEnter(context, ct)`，在调用基类方法之前 | 每次进入时 | 不可见 |
| `OnEnter(data, context, ct)` | 在那之后 | 已经可见 |

启用场景的是 `OnEnter(context, ct)` 的基类方法。请在调用它之前加载场景所需的内容：

```csharp
protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken ct)
{
    var data = (ShopTransitionData)context.TransitionData;
    items = await itemRepository.LoadItems(data.ShopId, ct);

    // 场景在这里变为可见
    await base.OnEnter(context, ct);
}
```

如果上一个或下一个场景有自己的摄像机，在此期间用 UI 摄像机显示加载画面需要 `UICameraFallback`（参见 [SceneCameraManager](#scenecameramanager)）。

---

### 过渡类型

通过 `ISceneManager.TransitionScene` 的 `transitionType` 参数指定。

| 值 | 行为 |
|---|---|
| `Auto`（默认） | 在同一 SceneGroup 内选择 `Cross`，跨组时自动选择 `Exclusive` |
| `Exclusive` | 按顺序执行：OutAnimation → 旧场景离开 → 场景加载/卸载 → 新场景进入 → InAnimation |
| `Cross` | 并行交换旧场景和新场景。用于交叉淡入淡出动画 |

过渡到与当前主场景相同的 `MainSceneId` 会以 `LHSceneTransitionRefusedException` 被拒绝，不会开始。因为这会被当作同一组内的过渡处理，场景不会重新加载，并在停用状态下结束。拦截的重定向目标为当前场景时，会抛出 `InvalidOperationException`。`BackScene` 不会把当前场景选作返回目标。

---

### 过渡阶段管线

场景过渡由 **阶段（Phase）** 和 **步骤（Step）** 的两层结构组成。

**Exclusive 序列（默认）**

```
SaveCurrentSceneStatePhase  → 调用当前场景的 SaveSceneState
LoadNextSceneStatePhase     → 调用下一场景的 LoadSceneState（可拦截）
OutAnimationPhase           → 并行执行当前场景的 OutAnimation
LeaveScenePhase             → 调用当前场景的 OnLeave
LoadSceneGroupPhase         → 叠加加载下一场景组
UnloadSceneGroupPhase       → 卸载不需要的场景组
EnterScenePhase             → 调用下一场景的 OnEnter，并重建摄像机栈
InAnimationPhase            → 并行执行下一场景的 InAnimation
FinishTransitionPhase       → 通知 OnSceneTransitionFinished
CleanupPhase                → 卸载未使用的资源并执行 GC
```

**Cross 序列（默认）**

```
SaveCurrentSceneStatePhase
LoadNextSceneStatePhase
LoadSceneGroupPhase
EnterScenePhase
CrossAnimationPhase   → 并行执行旧场景的 Out 和新场景的 In
LeaveScenePhase
UnloadSceneGroupPhase
FinishTransitionPhase
```

通过自定义实现 `ISceneTransitionSequenceProvider` 并注册到 DI，可以自由定制阶段的顺序和内容。

---

### 场景拦截

使用 `LHSceneInterceptException` 可以在过渡过程中重定向到另一个场景。

```csharp
// 在 TransitionDataBase.LoadSceneState 中抛出
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    if (!isLoggedIn)
        throw new LHSceneInterceptException(new LoginTransitionData());
}
```

拦截仅在 `LoadNextSceneStatePhase` 执行期间有效。在其他阶段抛出会导致 `InvalidOperationException`。

重定向到的场景也可以再次重定向。连续超过 10 次时，过渡会以 `InvalidOperationException` 失败，因为互相重定向的场景永远不会结束。

---

### 返回导航

调用 `ISceneManager.BackScene()` 会遍历过渡历史栈以确定返回目标。

- `CanTransition = false` 或 `CanBackTransition = false` 的条目会被跳过
- 与当前场景 `MainSceneId` 相同的条目也不会作为返回目标
- 找不到返回目标时不做任何操作，栈也不变（例如 A → B（`CanBackTransition = false`）→ A 之后的 Back）
- 在过渡中（`IsTransition` 为 `true`）调用会抛出异常（参见[被拒绝的请求](#被拒绝的请求)）。调用前请检查 `IsTransition`

```csharp
// 返回上一个场景
await sceneManager.BackScene();

// 指定过渡类型后返回
await sceneManager.BackScene(TransitionType.Cross);
```

另外，通过为 `TransitionScene` 指定 `backMainSceneId` 参数，可以在过渡后将栈截断到指定场景，使从新场景调用 `BackScene` 时返回到该场景（适用于跳转到特定场景的快捷导航）。例如栈为 A → B → C 时，以 `backMainSceneId: A` 过渡到 D 后，栈变为 A → D。指定的场景不在栈中时，会在过渡开始前抛出 `LHSceneTransitionRefusedException`（不会发生过渡，栈也不变）。如果指定过渡目标场景本身，则会用新条目替换栈中该场景的条目及其之上的历史。

#### 历史条目与 ISceneHistory

返回历史的所有者只有 `SceneManager`。历史中的每个条目（一次访问）都有一个 `SceneHistoryEntryId`。即使是同一个 `MainSceneId`，每次访问的 ID 也不同。

- 过渡的 `context` 中包含离开的条目 `CurrentHistoryEntryId`（首次过渡时为 `null`）和进入的条目 `NextHistoryEntryId`。Forward 时是新的 ID，Back 时是返回目标那次访问的 ID
- 需要跟随历史的扩展通过 `ISceneHistory.AddObserver` 注册 `ISceneHistoryObserver`。从历史中移除的条目 ID 会按条目各通知一次。重复注册同一个 observer，或注销未注册的 observer，都会抛出异常
- 通知的对象是：Back 离开的条目、查找返回目标时跳过的条目、被拦截的 Back 的目标、通过 `backMainSceneId` 截断的条目。在过渡完成时一并通知
- `PreReboot()` 会通知所有剩余条目。以异常结束的过渡所涉及的条目，也在此时通知
- observer 抛出异常不会使过渡失败。异常会输出到日志，其余 observer 仍会收到通知

如果自行实现了 `ISceneTransitionContextFactory` 或 `ISceneTransitionController`，请添加 `currentHistoryEntryId` 和 `nextHistoryEntryId` 参数。

---

### 当前主场景

通过 `ISceneManager.CurrentMainSceneId` 可以获取当前主场景的 ID。

- 在过渡完成时更新。过渡期间仍为过渡前场景的 ID
- 通过拦截重定向时，为重定向目标的 ID
- 在首次过渡之前以及 `PreReboot()` 之后为 `null`

---

### 被拒绝的请求

`TransitionScene` / `BackScene` 不会静默丢弃以下请求，而是以 `LHSceneTransitionRefusedException` 拒绝。过渡不会开始，场景和历史都不变。

- 在其他过渡执行过程中（`IsTransition` 为 `true`）的调用
- 在重启过程中的调用（从调用 `Reboot()` 到 Launcher 场景加载完成为止）
- 过渡到当前主场景的 `TransitionScene`
- `backMainSceneId` 指定的场景不在历史中的 `TransitionScene`

`LHSceneTransitionRefusedException` 是 `InvalidOperationException` 的派生类。被拒绝的请求不会破坏任何东西，因此无需调用 `Reboot()`。

---

### 被取消的过渡

过渡被取消时，`TransitionScene` / `BackScene` 会抛出 `OperationCanceledException`。以下情况会取消过渡：应用（在编辑器中为 Play Mode）结束、持有 `SceneManager` 的作用域被销毁，或过渡内部的处理被取消。

- 传给 `LoadSceneState`、`OnEnter`、`OnLeave` 等的 `CancellationToken` 会在应用结束、作用域被销毁，或同一过渡中的其他处理失败时取消。请将它传给在其中 await 的处理。离开场景不会取消它，因此对于过渡之后仍要继续的处理，请使用 `destroyCancellationToken`
- 取消不视为失败：不会输出错误日志，`IsTransition` 恢复为 `false`，`CurrentMainSceneId` 仍为过渡前场景的 ID
- 被取消的 `BackScene` 已经将要离开的条目和返回目标移出历史。observer 会在下一次过渡完成时或 `PreReboot()` 时收到通知
- 捕获异常并调用 `Reboot()` 时，请排除取消和[被拒绝的请求](#被拒绝的请求)：`catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))`
- 如果应用仍在运行，而自己编写的处理被取消（例如以 `TaskCanceledException` 形式报告的超时），场景切换可能停在中途。请在该处抛出其他异常，以便调用方按失败处理
- 如果自行实现了 `ISceneTransitionController`，请不要吞掉 `OperationCanceledException`。正常返回会被视为过渡已完成

---

### 启动与重启

`IApplicationLauncher`（实现为 `ApplicationLauncher`）负责应用的启动与重启流程。产品只需实现 `IApplicationLaunchProcess`，编写各个时机的处理。Launcher 场景是 Build Settings 中 index 0 的场景。

| 方法 | 处理顺序 |
|---|---|
| `Launch()` | `OnFirstLaunch` → `OnLaunch` → 过渡到 `GetEntryTransitionData` 指定的场景 → 卸载 Launcher 场景 |
| `Reboot()` | 等待过渡完成 → 画面上场景的 `SaveSceneState` → `OnPreReboot` → 已加载场景的 `OnLeave` 和 `OnUnload` → 以 Single 方式加载 Launcher 场景 → `OnLaunch` → 过渡 → 卸载 Launcher 场景 |

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();  // IApplicationLaunchProcess 的实现

await applicationLauncher.Launch(cancellation);  // 从 ProductEntryPoint 调用
await applicationLauncher.Reboot();               // 返回标题画面、过渡中发生异常后等
```

- 两者都会在过渡和 Launcher 卸载结束后才完成，异常会传递给调用方。
- `OnFirstLaunch` 在成功一次之前，每次 `Reboot` 都会重新执行。
- 重启过程中调用 `Reboot()` 会合并到正在执行的重启中。在 `Launch()` 执行过程中调用 `Reboot()`，以及第二次调用 `Launch()`，都会抛出 `InvalidOperationException`。
- `Reboot()` 会等待场景过渡完成，因此不要在 `OnEnter` 等场景过渡处理内部 await 它（请用 `Forget()` 调用）。
- 从调用 `Reboot()` 到 Launcher 场景加载完成为止，输入会被阻止，新的过渡会被拒绝。在 `OnPreReboot` 中也不能进行过渡。在那里等待用户操作的对话框，请将 `IsSystem` 设为 `true`。
- 尚未完全进入的场景不会被保存。只要调用过场景的 `OnEnter`，即使它失败了，也会调用该场景的 `OnLeave`。
- 场景在保存或离开时抛出异常，会输出到日志并继续重启。`OnLeave` 和 `OnUnload` 合计最多等待 5 秒。`SaveSceneState` 没有时间上限，因此在其中进行通信时请自行设置时限。
- `OnPreReboot` 抛出异常时，重启就此结束，画面上的场景保持不变。传给 `Reboot()` 的 `CancellationToken` 也只能在 `OnPreReboot` 结束之前停止重启，之后会被忽略。
- 在场景过渡过程中调用 `ISceneManager.PreReboot()` 会抛出 `InvalidOperationException`。
- 如果自行实现了 `ISceneManager`、`IMainSceneManager`、`IModuleSceneManager` 或 `ISceneTransitionController`，请同时实现 `BeginReboot`、`GetLoadedScenes`、`BlockInput` 和 `UnblockInput`。如果沿用默认实现，重启时不会调用 `OnLeave` 和 `OnUnload`，输入和新的过渡也不会被阻止。

详情请参见 [设置指南 Step 5](./setup/step5.md)。

---

### SceneCameraManager

每次过渡时自动重建 URP 摄像机栈。

- 将主场景通过 `GetSceneCameraList()` 返回的摄像机按 `SceneCameraType` 和 `CameraDefaultDepth` 排序
- 第一个摄像机设为 **Base**，其余设为 **Overlay**
- UI 摄像机（Canvas 使用）始终作为最后一个 Overlay 添加

显示 3D 或 2D 世界的场景需要自己的摄像机。在 Camera 所在的 GameObject 上添加 `SceneCamera`，设置 **Scene Camera Type** 和 **Bind Camera**，并在主场景的 `GetSceneCameraList()` 中返回它。UI 会绘制在它之上。模块场景的摄像机不会被收集。

```csharp
public class BattleScene : CanvasMainSceneBase<BattleScene.BattleTransitionData>
{
    [SerializeField] SceneCamera battleCamera;

    public override ISceneCamera[] GetSceneCameraList()
    {
        return new ISceneCamera[] { battleCamera };
    }
}
```

`SceneCamera` 的默认深度取自 Camera。若需要其他顺序，实现 `ISceneCamera` 并返回对应的 `SceneCameraType` 和 `CameraDefaultDepth` 即可。

这样的场景的摄像机只在场景可见期间启用，而 URP 只会将 Overlay 摄像机与 Base 摄像机一起渲染。因此，从离开这样的场景到下一个场景可见为止，什么都不会绘制；这样的场景在可见之前加载内容期间也是如此。连 **Screen Space - Overlay** 的 Canvas 也不会绘制，屏幕上会保留最后的画面。重启过程中以及过渡失败之后同样如此。

如果需要在此期间显示加载画面或错误对话框，请在 UI 摄像机所在的 GameObject 上添加 `UICameraFallback`。当没有任何启用的 Base 摄像机在其栈中包含 UI 摄像机时，该组件会渲染 UI 摄像机。如果产品还有其他深度为 0 或更小的 Base 摄像机，UI 会绘制在它之上；否则单独绘制在 **Background Color** 的颜色之上，不会保留最后的画面。如果两个摄像机的 **Viewport Rect** 或渲染器类型不同，URP 无法将它们叠加，UI 同样会单独绘制。如果产品中有需要始终显示在 UI 前面的 Base 摄像机，请将其深度设为大于 UI 摄像机的值，例如 100。

每次重建时，栈只根据当前的摄像机列表重新组建：新的 Base 摄像机在被设为 Base 后立即清空其栈，然后按顺序添加 Overlay 摄像机。在 Inspector 中为摄像机配置的栈不会被使用。上一个 Base 摄像机仅在其仍然存活且与新的 Base 摄像机不同时才会被清空（它可能已在 `Exclusive` 过渡中被销毁）。Overlay 摄像机不会被清空。

---

### Play Mode 起始场景（仅限编辑器）

从任意打开的场景（例如模块场景）进入 Play Mode 时，该场景的 LifetimeScope 会在产品启动之前被构建，导致启动失败。使用 `PlayModeStartSceneSettings` 可以让编辑器始终从固定的起始场景进入 Play Mode。

- 设置资源：`Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset`（菜单 `Lighthouse/Settings/PlayModeStartSceneSettings`）。与 `SceneEditSettings` 相同，编辑器加载脚本时无论功能是否启用都会自动创建（batch mode 和构建播放器期间除外），打开菜单时也会创建。默认禁用，因此 Play Mode 不会改变。
- `enablePlayModeStartScene`：默认禁用，导入包不会改变 Play Mode 的启动方式。禁用期间，不会改动项目或其他工具通过 `EditorSceneManager.playModeStartScene` 设置的起始场景。
- `startScene`：Play Mode 的起始场景。启用但未设置起始场景时，会作为错误输出日志，并从当前打开的场景开始 Play Mode。
- `excludedScenes`：用于单独运行的场景（基准测试、沙盒等）。当其中之一为活动场景时，从该场景开始 Play Mode。
- 在 Unity Test Framework 的测试运行期间不会切换起始场景。Test Framework 是可选引用（`versionDefines`），没有它时仅通过 PlayMode 测试用场景（`Assets/InitTestScene*`）进行检测。

---

### 进入 Play Mode 时的编译保护（仅限编辑器）

如果禁用了进入 Play Mode 时的域重新加载（Enter Play Mode Options），当脚本编译插入到进入过程中时，域会在中途重新加载，首个场景会在注入之前运行。例如，切换分支后立即按下 Play 就会发生。此时 `PlayModeCompileGuard` 会取消进入 Play Mode，并输出错误日志。

- 请等待编译结束后，再次进入 Play Mode
- 无需任何设置。启用域重新加载时，它不做任何事

---

## ScreenStack

**包名：** `com.lisearcheleeds.lighthouse-extends.screenstack`  
**依赖包：** `com.lisearcheleeds.lighthouse`（核心）

以栈的方式管理对话框和遮罩层的模块。Open / Close 操作被加入队列，在前一个操作完成后依次执行。

### IScreenStackModule API

```csharp
// 仅将数据加入队列（不立即打开）
await screenStackModule.Enqueue(new SampleDialogData());

// 打开队列最前端（需要在之前执行 Enqueue）
await screenStackModule.Open();

// 立即打开这个屏幕，即使队列中还有等待的数据（通常使用这个）
await screenStackModule.Open(new SampleDialogData());

// 关闭最前端的屏幕
await screenStackModule.Close();

// 关闭与特定数据对应的屏幕
await screenStackModule.Close(myDialogData);

// 关闭当前场景栈中的所有屏幕
await screenStackModule.ClearCurrentAll();

// 清除跨场景的整个栈
await screenStackModule.ClearAll();
```

---

### 调用失败时

每个调用都会得到自己的结果，排在失败调用之后的调用也会继续执行。

- **错误的调用：** 队列为空时的 `Open()`，以及对已经在最前端的屏幕调用 `Open(data)`，会抛出 `InvalidOperationException`。栈不会改变。
- **创建失败：** 工厂抛出异常时（例如资源加载失败），新的屏幕不会打开。已打开的屏幕保持原样，异常会传给调用方。
- **屏幕中的异常：** 屏幕的方法抛出异常时，由于状态未知，所有屏幕都会被移除，其他场景的保存也会被丢弃。异常会传给调用方。
- **取消：** 尚未完全打开的屏幕抛出 `OperationCanceledException` 时，只移除该屏幕，下方的屏幕保持打开。该异常会传给 `Open` 的调用方。关闭过程中的取消不会中断任何处理，屏幕照常关闭。
- **作用域结束：** 应用（在编辑器中为 Play Mode）结束或模块场景被卸载时，传给 `CreateScreenStackInstance` 的 `CancellationToken` 会被取消。所有未完成的调用都会抛出 `OperationCanceledException`。重启时也是如此。

请勿在 `OnEnter`、`OnLeave` 等屏幕的方法中 `await` 调用。调用要等当前操作结束，而当前操作又在等调用结束，两者都不会结束。请在那里使用 `Forget()`。`TransitionScene` 和 `BackScene` 会在途中关闭屏幕，因此同样请勿在那里 `await`。点击按钮时的处理不属于操作过程，因此可以 `await` 它们。

---

### IScreenStackData

各屏幕数据类所实现的接口。

| 属性 | 类型 | 说明 |
|---|---|---|
| `IsSystem` | `bool` | 设为 `true` 时放置在系统 Canvas 层（显示在普通 UI 上方） |
| `IsOverlayOpen` | `bool` | 设为 `true` 时不对前一个屏幕播放 OutAnimation，直接叠加显示（覆盖层显示） |

```csharp
public class SampleDialogData : IScreenStackData
{
    public bool IsSystem => false;
    public bool IsOverlayOpen => false;

    public string Message { get; }
    public SampleDialogData(string message) => Message = message;
}
```

---

### ScreenStackBase 生命周期

挂载在各对话框 Prefab 上的 MonoBehaviour 基类。

| 方法 | 时机 |
|---|---|
| `OnInitialize()` | Prefab 实例化后、显示前 |
| `OnEnter(isResume)` | 成为栈顶时。`isResume=true` 表示因另一个屏幕关闭而返回 |
| `PlayInAnimation()` | 进入动画。通过 `ResetInAnimation()` 初始化 |
| `OnLeave()` | 在上方打开另一个屏幕时，或从栈中移除前。每次 `OnEnter` 对应一次 |
| `PlayOutAnimation()` | 离开动画。通过 `ResetOutAnimation()` 初始化 |
| `Dispose()` | 关闭后销毁 GameObject |

---

### Suspend / Resume

继承了 `ScreenStackModuleSceneBase` 的场景可以在场景过渡中保持栈的状态。

- **Forward 过渡（前进）**: 离开前 `Suspend`（保存）当前栈
- **Back 过渡（返回）**: 不保存并关闭当前栈，进入时 `Resume`（恢复）已保存的栈
- **重启**: 调用已打开屏幕的 `OnLeave`，不播放动画并全部关闭。已保存的栈也会被丢弃

这样可以实现「打开对话框后跳转到其他场景，返回时对话框恢复显示」的效果。仍在队列中的数据也会一起保存，返回时处于打开状态。

下一个主场景在 `OnEnter` 中打开的屏幕属于下一个场景。Back 过渡时，它会在已恢复的屏幕之上打开。

每个场景历史条目（`SceneHistoryEntryId`）保存一份栈。即使两次访问同一场景，各次访问的保存也分别保留，返回时恢复所返回那次访问的保存。当 `ISceneHistory` 通知该条目已从历史中移除时，保存会被丢弃，因此保存不会比历史存在得更久。历史的规则（压入、返回、截断）只由 `SceneManager` 持有。

保存可能比条目更早消失。例如，中间经过不包含 ScreenStack 模块的场景时，`ScreenStackManager` 的作用域会连同保存一起被销毁。返回到这样的访问时，会输出 Warning 且不恢复栈。

---

### ScreenStackModuleProxy

用于跨 DI 作用域访问栈 API 的代理类。

- `ScreenStackModuleProxy`（场景作用域）持有对 `ScreenStackModule`（模块作用域）的引用
- 从场景作用域以 `IScreenStackModule` 方式注入的一方无需关心作用域差异即可使用
- 模块场景尚未加载时，调用不会产生任何效果。`Enqueue` 和 `Open` 会输出 Warning

---

### 代码生成

可以从编辑器菜单自动生成对话框的样板代码。

- **ScreenStackDialogScriptGeneratorWindow**: 从模板生成对话框的 View / Data 类
- **ScreenStackEntityFactoryGenerator**: 自动生成 `IScreenStackEntityFactory` 的 switch 分支

#### 删除、重命名或移动类型的命名空间

删除或重命名 `IScreenStackData` 的实现或对话框类，或将其移到其他命名空间后，已生成的工厂（`ScreenStackEntityFactory.g.cs`）仍会引用旧类型，导致编译错误。

在编辑器中操作时无需任何手动步骤。生成器检测到该错误后，会把生成文件改写为空工厂（类名和构造函数不变）。编译通过后，再根据当前的类型重新生成工厂。如果删除了所有对话框，则保留空工厂。

如果没有自动恢复（例如打开编辑器时已经存在该错误），请执行 **Lighthouse > Generate > Auto > Reset "ScreenStackEntityFactory" to empty**。菜单无法使用时，删除生成文件中引用不存在类型的行（switch 分支），下次编译后会重新生成。

生成的代码以 `global::` 开头的完全限定名书写类型名，因此嵌套类型、以及不同命名空间中同名的类型都能编译。泛型类型和声明在非 public 类型内部的类型无法引用，会输出 Warning 并从生成中排除。

如果重置后重新生成的内容与上次编译失败的内容相同，生成器不会再次写入，而是输出 Error 并停止（以免在重置和重新生成之间循环）。修正该 Error 之前的编译错误中列出的类型后，生成内容一旦变化就会重新生成。

---

## Addressable

**包名：** `com.lisearcheleeds.lighthouse-extends.addressable`  
**依赖包：** UniTask · Unity Addressables

引用计数式 Addressables 封装，支持基于作用域的资源生命周期管理和并行加载。按地址和类型追踪引用计数；多个作用域共享同一资源时复用同一 `AsyncOperationHandle`，仅在最后一个句柄被释放时才调用 `Addressables.Release`。

### IAssetManager

将 `AssetManager` 注册到 DI 并以 `IAssetManager` 注入。调用 `CreateScope()` 获取用于加载资源的 `IAssetScope`。

```csharp
// VContainer 示例
builder.Register<AssetManager>(Lifetime.Singleton).As<IAssetManager>();
```

### IAssetScope

每个场景（或每个逻辑加载上下文）创建一个作用域。释放作用域时，其持有的所有句柄将被一并释放。

```csharp
IAssetScope scope = assetManager.CreateScope();

// 按地址加载单个资源
IAssetHandle<Sprite> handle = await scope.LoadAsync<Sprite>("ui/icon_home", ct);
icon.sprite = handle.Asset;

// 按地址列表顺序加载多个资源
IReadOnlyList<IAssetHandle<Sprite>> handles =
    await scope.LoadAsync<Sprite>(new[] { "ui/icon_a", "ui/icon_b" }, ct);

// 加载匹配标签的所有资源
IReadOnlyList<AudioClip> clips = await scope.LoadByLabelAsync<AudioClip>("bgm", ct);

// 已注册则加载，否则返回 null（不输出错误日志）
IAssetHandle<Sprite> overrideIcon =
    await scope.LoadIfExistsAsync<Sprite>("ui/icon_home_override", ct);

// 仅检查是否已注册（不加载）
bool hasOverride = await scope.ExistsAsync<Sprite>("ui/icon_home_override", ct);

// 释放此作用域持有的所有句柄
scope.Dispose();
```

| 方法 | 说明 |
|---|---|
| `LoadAsync<T>(string address, ct)` | 按地址加载单个资源，返回 `IAssetHandle<T>` |
| `LoadAsync<T>(IReadOnlyList<string> addresses, ct)` | 顺序加载多个资源，返回 `IReadOnlyList<IAssetHandle<T>>` |
| `LoadByLabelAsync<T>(string label, ct)` | 加载匹配标签的所有资源，返回 `IReadOnlyList<T>` |
| `ExistsAsync<T>(string address, ct)` | 返回地址上是否注册了类型为 `T` 的资源，不加载资源 |
| `LoadIfExistsAsync<T>(string address, ct)` | 已注册则加载并返回 `IAssetHandle<T>`，否则返回 `null`。对未注册的地址调用 `LoadAsync` 时 Addressables 会输出错误日志，因此可选资源请使用此方法 |
| `TryLoadAsync(ParallelLoadData data, ct)` | 并行加载多种类型资源，允许部分失败，返回 `ParallelLoadResult` |
| `Dispose()` | 释放此作用域获取的所有句柄 |

`ExistsAsync` / `LoadIfExistsAsync` 只用于**按设计允许不存在的资源**（例如按 ID 可选放置的替换资源）。必须存在的资源请用 `LoadAsync` 加载，缺失时以错误停止。若将它们用于必须存在的资源，地址拼写错误或遗漏分组不会报错，而是静默地以默认值继续运行。

### IAssetHandle\<T\>

| 成员 | 说明 |
|---|---|
| `Asset` | 已加载的 `UnityEngine.Object` |
| `IsDisposed` | 调用 `Dispose()` 后为 `true` |
| `Dispose()` | 递减引用计数；计数归零时调用 `Addressables.Release` |

可在作用域释放前提前 Dispose 单个句柄以更早释放内存。

### 并行加载

`TryLoadAsync` 同时启动所有加载并汇总各自结果。与普通 `WhenAll` 不同，其中一个请求失败不会取消其他请求。

```csharp
var data = new ParallelLoadData();
var iconReq  = data.Add<Sprite>("ui/icon_home");
var bgReq    = data.Add<Texture2D>("ui/background");
var audioReq = data.Add<AudioClip>("audio/bgm_home");

ParallelLoadResult result = await scope.TryLoadAsync(data, ct);

if (result.IsSuccess(iconReq))
    icon.sprite = result.Get(iconReq).Asset;

if (result.IsSuccess(bgReq))
    background.texture = result.Get(bgReq).Asset;

if (!result.IsSuccess(audioReq))
    Debug.LogWarning("BGM 加载失败");
```

| 成员 | 说明 |
|---|---|
| `ParallelLoadData.Add<T>(string address)` | 注册加载请求，返回 `AssetRequest<T>` 令牌 |
| `ParallelLoadResult.IsSuccess<T>(request)` | 请求是否成功 |
| `ParallelLoadResult.Get<T>(request)` | 成功返回 `IAssetHandle<T>`，失败返回 `null` |

### 取消行为

传入 `CancellationToken` 会取消 **await**，但不会取消底层 Addressables 操作——因为该句柄可能被其他调用方共享。令牌触发后抛出 `OperationCanceledException`，并递减该地址的引用计数。句柄不会被添加到作用域中。

`TryLoadAsync` 同样会抛出异常，因为取消不算作请求失败。此前已加载的资源会被释放。

---

## Animation

**包名：** `com.lisearcheleeds.lighthouse-extends.animation`  
**依赖包：** 无（无需核心包，可单独使用）

通过 `PlayableGraph` 播放 `AnimationClip` 的 In/Out 动画组件群。

### LHTransitionAnimator

连接到场景或对话框的 `ResetInAnimation` / `InAnimation` / `OutAnimation` 钩子的组件。

```csharp
// 示例：在场景的钩子中调用。ResetInAnimation 会在进入动画开始前显示第一帧
public override void ResetInAnimation(ISceneTransitionContext context)
    => transitionAnimator.ResetInAnimation();

protected override UniTask InAnimation(ISceneTransitionContext context)
    => transitionAnimator.InAnimation();

protected override UniTask OutAnimation(ISceneTransitionContext context)
    => transitionAnimator.OutAnimation();
```

| Inspector 设置 | 说明 |
|---|---|
| `animator` | 播放剪辑的 `Animator`。为空时使用同一 GameObject 上的组件 |
| `inAnimationClips` | 进入时播放的 AnimationClip 数组。所有剪辑同时播放，动画在最长的剪辑结束时结束 |
| `inDelayMilliSec` | 进入动画开始前的等待时间（毫秒） |
| `outAnimationClips` | 离开时播放的 AnimationClip 数组，同样全部同时播放 |
| `outDelayMilliSec` | 离开动画开始前的等待时间（毫秒） |

- 等待时间和剪辑都按真实时间推进，`Time.timeScale` 为 `0` 时也不会停止。
- 以最后一次调用为准。正在播放的动画，以及仍在等待开始的动画，都会因下一次调用而停止。
- 因其他调用而停止的 `InAnimation()` 和 `OutAnimation()` 会正常结束，不会抛出异常。
- 在 Animation 窗口中创建的剪辑默认开启 **Loop Time**，请将其关闭。否则放在最后一帧的关键帧（例如隐藏对象）不会生效。通过 **Assets > Create > Animation > Animation Clip** 创建的剪辑默认关闭该选项。

### LHSceneTransitionAnimator / LHSceneTransitionAnimatorManager

`LHSceneTransitionAnimatorManager` 统一播放同一场景中的多个 `LHSceneTransitionAnimator`。请在场景的 `ResetInAnimation`、`InAnimation` 和 `OutAnimation` 中调用它（参见 [设置指南 Step 8](./setup/step8.md)）。开启 **Is Auto Collect** 时，编辑器会收集处于激活状态的子对象上的组件。点击 **Collect Animators** 可立即收集。

`LHSceneTransitionAnimator` 是带有以下设置的 `LHTransitionAnimator`，默认全部开启。

| Inspector 设置 | 关闭后 |
|---|---|
| `invokeResetInAnimation` | 管理器的 `ResetInAnimation` 不再包含该组件 |
| `invokeInAnimation` | 管理器的 `InAnimation` 不再包含该组件 |
| `invokeOutAnimation` | 管理器的 `OutAnimation` 不再包含该组件 |

只关闭 `invokeInAnimation` 时，对象会停留在进入动画的第一帧，直到自行调用该组件的 `InAnimation()`。

---

## Language

**包名：** `com.lisearcheleeds.lighthouse-extends.language`  
**依赖包：** R3

切换应用语言的服务。

### 使用方法

```csharp
// 切换语言（注册的处理器并行执行完成后，CurrentLanguage 才会更新）
await languageService.SetLanguage("ja", cancellationToken);

// 以 R3 的 ReactiveProperty 订阅当前语言
languageService.CurrentLanguage.Subscribe(lang => Debug.Log(lang));

// 注册语言切换前调用的处理器（用于预加载字体和文本）
languageService.RegisterChangeHandler(async (lang, ct) =>
{
    await LoadResourcesForLanguage(lang, ct);
});
```

`SetLanguage` 会在所有注册处理器完成后才更新 `CurrentLanguage`，从而保证字体和文本资源加载完毕后再反映到 UI。

### SupportedLanguageSettings

在 Inspector 中管理的 ScriptableObject。配置支持的语言代码列表和默认语言。

```
Create > Lighthouse > Language > Supported Language Settings
```

| 设置 | 说明 |
|---|---|
| `supportedLanguages` | 有效语言代码列表（例：`["ja", "en", "ko", "zh"]`） |
| `defaultLanguage` | 初次启动时使用的语言代码（例：`"en"`） |

### ISupportedLanguageService

封装 `SupportedLanguageSettings` 并可通过 DI 使用的服务接口。

---

## Font

**包名：** `com.lisearcheleeds.lighthouse-extends.font`  
**依赖包：** `com.lisearcheleeds.lighthouse-extends.language` · R3 · TextMesh Pro（包含在 Unity UI 中）

根据语言自动切换 `TMP_FontAsset` 的服务。

### 使用方法

```csharp
// 订阅当前字体
fontService.CurrentFont.Subscribe(font => myText.font = font);

// 直接获取特定语言的字体
TMP_FontAsset font = fontService.GetFont("ja");
```

`FontService` 向 `ILanguageService` 注册了变更处理器，因此每次调用 `SetLanguage` 时 `CurrentFont` 会自动更新。

### LanguageFontSettings

管理语言代码与 `TMP_FontAsset` 映射关系的 ScriptableObject。

```
Create > Lighthouse > Font > Language Font Settings
```

| 设置 | 说明 |
|---|---|
| `entries` | 语言代码与 FontAsset 配对的列表 |
| `defaultFont` | 找不到匹配条目时使用的字体 |

---

## TextTable

**包名：** `com.lisearcheleeds.lighthouse-extends.texttable`  
**依赖包：** `com.lisearcheleeds.lighthouse-extends.language`

加载各语言 TSV 文件并通过键解析文本的本地化服务。

### 使用方法

```csharp
// 传入 ITextData 获取文本（{param} 占位符也会被解析）
string text = textTableService.GetText(new TextData("HomeTitle"));

// 含参数的示例（TSV: "剩余{count}次" → 运行时: "剩余3次"）
var data = new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 });
string text = textTableService.GetText(data);
```

### ITextTableLoader

抽象 TSV 实际加载处理的接口。在项目侧实现并注册到 DI。

```csharp
public class MyTextTableLoader : ITextTableLoader
{
    public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(
        string languageCode, CancellationToken ct)
    {
        // 加载该语言的文本，并以键和文本的组合返回
    }
}
```

完整的实现请参阅 [设置指南的 Step 3](./setup/step3.md#3-3-实现-itexttableloader)。

### TextData.CreateTextData（仅限编辑器）

在编辑器中新增键时使用的辅助方法。

```csharp
// 仅限编辑器：键由 category 和 textKey 拼接而成，这里是 "HomeTitle"
var data = TextData.CreateTextData("Home", "Title", "欢迎");
```

执行 **Lighthouse > TextTable > Generate TextTable raw from scripts** 后，文本会追加到该 category 的表（`Home.en.tsv` 以及其他语言的文件），代码会被改写为 `new TextData("HomeTitle")`。

- category、textKey 和 text 必须各是一个字符串字面量。传入 `"价格: " + price` 之类表达式的调用不会被改写，其位置会显示在 Console 中。运行时才确定的值，请在文本中写成 `{price}`，并通过第四个参数传入。
- 如果该键已有相同的文本（在任何表中，只要有一种语言即可），表和翻译保持不变，只在还没有文本的语言中追加。如果只有其他文本，调用不会被改写。
- 脚本在 TSV 文件保存之后才会被改写。没有任何语言时无法执行，因此请先在编辑器窗口中用 **Add Language** 添加语言。

### 编辑器窗口

从 **Lighthouse > TextTable > Open Editor** 打开窗口后，可以：

- 跨场景和 Prefab 浏览并编辑所有键与翻译文本
- 用 **Check Duplicates** 找出存在于多个表中的键
- 用 **Check Missing** 按语言找出没有文本的键（已打开的场景保持不变）

每个表在每种语言中各有一个 TSV 文件，例如 `Global.en.tsv` 和 `Global.ja.tsv`。除了 `Global` 之外，每个场景、Prefab 和 category 都有自己的表。游戏只使用 `ITextTableLoader` 读取的表，因此新增的表也要添加到那里。**Add Language** 会为所有表创建新语言的文件。

编辑的内容在按下 **Save** 之前不会写入。离开未保存的更改之前会弹出确认，Unity 重新加载脚本时更改也会保留。如果其他人在此期间修改了文件中的文本，替换之前也会弹出确认。只要有无法读取的 TSV 文件（例如正被其他应用程序使用，或者编码不是 UTF-8），就不会保存任何内容。

> **说明：** 留空的文本不会写入 TSV 文件。游戏中会改为显示键，因此可以发现缺少的翻译。

---

## TextMeshPro

**包名：** `com.lisearcheleeds.lighthouse-extends.textmeshpro`  
**依赖包：** `com.lisearcheleeds.lighthouse-extends.texttable` · `com.lisearcheleeds.lighthouse-extends.font`

继承自 `TextMeshProUGUI` 的扩展组件，在语言切换时自动更新文本和字体。

### 使用方法

**在 Inspector 中设置：**

只需在 `LHTextMeshPro` 组件的 **Text Key** 字段中填写键字符串。语言切换时会自动从 `TextTableService` 获取文本并更新。

**在代码中设置：**

```csharp
// 传入 ITextData 设置文本
lhText.SetTextData(new TextData("HomeTitle"));

// 含参数
lhText.SetTextData(new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 }));
```

未注册 `TextTableService` 时直接显示键字符串。未注册 `FontService` 时跳过字体自动更新（手动设置的字体保持不变）。

---

## InputLayer

**包名：** `com.lisearcheleeds.lighthouse-extends.inputlayer`  
**依赖包：** Input System

在 `InputActionAsset` 上提供基于栈的输入分发。事件从最顶层开始依次传递，被消费或阻断后不再传递到下方。

### 注册

```csharp
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
}, Lifetime.Singleton);
```

在 `IInputBlocker` 屏蔽输入期间（例如场景过渡中，或对话框打开、关闭的过程中），层不会收到新的输入，显示在输入屏蔽器前方的系统对话框的层也不会收到。层只会收到在此之前已收到的按下操作的 `canceled`。在此期间按下的按钮，在再次按下之前会一直被忽略。摇杆等的值从屏蔽结束后的第一次变化起重新传递。

如果不传入第二个参数，在屏蔽输入期间层也会收到输入。`builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces()` 的行为相同，并从容器中获取 `InputActionAsset`。

### 使用方法

```csharp
// 推入层并启用 ActionMap。层会收到所有已启用的 Action，包括其他 Map 中的
inputLayerController.PushLayer(myLayer, myActionMap);

// 推入层并只启用指定的 Action。层不会收到其他 Action
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back });

// 指定优先级（默认为 0）。无论之后推入什么，优先级高的层始终在上方
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back }, 1);

// 弹出最后推入的层
inputLayerController.PopLayer();

// 指定层并弹出
inputLayerController.PopLayer(myLayer);
```

### 实现 IInputLayer

```csharp
public class HomeInputLayer : IInputLayer
{
    // 设为 true 则阻断所有向下层的事件传播
    public bool BlocksAllInput => false;

    public bool OnActionStarted(InputAction.CallbackContext ctx)
    {
        // 返回 true 则消费该事件（不传递到下层）
        return false;
    }

    public bool OnActionPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.action.name == "Back")
        {
            // 处理返回按钮
            return true; // 消费
        }
        return false;
    }

    public bool OnActionCanceled(InputAction.CallbackContext ctx) => false;
}
```

| 行为 | 说明 |
|---|---|
| `return true` | 消费事件，不传递到下层 |
| `return false` | 透传事件，传递到下层 |
| `BlocksAllInput = true` | 无论返回值如何，阻断所有向下层的传播 |

只有 `canceled` 例外：收到过某个 Action 的 `started` 或 `performed` 的层，只要仍在栈中，即使上层消费了事件或阻断了所有输入，也一定会收到该 Action 的 `canceled`。在松开时开始某个处理的层，需要考虑到上层阻断所有输入期间也会被调用。

另外，在 **Tap**、**Slow Tap**、**Multi Tap** 的 `performed` 之后，以及对于 **Pass Through** 类型的 Action，Input System 不会发送 `canceled`。没有收到这次 `performed` 的层，会收到该 Action 的下一次 `canceled`（如果有）。

弹出层时会禁用该层的 Action，但栈中其他层仍在使用的 Action 会保持启用。

请注意以下两点：

- 被阻止的只有事件。通过 `action.ReadValue` 或 `Keyboard.current` 直接读取值的代码，即使在对话框背后或在屏蔽输入期间，也会得到值。
- 如果在两个已启用的 Map 中绑定同一个按键，会触发两个 Action。即使消费了其中一个，另一个仍会传递到下层。

---

## UIComponent

**包名：** `com.lisearcheleeds.lighthouse-extends.uicomponent`  
**依赖包：** `com.lisearcheleeds.lighthouse`（核心）

与 UI 相关的通用组件群。`LHCanvasSceneObject` 和 `LHInputBlocker` 是[场景系统所需](#注册)的部件。

### LHButton

继承自 `UnityEngine.UI.Button` 的按钮组件。与 `ExclusiveInputService` 协同工作，防止多点触控环境中的同时点击。

- 多个 `LHButton` 同时被点击时，仅第一个点击有效
- 应用进入后台时自动重置按下状态
- 未注册 `ExclusiveInputService` 时，与普通 `Button` 一样，可以同时点击多个按钮
- 无论前方有什么，键盘和手柄的确认操作都会按下当前选中的按钮。当按钮可见部分的中心和四角都被 `LHInputBlocker` 或 `LHRaycastTargetObject` 覆盖时（例如场景过渡中或在对话框背后），`LHButton` 会忽略该操作。仅有叠在上面的小按钮的点击区域时不会忽略。对于看不见的按钮，或没有接收射线检测的 Graphic 的按钮，只有覆盖整个屏幕的对象才算

### LHButtonHitChecker

从代码中按下 `LHButton`，与点击其可见部分的中心或轴心（Pivot）的效果相同。当按钮不可交互或被覆盖时，什么都不会发生。用于让按键执行与屏幕上的按钮相同的操作：

```csharp
void OnBack()
{
    LHButtonHitChecker.TryClick(closeButton);
}
```

`TryClick` 返回是否按下了按钮。`IsHittable` 只检查当前能否按下。

### ExclusiveInputService

独占管理指针 ID 的服务。由 `LHButton` 自动使用，通常无需直接操作。

通过 `RegisterExclusiveInput()` 注册。这是唯一的注册方式（`ExclusiveInputService` 类型为 internal）。它在作用域构建时被创建，因此即使没有任何地方 Resolve，`LHButton` 的独占控制也会生效。在按钮以外使用时，请 Resolve `IExclusiveInputService`。

```csharp
builder.RegisterExclusiveInput();
```

### LHRaycastTargetObject

不进行渲染、仅接受射线检测的透明 `Graphic` 组件。用于在没有图片的情况下定义按钮等的点击区域。

需要 `CanvasRenderer` 组件（自动挂载）。

### LHCanvasSceneObject

`ICanvasSceneObject` 的实现。持有所有场景共用的 UI 摄像机和 EventSystem。场景系统通过该摄像机显示场景的 Canvas，并将该摄像机加入摄像机栈。

### LHInputBlocker

`IInputBlocker` 的实现。只要还有一个屏蔽未解除，就会覆盖画面并阻止输入。场景系统用它来屏蔽过渡期间的输入。也可以在自己的代码中使用：

```csharp
using (inputBlocker.Block<HomePresenter>())
{
    await LoadAsync();
}
```

只要还有屏蔽未解除，`IsBlocked` 就为 `true`。[InputLayer](#inputlayer) 用它来同时忽略按键。如果自行实现 `IInputBlocker`，请同时实现 `IsBlocked`：其默认值为 `false`，否则按键不会被阻止。

### DefaultCanvasSceneEditorOnlyObject

`IEditorOnlyObjectCanvasScene` 的实现。在编辑过程中，通过 UI 摄像机显示已打开场景的 Canvas。编辑器会将 `SceneEditSettings` 中设置的 Prefab 放入已打开的场景。该对象不会随场景保存，在 Play Mode 中也不存在。预览时的摄像机和 Canvas 设置与运行时相同。该 Prefab 在 [设置指南的 Step 1](./setup/step1.md#1-4-创建-canvassceneobject-和-canvassceneeditoronlyobject-prefab) 中创建。
