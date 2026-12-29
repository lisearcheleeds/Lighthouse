# Lighthouse — Feature Reference

## Table of Contents

- [Scene System](#scene-system)
  - [Registration](#registration)
  - [SceneGroup](#scenegroup)
  - [TransitionDataBase](#transitiondatabase)
  - [Scene Base Classes](#scene-base-classes)
  - [SceneBase Lifecycle](#scenebase-lifecycle)
  - [Transition Types](#transition-types)
  - [Transition Phase Pipeline](#transition-phase-pipeline)
  - [Scene Interception](#scene-interception)
  - [Back Navigation](#back-navigation)
  - [Current Main Scene](#current-main-scene)
  - [Refused Requests](#refused-requests)
  - [Cancelled Transitions](#cancelled-transitions)
  - [Launch and Reboot](#launch-and-reboot)
  - [SceneCameraManager](#scenecameramanager)
  - [Play Mode Start Scene (Editor only)](#play-mode-start-scene-editor-only)
  - [Play Mode Compile Guard (Editor only)](#play-mode-compile-guard-editor-only)
- [ScreenStack](#screenstack)
  - [IScreenStackModule API](#iscreenstackmodule-api)
  - [When a Call Fails](#when-a-call-fails)
  - [IScreenStackData](#iscreenstackdata)
  - [ScreenStackBase Lifecycle](#screenstackbase-lifecycle)
  - [Suspend / Resume](#suspend--resume)
  - [ScreenStackModuleProxy](#screenstackmoduleproxy)
  - [Code Generation](#code-generation)
- [Addressable](#addressable)
- [Animation](#animation)
- [Language](#language)
- [Font](#font)
- [TextTable](#texttable)
- [TextMeshPro](#textmeshpro)
- [InputLayer](#inputlayer)
- [UIComponent](#uicomponent)

---

## Scene System

**Package:** `com.lisearcheleeds.lighthouse`  
**Additional Dependencies:** VContainer · UniTask

The scene system is the core of the framework. It manages scenes in a stack and executes transitions through an asynchronous phase pipeline.

### Registration

Register all of these in the scope that is the parent of your scenes. When one is missing, VContainer reports it as an exception at startup.

```csharp
// From Lighthouse
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// From your product: ISceneGroupProvider and IApplicationLaunchProcess
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

// ICanvasSceneObject (the UI camera) and IInputBlocker. These two are LHCanvasSceneObject and LHInputBlocker of the UIComponent package
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
```

The [setup guide](./setup.md) creates these classes and Prefabs.

---

### SceneGroup

A `SceneGroup` represents a collection of scenes that are loaded and unloaded together. It consists of one or more **main scenes** paired with their corresponding **module scenes**.

```csharp
// Example: defining a SceneGroup (implement ISceneGroupProvider and register with DI)
new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
{
    { YourProductMainSceneId.Home,    new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Setting, new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Detail,  new[] { YourProductModuleSceneId.Header } },
});
```

All main scenes of a `SceneGroup` are loaded when the group is entered, and stay loaded until it is left. So the granularity of groups lets you balance performance and memory usage.

Module scenes follow the main scene on screen instead. A module that the next main scene does not use is unloaded, also inside a group, and loaded again when it is needed. In the example above, every transition from `Detail` to `Home` loads `Footer`. Give the main scenes of a group the same modules if nothing should be loaded between them.

The main scenes that are not on screen are switched off, so their `Update` is not called. The entry points of VContainer, such as `ITickable`, do not belong to a GameObject: they run as long as the scene is loaded. Let them do nothing before `OnEnter` and after `OnLeave`.

---

### TransitionDataBase

The base class for data classes that specify the transition destination. Create a derived class for each transition.

```csharp
public class HomeTransitionData : TransitionDataBase
{
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    // Set CanTransition = false so that neither a transition nor Back goes to this data (it is skipped, not an error)
    // Set CanBackTransition = false to exclude from the back navigation stack

    // Override if async processing is needed before the transition
    // Throw LHSceneInterceptException to redirect to a different scene
    public override async UniTask LoadSceneState(
        TransitionDirectionType direction, CancellationToken ct)
    {
        // Example: check authentication and redirect to login
        if (!await authService.IsLoggedIn(ct))
            throw new LHSceneInterceptException(new LoginTransitionData());
    }
}
```

| Property / Method | Description |
|---|---|
| `MainSceneId` | The ID of the destination main scene |
| `CanTransition` | Set to `false` so that nothing goes to this data. `TransitionScene` returns without doing anything (no exception), and `BackScene` excludes it from the candidates |
| `CanBackTransition` | Set to `false` to exclude from BackScene candidates |
| `LoadSceneState(direction, ct)` | Async processing just before the transition. Also used for interception |

---

### Scene Base Classes

#### MainSceneBase\<TTransitionData\>

The base MonoBehaviour class for main scenes.

```csharp
public class HomeScene : MainSceneBase<HomeTransitionData>
{
    // Has to be the id of the scene that this component is in
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    protected override async UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        // Initialization using transition data
    }

    // Override to save state before leaving
    // The transition cannot be redirected here, only in TransitionDataBase.LoadSceneState
    public override UniTask SaveSceneState(CancellationToken ct) => UniTask.CompletedTask;
}
```

`OnEnter` switches the GameObject of this component on, and `OnLeave` switches it off. Put everything that the scene shows below it. Other root objects of the scene file stay on, also while another main scene of the group is on screen.

#### CanvasMainSceneBase\<TTransitionData\>

Base class for main scenes with a UI Canvas. Automatically controls `CanvasGroup` alpha (0 on load, 1 on enter, 0 on leave). Requires `CanvasGroup` and `SceneCanvasInitializer` components.

`SceneCanvasInitializer` assigns the UI camera to the Canvases in its list. **Plane Distance** is the distance of all of them from this camera. With `0`, each Canvas keeps its own value.

#### ModuleSceneBase

Base class for module scenes (headers, footers, etc.) shared across multiple main scenes. Automatically toggles the GameObject's active state based on `SceneTransitionDiff`.

The hooks are called in every transition, also when the module stays on screen:

- `Cross`: `OnEnter`, then `InAnimation` and `OutAnimation`, then `OnLeave`. Inside a `SceneGroup`, a module that comes or goes gets all of them too
- `Exclusive`: `OutAnimation`, `OnLeave`, `OnEnter`, `InAnimation`

So what a module switches on in `OnEnter` and off in `OnLeave` is off after a `Cross` transition, although the module is still on screen. A subscription that starts in `OnEnter` starts a second time before `OnLeave` ends one of the two. Use `OnSetup` and `OnDestroy` for such pairs instead. `SceneTransitionDiff` tells whether the module really comes or goes, for example for its animation:

```csharp
// A header that stays on screen is not animated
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

Module scene base class with `CanvasGroup` alpha control.

---

### SceneBase Lifecycle

Lifecycle hooks available in all scene base classes.

| Method | Timing | Notes |
|---|---|---|
| `OnSetup()` | First entry only | One-time initialization. Injected objects can be used here |
| `OnLoad()` | When Unity has loaded the scene, before it is rendered | Calls `gameObject.SetActive(false)` by default |
| `OnEnter(context, ct)` | On every entry | Called every time. Receive TransitionData here |
| `InAnimation(context)` | When playing the in-animation | `OnBeginInAnimation` / `OnCompleteInAnimation` also available |
| `OutAnimation(context)` | When playing the out-animation | `OnBeginOutAnimation` / `OnCompleteOutAnimation` also available |
| `OnLeave(context, ct)` | On leave | Also called before a reboot. `context.SceneTransitionDiff.NextMainSceneId` is `null` then |
| `OnUnload()` | When the scene group is unloaded | Also called before a reboot |
| `OnSceneTransitionFinished(diff)` | At the end of the transition, after the animations | `IsTransition` is still `true`. To start another transition from here, wait until it is `false` |
| `ResetInAnimation(context)` | After the load phase and after `OnEnter` | Sets the initial state of InAnimation. Called in every transition |

From `context` (`ISceneTransitionContext`) you can access `TransitionData`, `SceneTransitionDiff`, `TransitionDirectionType`, `TransitionType`, `CurrentHistoryEntryId`, `NextHistoryEntryId`, and more.

#### Where to Load Data

| Place | Timing | The next scene |
|---|---|---|
| `LoadSceneState` of the transition data | In every transition, before the current scene is left | Not loaded yet, unless it is in the same group. Nothing is injected into transition data |
| `OnSetup()` | Before the first `OnEnter` | Hidden |
| An override of `OnEnter(context, ct)`, before it calls the base method | On every entry | Hidden |
| `OnEnter(data, context, ct)` | After that | Visible already |

The base method of `OnEnter(context, ct)` switches the scene on. Load what the scene needs before you call it:

```csharp
protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken ct)
{
    var data = (ShopTransitionData)context.TransitionData;
    items = await itemRepository.LoadItems(data.ShopId, ct);

    // The scene becomes visible
    await base.OnEnter(context, ct);
}
```

If the previous or the next scene has a camera of its own, a loading screen on the UI camera needs `UICameraFallback` in the meantime (see [SceneCameraManager](#scenecameramanager)).

---

### Transition Types

Specified via the `transitionType` argument of `ISceneManager.TransitionScene`.

| Value | Behavior |
|---|---|
| `Auto` (default) | Automatically selects `Cross` within the same SceneGroup, or `Exclusive` when crossing groups |
| `Exclusive` | Sequentially: OutAnimation → old scene leave → load/unload → new scene enter → InAnimation |
| `Cross` | Swaps old and new scenes in parallel. Use when you want a crossfade animation |

A transition to the same `MainSceneId` as the current main scene is refused with an `LHSceneTransitionRefusedException` and does not start. It would be treated as a transition within the same group, so the scene would not be loaded again and would be left deactivated. When an interception redirects to the current scene, `InvalidOperationException` is thrown. `BackScene` never picks the current scene as its target.

---

### Transition Phase Pipeline

Scene transitions have a two-layer structure of **phases** and **steps**.

**Exclusive Sequence (default)**

```
SaveCurrentSceneStatePhase  → calls SaveSceneState on the current scene
LoadNextSceneStatePhase     → calls LoadSceneState on the next scene (interceptable)
OutAnimationPhase           → runs OutAnimation on the current scene in parallel
LeaveScenePhase             → calls OnLeave on the current scene
LoadSceneGroupPhase         → additively loads the next scene group
UnloadSceneGroupPhase       → unloads unnecessary scene groups
EnterScenePhase             → calls OnEnter on the next scene and rebuilds the camera stack
InAnimationPhase            → runs InAnimation on the next scene in parallel
FinishTransitionPhase       → notifies OnSceneTransitionFinished
CleanupPhase                → unloads unused assets and collects garbage
```

**Cross Sequence (default)**

```
SaveCurrentSceneStatePhase
LoadNextSceneStatePhase
LoadSceneGroupPhase
EnterScenePhase
CrossAnimationPhase   → runs old scene Out and new scene In in parallel
LeaveScenePhase
UnloadSceneGroupPhase
FinishTransitionPhase
```

You can freely customize the order and content of phases by implementing `ISceneTransitionSequenceProvider` and registering it with DI.

---

### Scene Interception

Use `LHSceneInterceptException` to redirect to a different scene during a transition.

```csharp
// Throw inside TransitionDataBase.LoadSceneState
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    if (!isLoggedIn)
        throw new LHSceneInterceptException(new LoginTransitionData());
}
```

Interception is only valid during `LoadNextSceneStatePhase`. Throwing in any other phase results in an `InvalidOperationException`.

The scene that it redirects to can redirect again. After more than 10 redirects in a row, the transition fails with an `InvalidOperationException`: two scenes that redirect to each other would never end.

---

### Back Navigation

Calling `ISceneManager.BackScene()` walks back through the transition history stack to resolve the return destination.

- Entries with `CanTransition = false` or `CanBackTransition = false` are skipped
- Entries with the same `MainSceneId` as the current scene are not used as the destination either
- If no destination is found, it does nothing and the stack is unchanged (for example, Back after A → B (`CanBackTransition = false`) → A)
- A call during a transition (`IsTransition` is `true`) throws (see [Refused Requests](#refused-requests)). Check `IsTransition` before calling

```csharp
// Go back to the previous scene
await sceneManager.BackScene();

// Go back with a specific transition type
await sceneManager.BackScene(TransitionType.Cross);
```

You can also pass a `backMainSceneId` argument to `TransitionScene` to trim the stack down to a specified scene after transitioning, so that `BackScene` from the new scene returns to that scene (useful for shortcut navigation to a specific scene). For example, with the stack A → B → C, transitioning to D with `backMainSceneId: A` leaves the stack as A → D. If the specified scene is not in the stack, `LHSceneTransitionRefusedException` is thrown before the transition starts (no transition happens and the stack is unchanged). If you specify the destination scene itself, its existing entry and everything above it are replaced by the new entry.

#### History entries and ISceneHistory

`SceneManager` is the only owner of the back history. Each history entry (one visit) has a `SceneHistoryEntryId`. Two visits to the same `MainSceneId` get different ids.

- The transition `context` carries `CurrentHistoryEntryId`, the entry being left (`null` on the first transition), and `NextHistoryEntryId`, the entry being entered: a new id on Forward, the target visit's id on Back
- An extension that follows the history registers an `ISceneHistoryObserver` with `ISceneHistory.AddObserver`. It is told the id of each entry that left the history, once per entry. Registering the same observer twice, or removing an unregistered one, throws
- Reported entries: the entry left by Back, entries skipped while looking for the Back target, the target of an intercepted Back, and entries trimmed by `backMainSceneId`. They are reported together when the transition completes
- `PreReboot()` reports every remaining entry. Entries of a transition that ended with an exception are reported then
- An observer that throws does not make the transition fail. The exception is logged, and the other observers are still told

If you implement `ISceneTransitionContextFactory` or `ISceneTransitionController` yourself, add the `currentHistoryEntryId` and `nextHistoryEntryId` parameters.

---

### Current Main Scene

`ISceneManager.CurrentMainSceneId` returns the ID of the current main scene.

- It is updated when a transition completes. During a transition it still holds the ID of the previous scene
- When a transition is redirected by interception, it holds the redirect target's ID
- It is `null` before the first transition and after `PreReboot()`

---

### Refused Requests

`TransitionScene` / `BackScene` do not drop these requests silently. They refuse them with an `LHSceneTransitionRefusedException`. The transition does not start, and the scenes and the history stay as they are.

- A call during another transition (`IsTransition` is `true`)
- A call during a reboot, from `Reboot()` until the Launcher scene is loaded
- `TransitionScene` to the current main scene
- `TransitionScene` with a `backMainSceneId` that is not in the history

`LHSceneTransitionRefusedException` derives from `InvalidOperationException`. A refused request breaks nothing, so there is no need to call `Reboot()`.

---

### Cancelled Transitions

`TransitionScene` / `BackScene` throw `OperationCanceledException` when the transition is cancelled: when the app (or Play Mode in the Editor) ends, when the scope that owns `SceneManager` is disposed, or when processing inside the transition is cancelled.

- The `CancellationToken` passed to `LoadSceneState`, `OnEnter`, `OnLeave` and so on is cancelled when the app ends, when the scope is disposed, and when another part of the same transition fails. Pass it to whatever you await there. Leaving the scene does not cancel it, so use `destroyCancellationToken` for work that goes on after the transition
- A cancellation is not treated as a failure: no error is logged, `IsTransition` returns to `false`, and `CurrentMainSceneId` keeps the ID of the scene before the transition
- A cancelled `BackScene` has already taken the entries it was leaving and its target out of the history. Observers are told about them when the next transition completes, or by `PreReboot()`
- When you catch exceptions to call `Reboot()`, leave out the cancellation and the [refused requests](#refused-requests): `catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))`
- If your own processing is cancelled while the app keeps running (for example a timeout reported as `TaskCanceledException`), the scenes may be left half switched. Throw another exception there so that the caller handles it as a failure
- If you implement `ISceneTransitionController` yourself, let `OperationCanceledException` out. A normal return counts as a completed transition

---

### Launch and Reboot

`IApplicationLauncher` (implemented by `ApplicationLauncher`) owns the app's launch and reboot sequence. The product implements `IApplicationLaunchProcess` and only writes the work for each step. The Launcher scene is the scene at index 0 in Build Settings.

| Method | Order of execution |
|---|---|
| `Launch()` | `OnFirstLaunch` → `OnLaunch` → transition to the scene from `GetEntryTransitionData` → unload the Launcher scene |
| `Reboot()` | Wait for the transition to complete → `SaveSceneState` of the scene on screen → `OnPreReboot` → `OnLeave` and `OnUnload` of the loaded scenes → load the Launcher scene with Single → `OnLaunch` → transition → unload the Launcher scene |

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();  // implementation of IApplicationLaunchProcess

await applicationLauncher.Launch(cancellation);  // from ProductEntryPoint
await applicationLauncher.Reboot();               // returning to the title, after an exception during a transition, etc.
```

- Both complete after the transition and the Launcher unload have finished, and exceptions propagate to the caller.
- `OnFirstLaunch` is re-run on every `Reboot` until it succeeds once.
- `Reboot()` during a reboot joins the running reboot. `Reboot()` while `Launch()` is running, and a second `Launch()`, throw `InvalidOperationException`.
- `Reboot()` waits for the scene transition to complete, so do not await it from inside scene transition processing such as `OnEnter` (call it with `Forget()`).
- From the call of `Reboot()` until the Launcher scene is loaded, the input is blocked and new transitions are refused, also inside `OnPreReboot`. A dialog that waits for the user there needs `IsSystem` set to `true`.
- A scene that has not been entered completely is not saved. A scene whose `OnEnter` was called gets its `OnLeave`, even when `OnEnter` failed.
- When a scene throws while it is saved or left, the exception is logged and the reboot goes on. It waits at most 5 seconds in total for `OnLeave` and `OnUnload`. There is no limit for `SaveSceneState`, so set your own time limit when you communicate with a server there.
- When `OnPreReboot` throws, the reboot ends there and the scene on screen stays. The `CancellationToken` passed to `Reboot()` can also stop the reboot only until `OnPreReboot` has ended. After that it is ignored.
- `ISceneManager.PreReboot()` throws `InvalidOperationException` when called during a scene transition.
- If you implement `ISceneManager`, `IMainSceneManager`, `IModuleSceneManager` or `ISceneTransitionController` yourself, implement `BeginReboot`, `GetLoadedScenes`, `BlockInput` and `UnblockInput` too. With the default implementations, a reboot does not call `OnLeave` and `OnUnload`, and blocks neither the input nor new transitions.

See [Setup Guide Step 5](./setup/step5.md) for details.

---

### SceneCameraManager

Automatically rebuilds the URP camera stack on every transition.

- The cameras that the main scene returns from `GetSceneCameraList()` are sorted by `SceneCameraType` and `CameraDefaultDepth`
- The first camera is set as **Base**, the rest as **Overlay**
- The UI camera (used by Canvas) is always added as the last Overlay

A scene with a 3D or 2D world needs a camera of its own. Add `SceneCamera` to the GameObject of the Camera, set **Scene Camera Type** and **Bind Camera**, and return it from the main scene. The UI is then drawn on top of it. Cameras of module scenes are not collected.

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

`SceneCamera` takes the default depth from the Camera. For another order, implement `ISceneCamera` and return the appropriate `SceneCameraType` and `CameraDefaultDepth`.

The camera of such a scene is on only while the scene is visible, and URP renders an Overlay camera only together with a Base camera. So nothing is drawn after such a scene was left until the next scene is visible, and also while such a scene loads something before it becomes visible. Not even a Canvas in **Screen Space - Overlay** is drawn: the screen keeps its last pictures. It is the same during a reboot and after a transition that has failed.

For a loading screen or an error dialog in this time, add `UICameraFallback` to the GameObject of the UI camera. It renders the UI camera while no Base camera is on that has it in its stack. If your product has another Base camera with a depth of 0 or less, the UI is drawn on top of it. Otherwise the UI is drawn alone on **Background Color**, which replaces the last picture. That is also the case when URP cannot stack the two cameras because they have a different **Viewport Rect** or another type of renderer. A Base camera of your product that has to stay in front of the UI needs a higher depth than the UI camera, for example 100.

On every rebuild the stack is built only from the current camera list: the new Base camera's stack is cleared right after it is set up as Base, then the Overlay cameras are added in order. A stack configured on a camera in the Inspector is discarded. The previous Base camera is cleared only while it is still alive and differs from the new Base camera (it may already be destroyed by an Exclusive transition); Overlay cameras are never cleared.

---

### Play Mode Start Scene (Editor only)

Entering Play Mode from an arbitrary open scene (for example a module scene) builds that scene's LifetimeScope before the product starts, which breaks the startup. `PlayModeStartSceneSettings` makes the Editor always enter Play Mode from a fixed start scene.

- Settings asset: `Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset` (menu `Lighthouse/Settings/PlayModeStartSceneSettings`). Created automatically when the Editor loads scripts, whether the feature is enabled or not (except in batch mode and while building a player), or when the menu is opened, like `SceneEditSettings`. It is disabled by default, so Play Mode does not change.
- `enablePlayModeStartScene`: disabled by default, so importing the package does not change how Play Mode starts. While it is disabled, a start scene that the project or another tool set with `EditorSceneManager.playModeStartScene` is left as it is.
- `startScene`: the scene Play Mode starts from. Enabled with no start scene is reported as an error and Play Mode starts from the open scene.
- `excludedScenes`: scenes meant to be played on their own (benchmarks, sandboxes). While one of them is the active scene, Play Mode starts from it.
- During a Unity Test Framework run the start scene is never redirected. The Test Framework is an optional reference (`versionDefines`); without it only the PlayMode test scene (`Assets/InitTestScene*`) is detected.

---

### Play Mode Compile Guard (Editor only)

With the domain reload on entering Play Mode disabled (Enter Play Mode Options), a script compilation that cuts into the entry reloads the domain halfway, and the first scene runs before its injection. This happens when you press Play right after switching branches, for example. `PlayModeCompileGuard` cancels entering Play Mode in that case and logs an error.

- Wait for the compilation to finish, then enter Play Mode again
- There is nothing to configure. With domain reload enabled the guard does nothing

---

## ScreenStack

**Package:** `com.lisearcheleeds.lighthouse-extends.screenstack`  
**Dependencies:** `com.lisearcheleeds.lighthouse` (core)

A module for managing dialogs and overlays in a stack. Open / Close operations are queued and executed sequentially after the previous operation completes.

### IScreenStackModule API

```csharp
// Add data to the queue only (does not open immediately)
await screenStackModule.Enqueue(new SampleDialogData());

// Open the front of the queue (requires a preceding Enqueue)
await screenStackModule.Open();

// Open this screen now, even if others are waiting in the queue (typically use this)
await screenStackModule.Open(new SampleDialogData());

// Close the frontmost screen
await screenStackModule.Close();

// Close the screen corresponding to specific data
await screenStackModule.Close(myDialogData);

// Close all screens in the current scene's stack
await screenStackModule.ClearCurrentAll();

// Clear the entire stack across all scenes
await screenStackModule.ClearAll();
```

---

### When a Call Fails

Every call gets its own result, and the calls behind a failed one still run.

- **Wrong call:** `Open()` while the queue is empty, or `Open(data)` for the screen that is on top already, throws an `InvalidOperationException`. Nothing changes.
- **Failed creation:** when the factory throws, for example because an asset could not be loaded, the new screen is not opened. The open screens stay as they are, and the caller gets the exception.
- **Exception in a screen:** when a method of a screen throws, all screens are removed, because their state is unknown. The saves of other scenes are discarded too. The caller gets the exception.
- **Cancellation:** a screen that throws an `OperationCanceledException` before it is open is removed again, and the screen below stays open. The caller of `Open` gets the exception. While a screen closes, a cancellation stops nothing: the screen is closed.
- **End of the scope:** when the app (or Play Mode in the Editor) ends, or the module scene is unloaded, the `CancellationToken` passed to `CreateScreenStackInstance` is cancelled. All calls that have not finished throw an `OperationCanceledException`. The same happens at a reboot.

Do not `await` a call inside a method of a screen, such as `OnEnter` or `OnLeave`. The call waits for the current operation, and the current operation waits for the call, so neither ends. Use `Forget()` there. The same goes for `TransitionScene` and `BackScene`, because they close the screens on the way. The handler of a button is not part of an operation, so it can `await` all of them.

---

### IScreenStackData

The interface implemented by each screen's data class.

| Property | Type | Description |
|---|---|---|
| `IsSystem` | `bool` | If `true`, placed on the system Canvas layer (renders above normal UI) |
| `IsOverlayOpen` | `bool` | If `true`, opens without playing the OutAnimation on the previous screen (overlay display) |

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

### ScreenStackBase Lifecycle

The base MonoBehaviour class attached to each dialog Prefab.

| Method | Timing |
|---|---|
| `OnInitialize()` | Immediately after Prefab instantiation, before display |
| `OnEnter(isResume)` | When this screen becomes the top of the stack. `isResume=true` when returning after another screen closes |
| `PlayInAnimation()` | In-animation. Initialize with `ResetInAnimation()` |
| `OnLeave()` | When another screen opens on top, or just before being removed from the stack. Once for every `OnEnter` |
| `PlayOutAnimation()` | Out-animation. Initialize with `ResetOutAnimation()` |
| `Dispose()` | Destroy the GameObject after closing |

---

### Suspend / Resume

Scenes inheriting from `ScreenStackModuleSceneBase` preserve the stack state across scene transitions.

- **Forward transition**: `Suspend` (saves) the current stack before leaving
- **Back transition**: closes the current stack without saving it, then `Resume` (restores) the saved stack on entry
- **Reboot**: calls `OnLeave` of the open screens and closes all of them without an animation. The saved stacks are discarded too

This enables a workflow where a dialog remains open when navigating to another scene, and is restored upon returning. Data that is still in the queue is saved too, and is open after the return.

A screen that the next main scene opens in its `OnEnter` belongs to the next scene. On a back transition it opens on top of the restored screens.

A stack is saved per scene history entry (`SceneHistoryEntryId`). Two visits to the same scene keep separate saves, and going back restores the save of the visit you return to. A save is discarded when `ISceneHistory` reports its entry as removed, so saves never outlive the history. The history rules (push, back, trim) live in `SceneManager` only.

A save can disappear earlier than its entry. For example, a scene without the ScreenStack module in between destroys the `ScreenStackManager` scope together with its saves. Going back to such a visit logs a warning and restores no stack.

---

### ScreenStackModuleProxy

A proxy class for accessing the stack API across DI scopes.

- `ScreenStackModuleProxy` (scene scope) holds a reference to `ScreenStackModule` (module scope)
- The caller injected with `IScreenStackModule` from the scene scope can use the API without worrying about scope differences
- While the module scene is not loaded, calls do nothing. `Enqueue` and `Open` log a warning

---

### Code Generation

Boilerplate code for dialogs can be automatically generated from the editor menu.

- **ScreenStackDialogScriptGeneratorWindow**: Generates View / Data classes for dialogs from templates
- **ScreenStackEntityFactoryGenerator**: Automatically generates switch branches for `IScreenStackEntityFactory`

#### Deleting, renaming or moving types

If you delete or rename an `IScreenStackData` implementation or a dialog class, or move it to another namespace, the generated factory (`ScreenStackEntityFactory.g.cs`) still refers to the old type and fails to compile.

When you are working in the Editor, no manual steps are needed. The generator detects this error and rewrites the generated file as an empty factory (same class name and constructor). After the project compiles, it regenerates the factory from the current types. If you delete every dialog, the empty factory stays.

If it does not recover on its own (for example, the project already had the error when the Editor was opened), run **Lighthouse > Generate > Auto > Reset "ScreenStackEntityFactory" to empty**. If the menu is not available, delete the lines in the generated file that refer to missing types (the switch arm); the factory is regenerated after the next compile.

The generated code writes type names fully qualified from `global::`, so nested types and types with the same simple name in different namespaces compile. Generic types and types declared inside a non-public type cannot be referenced, so they are skipped with a warning.

If the content regenerated after a reset is the same as the content that failed to compile last time, the generator does not write it again and stops with an error, so it does not loop between resetting and regenerating. Fix the types named in the compile errors before that error; the factory is regenerated as soon as the generated content changes.

---

## Addressable

**Package:** `com.lisearcheleeds.lighthouse-extends.addressable`  
**Dependencies:** UniTask · Unity Addressables

A ref-counted Addressables wrapper with scoped asset lifetime management and parallel loading support. Assets are tracked per address and type; multiple scopes sharing the same asset reuse the underlying `AsyncOperationHandle`, and `Addressables.Release` is called only when the last handle is disposed.

### IAssetManager

Register `AssetManager` with DI and inject `IAssetManager`. Call `CreateScope()` to obtain an `IAssetScope` for loading assets.

```csharp
// VContainer example
builder.Register<AssetManager>(Lifetime.Singleton).As<IAssetManager>();
```

### IAssetScope

Create one scope per scene (or per logical loading context). Disposing the scope releases all handles it holds at once.

```csharp
IAssetScope scope = assetManager.CreateScope();

// Load a single asset by address
IAssetHandle<Sprite> handle = await scope.LoadAsync<Sprite>("ui/icon_home", ct);
icon.sprite = handle.Asset;

// Load multiple assets by address list (sequential)
IReadOnlyList<IAssetHandle<Sprite>> handles =
    await scope.LoadAsync<Sprite>(new[] { "ui/icon_a", "ui/icon_b" }, ct);

// Load all assets matching a label
IReadOnlyList<AudioClip> clips = await scope.LoadByLabelAsync<AudioClip>("bgm", ct);

// Load it if registered; otherwise null (no error log)
IAssetHandle<Sprite> overrideIcon =
    await scope.LoadIfExistsAsync<Sprite>("ui/icon_home_override", ct);

// Only check whether it is registered (does not load)
bool hasOverride = await scope.ExistsAsync<Sprite>("ui/icon_home_override", ct);

// Release all handles acquired by this scope
scope.Dispose();
```

| Method | Description |
|---|---|
| `LoadAsync<T>(string address, ct)` | Loads a single asset by address. Returns `IAssetHandle<T>`. |
| `LoadAsync<T>(IReadOnlyList<string> addresses, ct)` | Loads multiple assets sequentially. Returns `IReadOnlyList<IAssetHandle<T>>`. |
| `LoadByLabelAsync<T>(string label, ct)` | Loads all assets matching a label. Returns `IReadOnlyList<T>`. |
| `ExistsAsync<T>(string address, ct)` | Returns whether an asset of type `T` is registered at the address. Does not load the asset. |
| `LoadIfExistsAsync<T>(string address, ct)` | Loads the asset and returns `IAssetHandle<T>` if it is registered; otherwise returns `null`. Use it for optional assets: `LoadAsync` on an unregistered address makes Addressables log an error. |
| `TryLoadAsync(ParallelLoadData data, ct)` | Loads multiple heterogeneous assets in parallel. Partial failures are tolerated. Returns `ParallelLoadResult`. |
| `Dispose()` | Releases all handles acquired through this scope. |

Use `ExistsAsync` / `LoadIfExistsAsync` only for **assets whose absence is valid by design** (for example, an optional per-ID override). Load an asset that must exist with `LoadAsync`, so that a missing asset stops with an error. Using them for a required asset turns a misspelled address or a forgotten group into a silent fallback.

### IAssetHandle\<T\>

| Member | Description |
|---|---|
| `Asset` | The loaded `UnityEngine.Object` |
| `IsDisposed` | `true` after `Dispose()` is called |
| `Dispose()` | Decrements the ref count; `Addressables.Release` fires when the count reaches 0 |

Individual handles can be disposed early (before scope disposal) to free memory sooner.

### Parallel Loading

`TryLoadAsync` starts all loads simultaneously and collects individual results. Unlike a standard `WhenAll`, a failure in one request does not cancel the others.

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
    Debug.LogWarning("BGM failed to load");
```

| Member | Description |
|---|---|
| `ParallelLoadData.Add<T>(string address)` | Registers a load request. Returns an `AssetRequest<T>` token. |
| `ParallelLoadResult.IsSuccess<T>(request)` | Whether the request succeeded. |
| `ParallelLoadResult.Get<T>(request)` | Returns the `IAssetHandle<T>`, or `null` if the request failed. |

### Cancellation Behaviour

Passing a `CancellationToken` cancels the **await** but does not cancel the underlying Addressables operation — because that handle may be shared with other callers. If the token fires, an `OperationCanceledException` is thrown and the reference count for that address is decremented. The handle is not added to the scope.

`TryLoadAsync` throws as well, because a cancellation is not a failed request. The assets that were loaded before it are released.

---

## Animation

**Package:** `com.lisearcheleeds.lighthouse-extends.animation`  
**Dependencies:** None (can be used standalone without the core package)

Components for playing `AnimationClip` In/Out animations via `PlayableGraph`.

### LHTransitionAnimator

A component that connects to the `ResetInAnimation` / `InAnimation` / `OutAnimation` hooks of scenes and dialogs.

```csharp
// Example: call it from the hooks of a scene. ResetInAnimation shows the first frame until the in-animation starts
public override void ResetInAnimation(ISceneTransitionContext context)
    => transitionAnimator.ResetInAnimation();

protected override UniTask InAnimation(ISceneTransitionContext context)
    => transitionAnimator.InAnimation();

protected override UniTask OutAnimation(ISceneTransitionContext context)
    => transitionAnimator.OutAnimation();
```

| Inspector Setting | Description |
|---|---|
| `animator` | The `Animator` that plays the clips. When it is empty, the one on the same GameObject is used |
| `inAnimationClips` | AnimationClips played on entry. All of them are played at the same time, and the animation ends with the longest one |
| `inDelayMilliSec` | Wait time before the in-animation starts (milliseconds) |
| `outAnimationClips` | AnimationClips played on leave, also all at the same time |
| `outDelayMilliSec` | Wait time before the out-animation starts (milliseconds) |

- The wait time and the clips run in real time, also while `Time.timeScale` is `0`.
- The last call counts. It stops the animation that is playing, and also one that is still waiting to start.
- `InAnimation()` and `OutAnimation()` end normally when another call stops them. No exception is thrown.
- Clips created in the Animation window have **Loop Time** on. Turn it off, or a key at the very end, for example one that hides an object, has no effect. In clips created with **Assets > Create > Animation > Animation Clip** it is off.

### LHSceneTransitionAnimator / LHSceneTransitionAnimatorManager

`LHSceneTransitionAnimatorManager` plays several `LHSceneTransitionAnimator` components of a scene together. Call it from `ResetInAnimation`, `InAnimation` and `OutAnimation` of the scene (see [Setup Guide Step 8](./setup/step8.md)). With **Is Auto Collect** on, the Editor collects the components of the active child objects. **Collect Animators** does it at once.

`LHSceneTransitionAnimator` is an `LHTransitionAnimator` with these settings. All of them are on by default.

| Inspector Setting | When it is off |
|---|---|
| `invokeResetInAnimation` | `ResetInAnimation` of the manager leaves this component out |
| `invokeInAnimation` | `InAnimation` of the manager leaves this component out |
| `invokeOutAnimation` | `OutAnimation` of the manager leaves this component out |

With only `invokeInAnimation` off, the object stays at the first frame of its in-animation until you call `InAnimation()` of the component yourself.

---

## Language

**Package:** `com.lisearcheleeds.lighthouse-extends.language`  
**Dependencies:** R3

A service for switching the application language.

### Usage

```csharp
// Switch language (registered handlers run in parallel, then CurrentLanguage is updated)
await languageService.SetLanguage("ja", cancellationToken);

// Subscribe to the current language as an R3 ReactiveProperty
languageService.CurrentLanguage.Subscribe(lang => Debug.Log(lang));

// Register a handler called before language changes (used for pre-loading fonts and text)
languageService.RegisterChangeHandler(async (lang, ct) =>
{
    await LoadResourcesForLanguage(lang, ct);
});
```

`SetLanguage` updates `CurrentLanguage` only after all registered handlers complete. This guarantees that font and text resources are fully loaded before being reflected in the UI.

### SupportedLanguageSettings

A ScriptableObject managed in the Inspector. Configure the list of supported language codes and the default language.

```
Create > Lighthouse > Language > Supported Language Settings
```

| Setting | Description |
|---|---|
| `supportedLanguages` | List of valid language codes (e.g. `["ja", "en", "ko", "zh"]`) |
| `defaultLanguage` | Language code used on first launch (e.g. `"en"`) |

### ISupportedLanguageService

A service interface that wraps `SupportedLanguageSettings` for DI injection.

---

## Font

**Package:** `com.lisearcheleeds.lighthouse-extends.font`  
**Dependencies:** `com.lisearcheleeds.lighthouse-extends.language` · R3 · TextMesh Pro (part of Unity UI)

A service that automatically switches `TMP_FontAsset` based on the current language.

### Usage

```csharp
// Subscribe to the current font
fontService.CurrentFont.Subscribe(font => myText.font = font);

// Directly get the font for a specific language
TMP_FontAsset font = fontService.GetFont("ja");
```

`FontService` registers a change handler with `ILanguageService`, so `CurrentFont` is automatically updated whenever `SetLanguage` is called.

### LanguageFontSettings

A ScriptableObject that maps language codes to `TMP_FontAsset` instances.

```
Create > Lighthouse > Font > Language Font Settings
```

| Setting | Description |
|---|---|
| `entries` | List of language code and FontAsset pairs |
| `defaultFont` | Font used when no matching entry is found for a language code |

---

## TextTable

**Package:** `com.lisearcheleeds.lighthouse-extends.texttable`  
**Dependencies:** `com.lisearcheleeds.lighthouse-extends.language`

A localization service that loads per-language TSV files and resolves text from keys.

### Usage

```csharp
// Get text by passing ITextData ({param} placeholders are resolved)
string text = textTableService.GetText(new TextData("HomeTitle"));

// Example with parameters (TSV: "Retries left: {count}" → runtime: "Retries left: 3")
var data = new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 });
string text = textTableService.GetText(data);
```

### ITextTableLoader

An interface that abstracts the actual TSV loading logic. Implement on the project side and register with DI.

```csharp
public class MyTextTableLoader : ITextTableLoader
{
    public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(
        string languageCode, CancellationToken ct)
    {
        // Load the text of this language and return it as pairs of key and text
    }
}
```

[Step 3 of the setup guide](./setup/step3.md#3-3-implement-itexttableloader) has a complete implementation.

### TextData.CreateTextData (Editor only)

A helper method for adding new keys while implementing in the editor.

```csharp
// Editor only: the key is the category followed by the textKey, here "HomeTitle"
var data = TextData.CreateTextData("Home", "Title", "Welcome");
```

**Lighthouse > TextTable > Generate TextTable raw from scripts** adds the text to the table of the category (`Home.en.tsv` and the files of the other languages) and rewrites the code to `new TextData("HomeTitle")`.

- The category, the textKey and the text must be one string literal each. A call with any other expression, such as `"Price: " + price`, stays as it is, and the Console shows where it is. For a value that is known at runtime, write `{price}` in the text and pass the value as the fourth argument.
- A key that already has this text, in any table and in at least one language, keeps its table and its translations. The text is only added in languages where the key has none. If the key only has other texts, the call stays as it is.
- The scripts are changed after the TSV files are saved. This needs at least one language: add it with **Add Language** in the editor window first.

### Editor Window

Open the window from **Lighthouse > TextTable > Open Editor** to:

- View and edit all keys and translation texts across scenes and Prefabs
- Find keys that are in more than one table with **Check Duplicates**
- Find keys whose text is missing in one or more languages with **Check Missing** (the open scene stays as it is)

A table has one TSV file for each language, for example `Global.en.tsv` and `Global.ja.tsv`. It is either `Global`, or belongs to one scene, Prefab or category. The game only knows the tables that your `ITextTableLoader` reads, so add every new table there. **Add Language** creates a file of the new language for every table.

Your edits are not written before you press **Save**. The window asks before it leaves unsaved changes, and keeps them when Unity reloads the scripts. It also asks before it replaces a text that somebody else has changed in the file in the meantime. While a TSV file cannot be read, for example because another application uses it or because it is not encoded as UTF-8, the window does not save anything.

> **Note:** A text that you leave empty is not written to the TSV file. The game shows the key instead, so you notice the missing translation.

---

## TextMeshPro

**Package:** `com.lisearcheleeds.lighthouse-extends.textmeshpro`  
**Dependencies:** `com.lisearcheleeds.lighthouse-extends.texttable` · `com.lisearcheleeds.lighthouse-extends.font`

An extended component inheriting from `TextMeshProUGUI` that automatically updates text and font when the language changes.

### Usage

**Setting in the Inspector:**

Simply enter a key string in the **Text Key** field of the `LHTextMeshPro` component. When the language changes, it automatically fetches the text from `TextTableService` and updates.

**Setting in code:**

```csharp
// Set text by passing ITextData
lhText.SetTextData(new TextData("HomeTitle"));

// With parameters
lhText.SetTextData(new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 }));
```

If `TextTableService` is not registered, the key string is displayed as-is. If `FontService` is not registered, automatic font updates are skipped (the manually set font is preserved).

---

## InputLayer

**Package:** `com.lisearcheleeds.lighthouse-extends.inputlayer`  
**Dependencies:** Input System

Provides stack-based input dispatching over an `InputActionAsset`. Events are passed from the top layer downward and stop when consumed or blocked.

### Registration

```csharp
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
}, Lifetime.Singleton);
```

While `IInputBlocker` blocks the input, for example during a scene transition or while a dialog opens or closes, the layers receive no new input, not even the layer of a system dialog in front of the input blocker. They only receive the `canceled` of a press that they received before. A button that is pressed meanwhile stays ignored until it is pressed again. The value of a stick reaches the layers again with its first change after the block.

Without the second argument, the layers also receive input while it is blocked. `builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces()` does the same and takes the `InputActionAsset` from the container.

### Usage

```csharp
// Push a layer and enable the ActionMap. The layer receives every enabled action, also those of other maps
inputLayerController.PushLayer(myLayer, myActionMap);

// Push a layer and enable only these actions. The layer receives no others
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back });

// With a priority (default: 0). A layer with a higher priority stays above the others, whatever is pushed later
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back }, 1);

// Pop the layer that was pushed last
inputLayerController.PopLayer();

// Pop a specific layer by reference
inputLayerController.PopLayer(myLayer);
```

### Implementing IInputLayer

```csharp
public class HomeInputLayer : IInputLayer
{
    // If true, blocks all event propagation to lower layers
    public bool BlocksAllInput => false;

    public bool OnActionStarted(InputAction.CallbackContext ctx)
    {
        // Return true to consume the event (it won't reach lower layers)
        return false;
    }

    public bool OnActionPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.action.name == "Back")
        {
            // Handle back button
            return true; // consumed
        }
        return false;
    }

    public bool OnActionCanceled(InputAction.CallbackContext ctx) => false;
}
```

| Behavior | Description |
|---|---|
| `return true` | Consumes the event. Does not reach lower layers |
| `return false` | Passes the event through to lower layers |
| `BlocksAllInput = true` | Blocks all propagation to lower layers regardless of return value |

`canceled` is the exception: a layer that received the `started` or `performed` of an action always receives its `canceled` while it stays in the stack, even if an upper layer consumed the event or blocks all input. A layer that starts something on release has to expect this call while an upper layer blocks all input.

The Input System sends no `canceled` after the `performed` of a **Tap**, **Slow Tap** or **Multi Tap**, and none for a **Pass Through** action. A layer that misses this `performed` receives the next `canceled` of the action, if there is one.

Popping a layer disables its actions, except those that another layer in the stack still uses.

Keep in mind:

- Layers only stop events. Code that reads a value itself, for example with `action.ReadValue` or `Keyboard.current`, gets it even behind a dialog or while the input is blocked.
- A key that is bound in two enabled maps triggers two actions. When a layer consumes one of them, the other one still goes to the layers below.

---

## UIComponent

**Package:** `com.lisearcheleeds.lighthouse-extends.uicomponent`  
**Dependencies:** `com.lisearcheleeds.lighthouse` (core)

A collection of general-purpose UI components. `LHCanvasSceneObject` and `LHInputBlocker` are the parts that the [scene system needs](#registration).

### LHButton

A button component inheriting from `UnityEngine.UI.Button`. Works with `ExclusiveInputService` to prevent simultaneous taps in multi-touch environments.

- If multiple `LHButton` instances are tapped simultaneously, only the first tap is accepted
- Automatically resets the pressed state when the app goes to the background
- If `ExclusiveInputService` is not registered, several buttons can be tapped at the same time, as with a standard `Button`
- A key or a gamepad presses the selected button, whatever is in front of it. `LHButton` ignores this while an `LHInputBlocker` or an `LHRaycastTargetObject` covers the center and the corners of its visible part, as during a scene transition or behind a dialog. The hit area of a smaller button on top of it is not enough. For a button that is out of sight or has no raycast target, only what covers the whole screen counts

### LHButtonHitChecker

Presses an `LHButton` from code, like a tap on the center of its visible part or on its pivot. Nothing happens when the button is not interactable or something covers it. With this, a key can do the same as a button on the screen:

```csharp
void OnBack()
{
    LHButtonHitChecker.TryClick(closeButton);
}
```

`TryClick` returns whether the button was pressed. `IsHittable` only checks whether it can be pressed now.

### ExclusiveInputService

A service that exclusively manages pointer IDs. Used automatically by `LHButton`; direct access is rarely needed.

Register it with `RegisterExclusiveInput()`. This is the only way to register it (the `ExclusiveInputService` type is internal). It is created when the scope is built, so the `LHButton` guard works even if nothing resolves it. To use it outside buttons, resolve `IExclusiveInputService`.

```csharp
builder.RegisterExclusiveInput();
```

### LHRaycastTargetObject

A transparent `Graphic` component that only receives raycasts without rendering anything. Use this to define hit areas for buttons without an image.

Requires a `CanvasRenderer` component (attached automatically).

### LHCanvasSceneObject

Implements `ICanvasSceneObject`: holds the UI camera and the EventSystem that all scenes share. The scene system shows the Canvases of the scenes with this camera and adds it to the camera stack.

### LHInputBlocker

Implements `IInputBlocker`: covers the screen while at least one block is held. The scene system blocks the input during transitions with it. You can hold blocks of your own too:

```csharp
using (inputBlocker.Block<HomePresenter>())
{
    await LoadAsync();
}
```

`IsBlocked` is `true` while a block is held. The [input layers](#inputlayer) use it to ignore keys as well. If you implement `IInputBlocker` yourself, implement `IsBlocked` too: its default is `false`, and then nothing stops the keys.

### DefaultCanvasSceneEditorOnlyObject

Implements `IEditorOnlyObjectCanvasScene`: shows the Canvases of the open scenes with the UI camera while you edit. The editor places the Prefab that is assigned in `SceneEditSettings` in the open scene. The object is not saved with the scene and does not exist in Play Mode. The preview has the same camera and Canvas settings as the running app. [Step 1 of the setup guide](./setup/step1.md#1-4-create-the-canvassceneobject-and-canvassceneeditoronlyobject-prefabs) creates this Prefab.
