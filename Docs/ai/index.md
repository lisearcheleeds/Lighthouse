# Lighthouse — AI Reference Index

This file is intended to be loaded by an AI agent at the start of a session to understand the Lighthouse framework's capabilities, interfaces, and file locations.  
For full implementation details, read the source files referenced in each section directly.

---

## Framework Overview

Lighthouse is a Unity 6 (URP) application framework built on VContainer (DI) and UniTask (async).

| Feature | Package |
|---|---|
| Scene transition & stack management | `com.lisearcheleeds.lighthouse` |
| Dialog / overlay management | `com.lisearcheleeds.lighthouse-extends.screenstack` |
| Multi-language switching | `com.lisearcheleeds.lighthouse-extends.language` |
| Font switching per language | `com.lisearcheleeds.lighthouse-extends.font` |
| Localized text via TSV | `com.lisearcheleeds.lighthouse-extends.texttable` |
| TextMeshPro auto-update | `com.lisearcheleeds.lighthouse-extends.textmeshpro` |
| Input layer stack | `com.lisearcheleeds.lighthouse-extends.inputlayer` |
| UI components | `com.lisearcheleeds.lighthouse-extends.uicomponent` |
| Transition animations | `com.lisearcheleeds.lighthouse-extends.animation` |
| Ref-counted asset loading (Addressables) | `com.lisearcheleeds.lighthouse-extends.addressable` |

**Assemblies:** all of them have `autoReferenced: false`, so product code needs an assembly definition that references them. The runtime assemblies are `Lighthouse.Runtime` and `LighthouseExtends.{Addressable|Animation|Font|InputLayer|Language|ScreenStack|TextMeshPro|TextTable|UIComponent}.Runtime`. The generated code has to lie in the folder of the product assembly.

---

## Repository File Structure

```
Client/Assets/
├── Lighthouse/
│   ├── Runtime/Scripts/Scene/          # Core scene management
│   │   ├── SceneBase/                  # Scene base classes
│   │   ├── SceneCamera/                # URP camera stack management; UICameraFallback for the UI camera
│   │   ├── SceneTransitionPhase/       # Transition phase definitions
│   │   └── SceneTransitionStep/        # Transition step definitions
│   └── Editor/Scripts/
│       ├── Menu/LighthouseEditor.cs    # Menu items & settings creation
│       └── ScriptGenerator/            # Code generation tools
│
└── LighthouseExtends/
    ├── Addressable/Runtime/Scripts/
    ├── Animation/Runtime/Scripts/
    ├── Font/Runtime/Scripts/
    ├── InputLayer/Runtime/Scripts/
    ├── Language/Runtime/Scripts/
    ├── ScreenStack/Runtime/Scripts/
    ├── TextMeshPro/Runtime/Scripts/
    ├── TextTable/Runtime/Scripts/
    └── UIComponent/Runtime/Scripts/
```

---

## Core Interfaces

### ISceneManager
**File:** `Lighthouse/Runtime/Scripts/Scene/ISceneManager.cs`  
**Namespace:** `Lighthouse.Scene`  
**DI registration:** `builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
bool IsTransition { get; }
MainSceneId CurrentMainSceneId { get; }   // main scene of the last completed transition; null before the first one and after PreReboot
UniTask TransitionScene(TransitionDataBase nextTransitionData,
    TransitionType transitionType = TransitionType.Auto,
    MainSceneId backMainSceneId = null);
UniTask BackScene(TransitionType transitionType = TransitionType.Auto);
IDisposable BeginReboot();                      // blocks input and refuses transitions until disposed. Called by IApplicationLauncher
UniTask PreReboot();                            // SaveSceneState → OnLeave → OnUnload of the loaded scenes, then clears the history
UniTask PreReboot(Func<UniTask> beforeLeave);   // the same, with beforeLeave between SaveSceneState and OnLeave. Called by IApplicationLauncher
```

`TransitionScene` / `BackScene` refuse a request with `LHSceneTransitionRefusedException` (derives from `InvalidOperationException`) while `IsTransition` is true, during a reboot, for the current main scene, and for a `backMainSceneId` that is not in the history. Nothing changes then, so no reboot is needed. `PreReboot` throws `InvalidOperationException` while `IsTransition` is true. To reboot, call `IApplicationLauncher.Reboot`, not `PreReboot`.

`TransitionScene` / `BackScene` throw `OperationCanceledException` when cancelled: the app (or Play Mode) ends, the scope that owns `SceneManager` is disposed, or processing inside the transition is cancelled. The token passed to the scene hooks (`LoadSceneState`, `OnEnter`, `OnLeave`, ...) is cancelled in the first two cases, and when another part of the same transition fails. Leaving the scene does not cancel it: use `destroyCancellationToken` for work that goes on after the transition. A cancellation logs no error, `IsTransition` returns to false and `CurrentMainSceneId` is unchanged. It is not a failure: a `catch` that calls `Reboot` must leave it out, like a refused request (`catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))`). A custom `ISceneTransitionController` must let it out, because a normal return counts as completed.

### ISceneHistory
**File:** `Lighthouse/Runtime/Scripts/Scene/ISceneHistory.cs`  
**Namespace:** `Lighthouse.Scene`  
**DI registration:** implemented by `SceneManager` (resolved through `AsImplementedInterfaces()`)  
`SceneManager` is the only owner of the back history. Each entry (one visit) has a `SceneHistoryEntryId`; the transition context carries `CurrentHistoryEntryId` (entry being left, null on the first transition) and `NextHistoryEntryId` (new id on Forward, the target visit's id on Back).

```csharp
void AddObserver(ISceneHistoryObserver observer);      // throws when already registered
void RemoveObserver(ISceneHistoryObserver observer);   // throws when not registered

// ISceneHistoryObserver
void OnHistoryEntriesRemoved(IReadOnlyList<SceneHistoryEntryId> removedEntryIds);
// Called once per removed entry: after a transition completes (Back-left, skipped, intercepted Back target, backMainSceneId-trimmed)
// and by PreReboot (every remaining entry, including those of a transition that ended with an exception).
```

### IApplicationLauncher
**File:** `Lighthouse/Runtime/Scripts/Scene/IApplicationLauncher.cs`  
**Namespace:** `Lighthouse.Scene`  
**DI registration:** `builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces()`  
Owns the launch / reboot sequence. The Launcher scene is the scene at build index 0. Requires an `IApplicationLaunchProcess` implementation in the same scope.

```csharp
bool IsLaunching { get; }
UniTask Launch(CancellationToken cancellationToken = default);   // OnFirstLaunch → OnLaunch → entry transition → unload Launcher. Once only.
UniTask Reboot(CancellationToken cancellationToken = default);   // wait transition → SaveSceneState → OnPreReboot → OnLeave and OnUnload → load Launcher (Single) → OnLaunch → entry transition → unload Launcher
```

From the call of `Reboot` until the Launcher scene is loaded, input is blocked and transitions are refused, also inside `OnPreReboot` (only system dialogs work there). An exception in `SaveSceneState`, `OnLeave` or `OnUnload` is logged and the reboot goes on. It waits at most 5 seconds in total for `OnLeave` and `OnUnload`, but without a limit for `SaveSceneState`. A scene whose `OnEnter` failed is not saved, but gets its `OnLeave`. The token of the caller is ignored once `OnPreReboot` has ended. Never await `Reboot` inside a transition (`OnEnter`, ...): it waits for the end of the transition.

### IApplicationLaunchProcess (implemented by the product)
**File:** `Lighthouse/Runtime/Scripts/Scene/IApplicationLaunchProcess.cs`  
Do not inject `IApplicationLauncher` into the implementation (circular dependency).

```csharp
UniTask OnFirstLaunch(CancellationToken cancellationToken);   // reruns on Reboot until it has succeeded once
UniTask OnLaunch(CancellationToken cancellationToken);
UniTask OnPreReboot(CancellationToken cancellationToken);     // the scene on screen has been saved and is still there. An exception ends the reboot here
TransitionDataBase GetEntryTransitionData();
```

### IMainSceneManager
**File:** `Lighthouse/Runtime/Scripts/Scene/IMainSceneManager.cs`  
**DI registration:** `builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
void SetEnqueueParentLifetimeScope(Func<IDisposable> factory);
IReadOnlyList<MainSceneBase> GetLoadedScenes();   // the scenes that a reboot saves and leaves. Your own implementation or wrapper must return them
```

### IModuleSceneManager
**File:** `Lighthouse/Runtime/Scripts/Scene/IModuleSceneManager.cs`  
**DI registration:** `builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
void SetEnqueueParentLifetimeScope(Func<IDisposable> factory);
IReadOnlyList<ModuleSceneBase> GetLoadedScenes();   // the scenes that a reboot leaves. Your own implementation or wrapper must return them
```

### ISceneGroupProvider
**File:** `Lighthouse/Runtime/Scripts/Scene/ISceneGroupProvider.cs`  
**DI registration:** `builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
SceneGroup GetSceneGroup(MainSceneId mainSceneId);
```

All main scenes of a group are loaded when it is entered, and stay loaded until it is left. The ones that are not on screen are switched off, but the entry points of their scopes (`ITickable` and others) go on.

### IScreenStackModule
**File:** `LighthouseExtends/ScreenStack/Runtime/Scripts/IScreenStackModule.cs`  
**Namespace:** `LighthouseExtends.ScreenStack`  
**DI registration:** `builder.Register<ScreenStackModuleProxy>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
UniTask Enqueue(IScreenStackData screenStackData);
UniTask Open();
UniTask Open(IScreenStackData screenStackData);
UniTask Close();
UniTask Close(IScreenStackData screenStackData);
UniTask ClearAll();
UniTask ClearCurrentAll();
```

Calls run one after another, and each one gets its own result. `Open()` opens the data that was enqueued first, `Open(data)` opens its data now. A wrong call (`Open()` with an empty queue, `Open(data)` for the screen on top) throws `InvalidOperationException` and changes nothing. A factory that throws changes nothing either. An exception in a method of a screen removes all screens and saves. Never `await` a call inside a method of a screen (`OnEnter`, `OnLeave`, ...): it waits for itself. The same goes for `TransitionScene` / `BackScene`. Use `Forget()` there. The handler of a button can await all of them. A forward transition saves the open screens for the scene being left, a back transition closes them and restores the saved ones. A screen that the next main scene opens in its `OnEnter` belongs to the next scene. A reboot calls `OnLeave` of the open screens, removes all screens and saves without an animation, and cancels the calls that have not finished.

### IAssetScope
**File:** `LighthouseExtends/Addressable/Runtime/Scripts/IAssetScope.cs`
**Namespace:** `LighthouseExtends.Addressable`
**DI registration:** `builder.Register<AssetManager>(Lifetime.Singleton).As<IAssetManager>()`, then `assetManager.CreateScope()`

```csharp
UniTask<IAssetHandle<T>> LoadAsync<T>(string address, CancellationToken ct = default);
UniTask<bool> ExistsAsync<T>(string address, CancellationToken ct = default);                  // registered? (does not load)
UniTask<IAssetHandle<T>> LoadIfExistsAsync<T>(string address, CancellationToken ct = default); // null when not registered, no error log
// ExistsAsync / LoadIfExistsAsync: only for assets whose absence is valid by design. Required assets use LoadAsync and fail loudly.
UniTask<IReadOnlyList<IAssetHandle<T>>> LoadAsync<T>(IReadOnlyList<string> addresses, CancellationToken ct = default);
UniTask<IReadOnlyList<T>> LoadByLabelAsync<T>(string label, CancellationToken ct = default);
UniTask<ParallelLoadResult> TryLoadAsync(ParallelLoadData data, CancellationToken ct = default); // failed requests are in the result, a cancellation throws
void Dispose();   // releases every handle acquired through the scope
```

### ILanguageService
**File:** `LighthouseExtends/Language/Runtime/Scripts/ILanguageService.cs`  
**Namespace:** `LighthouseExtends.Language`  
**DI registration:** `builder.Register<LanguageService>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
ReadOnlyReactiveProperty<string> CurrentLanguage { get; }
void RegisterChangeHandler(Func<string, CancellationToken, UniTask> handler);
UniTask SetLanguage(string languageCode, CancellationToken cancellationToken);
```

### IFontService
**File:** `LighthouseExtends/Font/Runtime/Scripts/IFontService.cs`  
**Namespace:** `LighthouseExtends.Font`  
**DI registration:** `builder.Register<FontService>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
ReadOnlyReactiveProperty<TMP_FontAsset> CurrentFont { get; }
TMP_FontAsset GetFont(string languageCode);
```

### ITextTableService
**File:** `LighthouseExtends/TextTable/Runtime/Scripts/ITextTableService.cs`  
**Namespace:** `LighthouseExtends.TextTable`  
**DI registration:** `builder.Register<TextTableService>(Lifetime.Singleton).AsImplementedInterfaces()`

```csharp
ReadOnlyReactiveProperty<string> CurrentLanguage { get; }
string GetText(ITextData textData);
```

A key without a text in the current language is returned as it is, with a warning in the log.

`TextData.CreateTextData(category, textKey, text, textParams)` exists only in the editor. `Lighthouse > TextTable > Generate TextTable raw from scripts` adds the text of a new key to `{category}.{language}.tsv` and rewrites the call to `new TextData("{category}{textKey}", textParams)`. A key that already has this text in a table keeps its table and its translations, and languages without a text get this one. A call stays as it is when its key only has other texts, or when the category, the textKey and the text are not one string literal each.

### IInputLayerController
**File:** `LighthouseExtends/InputLayer/Runtime/Scripts/IInputLayerController.cs`  
**Namespace:** `LighthouseExtends.InputLayer`  
**DI registration:** with `IInputBlocker`, so that the layers stop while the input is blocked, see [DI Registration Pattern](#di-registration-pattern-productlifetimescope). `builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces()` also works, but then the layers receive input during scene transitions too

```csharp
void PushLayer(IInputLayer layer, InputActionMap actionMap); // enables the map; the layer receives every enabled action, also of other maps
void PushLayer(IInputLayer layer, IEnumerable<InputAction> actions, int priority = 0); // enables only these actions; the layer receives no others
void PopLayer(); // pops the layer that was pushed last; disables its actions that no other layer uses
void PopLayer(IInputLayer target);
```

A layer is above all layers with a lower priority. With the same priority, the last one pushed is on top.

Events go from the top layer down and stop at the first layer that returns true or has `BlocksAllInput = true`. `canceled` also goes to the layers below that point that received the `started` or `performed` of the action and are still pushed. (The Input System sends no `canceled` after the `performed` of a Tap, SlowTap or MultiTap, and none for a PassThrough action. A layer that misses this `performed` receives the next `canceled` of the action, if there is one.) While the input is blocked, the layers receive only the `canceled` of presses that they received before: a button that is pressed meanwhile stays ignored until it is pressed again, and the value of a stick counts again with its first change after the block.

Layers only stop events. Code that reads a value itself (`action.ReadValue`, `Keyboard.current`) gets it anyway.

### IInputBlocker
**File:** `Lighthouse/Runtime/Scripts/Input/IInputBlocker.cs`  
**Namespace:** `Lighthouse.Input`  
**Implementation:** `LHInputBlocker` of UIComponent, which covers the screen. The scene system blocks the input during a transition, ScreenStack while a dialog opens or closes

```csharp
IDisposable Block<T>(bool isSystemLayer = false); // T is the owner; the input is blocked while at least one block is held
void UnBlock<T>(bool isSystemLayer = false);      // releases the newest block of T
bool IsBlocked { get; }                           // implement it too: the default is false, and then input layers and keys are not stopped
```

### LHButton, LHButtonHitChecker
**Files:** `LighthouseExtends/UIComponent/Runtime/Scripts/Button/`  
**Namespace:** `LighthouseExtends.UIComponent.Button`

`LHButton` extends `UnityEngine.UI.Button`. It ignores a second finger (needs `builder.RegisterExclusiveInput()`), and it ignores keys and gamepads while an `LHInputBlocker` or an `LHRaycastTargetObject`, like the one behind a dialog, covers the center and the corners of its visible part. For a button that is out of sight or has no raycast target, only what covers the whole screen counts.

```csharp
static bool LHButtonHitChecker.TryClick(LHButton button);   // like a tap on the center of its visible part or on its pivot: does nothing when the button is covered or not interactable
static bool LHButtonHitChecker.IsHittable(LHButton button); // only checks
```

---

## Scene Base Classes

### MainSceneBase\<TTransitionData\>
**File:** `Lighthouse/Runtime/Scripts/Scene/SceneBase/MainSceneBase.cs`  
**Namespace:** `Lighthouse.Scene.SceneBase`

| Override point | Description |
|---|---|
| `MainSceneId MainSceneId` | Returns this scene's ID (required) |
| `SaveSceneState(CancellationToken)` | Called before leaving this scene. Persist state or call server here. Also called before a reboot. There is no time limit, so set one for a server call. The transition cannot be redirected here, only in `TransitionDataBase.LoadSceneState`. |
| `OnEnter(ISceneTransitionContext, CancellationToken)` | Called when the scene is entered. The base method switches the GameObject on, so the scene is hidden before that call. Load what the scene needs on every entry before calling it (`context.TransitionData` has the data), and what it needs only once in `OnSetup` |
| `OnEnter(TTransitionData, ISceneTransitionContext, CancellationToken)` | Called by that base method. The scene is visible already |
| `OnLeave(ISceneTransitionContext, CancellationToken)` | Called when the scene is left, also before a reboot (`context.SceneTransitionDiff.NextMainSceneId` is null then) |
| `OnSceneTransitionFinished(SceneTransitionDiff)` | Called at the end of the transition. `ISceneManager.IsTransition` is still true, so a transition started here is refused. Wait until it is false |

### CanvasMainSceneBase\<TTransitionData\>
**File:** `Lighthouse/Runtime/Scripts/Scene/SceneBase/CanvasMainSceneBase.cs`  
Extends `MainSceneBase<TTransitionData>`. Use this for scenes with a Canvas.

| Additional override point | Description |
|---|---|
| `InAnimation(ISceneTransitionContext)` | Enter animation |
| `OutAnimation(ISceneTransitionContext)` | Exit animation |
| `ResetInAnimation(ISceneTransitionContext)` | Reset enter animation to initial state |

### ModuleSceneBase
**File:** `Lighthouse/Runtime/Scripts/Scene/SceneBase/ModuleSceneBase.cs`

| Override point | Description |
|---|---|
| `ModuleSceneId ModuleSceneId` | Returns this module's ID (required) |

- `OnEnter`, `InAnimation`, `OutAnimation` and `OnLeave` are called in every transition, also when the module stays on screen. In a `Cross` transition inside a `SceneGroup`, every loaded module gets all four, also one that only comes or goes. In every `Cross` transition `OnEnter` comes before `OnLeave`: what is switched on in `OnEnter` and off in `OnLeave` is off afterwards although the module is on screen, and a subscription that is kept in a field is replaced before it is disposed. Use `OnSetup` and `OnDestroy` for such pairs.
- `SceneTransitionDiff.ActivateSceneModuleIds` and `DeactivateSceneModuleIds` contain the modules that really come and go.
- A module that the next main scene does not use is unloaded, also inside a `SceneGroup`.

### CanvasModuleSceneBase
**File:** `Lighthouse/Runtime/Scripts/Scene/SceneBase/CanvasModuleSceneBase.cs`  
Extends `ModuleSceneBase`. Use this for module scenes with a Canvas.

### ScreenStackBase
**File:** `LighthouseExtends/ScreenStack/Runtime/Scripts/ScreenStackBase.cs`  
Base class for dialogs and overlays.

---

## Animation

**Files:** `LighthouseExtends/Animation/Runtime/Scripts/`  
**Namespace:** `LighthouseExtends.Animation`

| Class | Description |
|---|---|
| `LHTransitionAnimator` | Component with In and Out `AnimationClip`s and a start delay for each. Call it from the hooks of a scene (`ResetInAnimation`, `InAnimation`, `OutAnimation`) or of a dialog (`ResetInAnimation`, `PlayInAnimation`, `EndInAnimation`, `PlayOutAnimation`, `EndOutAnimation`) |
| `LHSceneTransitionAnimator`, `LHSceneTransitionAnimatorManager` | For several animated parts of one scene. The manager plays all of them. The settings `invokeResetInAnimation`, `invokeInAnimation` and `invokeOutAnimation` of an animator take it out of one of the calls |
| `LHAnimationClipPlayer`, `LHAnimationClipPlayerComponent` | Play, reset, stop or skip clips without In and Out |

- The clips of one list are played at the same time. Clips and delays run in real time, whatever `Time.timeScale` is.
- The last call counts. It ends an animation that is playing or waiting for its delay, and the `UniTask` of that animation completes without an exception.
- Without an assigned `Animator`, the one on the same GameObject is used.

---

## TransitionDataBase

**File:** `Lighthouse/Runtime/Scripts/Scene/TransitionDataBase.cs`

```csharp
abstract MainSceneId MainSceneId { get; }           // Target scene ID (required)
bool CanTransition { get; protected set; }           // default: true. false: TransitionScene returns without transitioning (no exception); BackScene skips it
bool CanBackTransition { get; protected set; }       // default: true. false: only BackScene skips it
virtual UniTask LoadSceneState(TransitionDirectionType, CancellationToken)
```

`LoadSceneState` is executed in `LoadNextSceneStatePhase` (after `SaveCurrentSceneStatePhase` completes). To redirect the transition to a different scene from inside `LoadSceneState`, throw `LHSceneInterceptException`.

`TransitionData` is always defined as a nested class inside the scene class:

```csharp
public class HomeScene : CanvasMainSceneBase<HomeScene.HomeTransitionData>
{
    public class HomeTransitionData : TransitionDataBase
    {
        public override MainSceneId MainSceneId => YourProductMainSceneId.Home;
    }
}
```

### TransitionType
**File:** `Lighthouse/Runtime/Scripts/Scene/TransitionType.cs`

| Value | Description |
|---|---|
| `Auto` | Automatically selected based on SceneGroup |
| `Exclusive` | Out animation → In animation swap |
| `Cross` | Crossfade |

A transition to the current `MainSceneId` is refused with `LHSceneTransitionRefusedException`. An interception redirect to it throws `InvalidOperationException`. `BackScene` never picks the current scene; when no valid target exists it does nothing and leaves the stack unchanged.

`backMainSceneId` trims the history below the new entry, so Back from it returns to that scene (A, B, C → D with `backMainSceneId: A` gives A, D). If it is the destination's own scene, the older entry of that scene and everything above it are replaced by the new entry. If it is not in the history, the request is refused with `LHSceneTransitionRefusedException`. Trimmed entries are reported to `ISceneHistoryObserver`.

---

## LHLogger

**File:** `Lighthouse/Runtime/Scripts/Logger/LHLogger.cs`  
**Namespace:** `Lighthouse`

Static logger that routes all internal Lighthouse logs through a replaceable `ILogger`. Products can suppress or redirect logs without modifying the framework.

```csharp
ILogger Logger { get; }                        // Current logger (default: Debug.unityLogger)
static event Action<LogType, string> OnLog;    // Fires on every log call; use for in-game consoles etc.

static void SetLogger(ILogger logger);         // Replace the logger (null resets to Debug.unityLogger)
static void Log(object message);
static void LogWarning(object message);
static void LogError(object message);
```

All Lighthouse internal `Debug.Log/LogWarning/LogError` calls go through `LHLogger`. The Unity Console tag is `"Lighthouse"`.

## LHSceneTransitionRefusedException

**File:** `Lighthouse/Runtime/Scripts/Scene/LHSceneTransitionRefusedException.cs`  
**Namespace:** `Lighthouse.Scene`

Thrown by `TransitionScene` / `BackScene` for a request that cannot start (see `ISceneManager`). Derives from `InvalidOperationException`. The scenes and the history are unchanged.

## LHSceneInterceptException

**File:** `Lighthouse/Runtime/Scripts/Scene/LHSceneInterceptException.cs`  
**Namespace:** `Lighthouse.Scene`

Throw inside `TransitionDataBase.LoadSceneState` to redirect the transition to a different scene. Only valid in `LoadNextSceneStatePhase` (`CanTransitionIntercept = true`). Throwing in any other phase is a developer error and is reported as `InvalidOperationException`. More than 10 redirects in a row are reported in the same way, because two scenes that redirect to each other would never end.

```csharp
public LHSceneInterceptException(TransitionDataBase redirectTo)
TransitionDataBase RedirectTo { get; }
```

**Usage example:**
```csharp
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    var isExpired = await CheckEventExpired(ct);
    if (isExpired)
    {
        throw new LHSceneInterceptException(new HomeTransitionData());
    }
}
```

---

## Code Generation Tools (Editor)

### SceneIdGenerator
**File:** `Lighthouse/Editor/Scripts/ScriptGenerator/SceneIdGenerator.cs`  
Runs automatically on `EditorBuildSettings.sceneListChanged`. Can also be triggered manually.

- **Menu:** `Lighthouse > Generate > Auto > Generate "MainSceneId" manually`
- **Menu:** `Lighthouse > Generate > Auto > Generate "ModuleSceneId" manually`
- **How it works:** Scans Build Settings scene paths for entries containing `MainScene` or `ModuleScene` and generates the corresponding SceneId class. A scene with both keywords anywhere in its path gets an id in both classes.
- **Ids:** the name is the name of the scene file. The number follows the order in Build Settings and can change, so save `Name`, not `Id`.
- **Before setup:** writes nothing and logs one warning until `Generated File Directory` is set in `GenerateSettings`.

### SceneScriptGenerator
**File:** `Lighthouse/Editor/Scripts/ScriptGenerator/SceneScriptGenerator.cs`  
**Menu:** `Lighthouse > Generate > Open Scene scripts generator`. The window asks before it overwrites files that exist with another content. A script that calls `GenerateFiles` overwrites them.

> **For AI agents generating scene scripts:**  
> You do not need to invoke `SceneScriptGenerator` directly.  
> Instead, read the template `.txt` files listed below, apply the placeholder substitutions from the table below, and write the output files directly to disk. Unity will detect the file changes and reimport automatically.  
> If the project defines custom templates, use the directory referenced by `GenerateSettings.SceneScriptTemplates` instead of the defaults.
>
> **Default template directories:**
> - `Lighthouse/Editor/Scripts/ScriptGenerator/DefaultTemplates/DefaultMainSceneTemplate/` — for MainScene (Scene.txt / LifetimeScope.txt / Presenter.txt / IPresenter.txt / View.txt / IView.txt)
> - `Lighthouse/Editor/Scripts/ScriptGenerator/DefaultTemplates/DefaultModuleSceneTemplate/` — for ModuleScene (same files)
>
> **Template file format:** Line 1 is the output filename pattern (`#OUTPUT {{SCENE_FILE_NAME}}.cs`). Line 2 onward is the file content.  
> **Output path:** `GenerateSettings.SceneScriptOutputDirectory/{MainScene|ModuleScene}/{SceneName}/`  
> **New `*LifetimeScope.cs` files:** VContainer replaces the content with an empty class when Unity imports such a file for the first time. Check the file after the import and write it again. This is true for every new script with such a name, not only for generated ones.

**Template placeholders:**

| Placeholder | Resolved value |
|---|---|
| `{{NAMESPACE}}` | `{ProductNameSpace}.View.Scene.{SceneType}.{SceneName}` |
| `{{SCENE_NAME}}` | Scene name as given (e.g. `Home`) |
| `{{SCENE_NAME_CAMEL}}` | camelCase scene name (e.g. `home`) |
| `{{SCENE_FILE_NAME}}` | `HomeScene` for MainScene, `HomeModuleScene` for ModuleScene |
| `{{SCENE_FILE_NAME_CAMEL}}` | `homeScene` / `homeModuleScene` |
| `{{BASE_CLASS}}` | Base class name; if generic: `CanvasMainSceneBase<HomeScene.HomeTransitionData>` |
| `{{BASE_CLASS_NAMESPACE}}` | Namespace of the base class |
| `{{SCENE_ID_TYPE}}` | `MainSceneId` or `ModuleSceneId` |
| `{{SCENE_ID_CLASS}}` | Generated SceneId class name (e.g. `SampleProductMainSceneId`) |
| `{{GENERATED_SCENE_ID_NAMESPACE}}` | Namespace of the generated SceneId class |

### ScreenStackEntityFactoryGenerator
**File:** `LighthouseExtends/ScreenStack/Editor/Scripts/ScriptGenerator/ScreenStackEntityFactoryGenerator.cs`
Runs after every script reload when `ScreenStackGenerateSettings` has an output folder. Writes `{ClassName}.g.cs` with one switch arm per `IScreenStackData` implementation that has a matching `IScreenStackSetup<TData>` class.

- **Menu:** `Lighthouse > Generate > Auto > Generate "ScreenStackEntityFactory" manually`
- **Menu:** `Lighthouse > Generate > Auto > Reset "ScreenStackEntityFactory" to empty`
- **Deleted / renamed / moved types:** if the generated file fails to compile, the generator rewrites it as an empty factory (same class and constructor) and regenerates it after the next successful compile. No manual step is needed in the Editor; use the Reset menu if the project was opened already broken.
- **Type names:** written as `global::` fully qualified names (no generated usings), so nested types and same-named types in different namespaces compile. Generic types and types nested in non-public types are skipped with a warning. The template has no `{{EXTRA_USINGS}}` placeholder; a template that still contains it is rejected with an error.
- **Loop guard:** the hash of content that failed to compile is kept in `SessionState`. If regeneration produces the same content, it is not written and an error is logged. The Generate and Reset menus clear the guard.

### GenerateSettings
**File:** `Lighthouse/Editor/Scripts/ScriptableObject/GenerateSettings.cs`  
**Creation menu:** `Lighthouse > Settings > GenerateSettings`  
**Asset path:** `Assets/Settings/Lighthouse/GenerateSettings.asset`

| Property | Description |
|---|---|
| `ProductNameSpace` | Root namespace for all generated classes |
| `GeneratedFileDirectory` | SceneId output folder (returns path relative to `Assets/`) |
| `SceneScriptOutputDirectory` | Scene script output folder (returns full path including `Assets/`) |
| `MainSceneIdPrefix` / `ModuleSceneIdPrefix` | Prefix for the generated SceneId class name |
| `GeneratedMainSceneIdClassName` | `{prefix}MainSceneId` |
| `GeneratedModuleSceneIdClassName` | `{prefix}ModuleSceneId` |
| `GeneratedSceneIdNamespace` | `{ProductNameSpace}.LighthouseGenerated` |
| `SceneScriptTemplates` | `SceneScriptTemplate[]` — list of available templates |

---

## Editor Settings Assets

| Asset | Location | How to create |
|---|---|---|
| `GenerateSettings.asset` | `Assets/Settings/Lighthouse/` | `Lighthouse > Settings > GenerateSettings` |
| `SceneEditSettings.asset` | `Assets/Settings/Lighthouse/` | `Lighthouse > Settings > SceneEditSettings` or auto-created on editor startup |
| `ScreenStackGenerateSettings.asset` | `Assets/Settings/Lighthouse/` | `Lighthouse > Settings > ScreenStackGenerateSettings` |
| `TextTableEditorSettings.asset` | `Assets/Settings/Lighthouse/` | Auto-created when the TextTable editor window is opened |
| `PlayModeStartSceneSettings.asset` | `Assets/Settings/Lighthouse/` | `Lighthouse > Settings > PlayModeStartSceneSettings` or auto-created when the editor loads scripts (except in batch mode and while building a player) |

A file at one of these locations that Unity cannot read, for example with merge conflict markers in it, is not replaced with default settings. An error in the Console names it. Repair the file, or delete it to get the default settings.

### PlayModeStartSceneSettings
**File:** `Lighthouse/Editor/Scripts/ScriptableObject/PlayModeStartSceneSettings.cs` (`Lighthouse.Editor.ScriptableObject`)  
Fixes the scene the Editor enters Play Mode from. Applied by the internal `PlayModeStartSceneProcessor`; ignored during Test Framework runs.

| Field | Description |
|---|---|
| `enablePlayModeStartScene` | Default off. When off, Play Mode starts from the open scene as usual, and a start scene that the project or another tool set with `EditorSceneManager.playModeStartScene` is left as it is |
| `startScene` | The scene Play Mode starts from. Enabled with no start scene logs an error and Play Mode starts from the open scene |
| `excludedScenes` | Scenes played on their own (benchmarks, sandboxes). While one of them is the active scene, Play Mode starts from it |

### PlayModeCompileGuard
**File:** `Lighthouse/Editor/Scripts/PostProcess/PlayModeStart/PlayModeCompileGuard.cs` (internal, no settings)  
While domain reload on entering Play Mode is disabled, cancels entering Play Mode when scripts are compiling or start compiling during the entry, and logs an error. Wait for the compilation to finish, then enter Play Mode again. Does nothing with domain reload enabled.

---

## DI Registration Pattern (ProductLifetimeScope)

Standard registration set for a project using Lighthouse. The complete class is in [step 4 of the setup guide](../en/setup/step4.md#4-3-create-the-scripts).

```csharp
// Lighthouse core (all required)
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// Required, written by the product
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces(); // ISceneGroupProvider
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();      // IApplicationLaunchProcess

// Required: ICanvasSceneObject (UI camera) and IInputBlocker. UIComponent has implementations for both, used as Prefabs.
// Add UICameraFallback to the UI camera. Without it, nothing is rendered between two scenes when one of them has a camera of its own.
// With it, another Base camera that has to stay in front of the UI needs a higher depth than the UI camera
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces(); // LHCanvasSceneObject
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();      // LHInputBlocker

// LighthouseExtends (include only what the project uses)
builder.RegisterExclusiveInput(); // the only way to register ExclusiveInputService (internal type); created at scope build so LHButton's guard is active
builder.Register<AssetManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ScreenStackModuleProxy>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked); // inputActions.asset is the InputActionAsset
}, Lifetime.Singleton);
builder.RegisterInstance(supportedLanguageSettings); // ScriptableObject
builder.Register<SupportedLanguageService>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LanguageService>(Lifetime.Singleton).AsImplementedInterfaces();
builder.RegisterInstance(languageFontSettings); // ScriptableObject
builder.Register<FontService>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<TextTableLoader>(Lifetime.Singleton).AsImplementedInterfaces(); // ITextTableLoader, written by the product
builder.Register<TextTableService>(Lifetime.Singleton).AsImplementedInterfaces();

// These two add their change handlers to ILanguageService when they are created, so create them before the first SetLanguage
builder.RegisterBuildCallback(container => container.Resolve<IFontService>());
builder.RegisterBuildCallback(container => container.Resolve<ITextTableService>());
```

The entry point of this scope calls `SetEnqueueParentLifetimeScope` of `IMainSceneManager` and `IModuleSceneManager`, then `ILanguageService.SetLanguage`, then `IApplicationLauncher.Launch`.

With a `Managed Stripping Level` above `Minimal`, a player can lack constructors that only the container calls. The packages protect theirs with `[Inject]` or `[Preserve]`. Keep the assembly of the product and VContainer with `Assets/link.xml`: `<linker><assembly fullname="YourProduct.Runtime" preserve="all"/><assembly fullname="VContainer" preserve="all"/></linker>`.

---

## Naming Conventions

| Target | Convention | Example |
|---|---|---|
| MainScene Unity scene file path | Must contain `MainScene` in the path | `Scene/MainScene/Home/Home.unity` |
| ModuleScene Unity scene file path | Must contain `ModuleScene` in the path | `Scene/ModuleScene/Background/Background.unity` |
| MainScene script name | `{SceneName}Scene` | `HomeScene.cs` |
| ModuleScene script name | `{SceneName}ModuleScene` | `BackgroundModuleScene.cs` |
| LifetimeScope script name | `{SceneName}LifetimeScope` | `HomeLifetimeScope.cs` |
| TransitionData class name | `{SceneName}TransitionData` (nested inside the scene class) | `HomeScene.HomeTransitionData` |
| Generated SceneId class name | `{Prefix}MainSceneId` / `{Prefix}ModuleSceneId` | `SampleProductMainSceneId` |
| Generated SceneId namespace | `{ProductNameSpace}.LighthouseGenerated` | `SampleProduct.LighthouseGenerated` |

---

## Related Documentation

- Setup guide: [`Docs/en/setup.md`](../en/setup.md)
- Feature guide: [`Docs/en/readme.md`](../en/readme.md)
- Both exist in Japanese (`Docs/ja`), Korean (`Docs/ko`) and Chinese (`Docs/zh`) as well
