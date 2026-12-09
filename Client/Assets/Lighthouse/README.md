# Lighthouse

A Unity scene management framework providing a structured scene transition pipeline, camera stack management, and back navigation — built on [VContainer](https://github.com/hadashiA/VContainer) and [UniTask](https://github.com/Cysharp/UniTask).

**Version:** 1.0.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| UniTask | >= 2.5.10 |
| VContainer | >= 1.17.0 |
| Universal RP | >= 17.0.0 |

---

## Quick Start

### 1. Define a Scene ID and Transition Data

```csharp
public static class SceneIds
{
    public static readonly MainSceneId Home = new MainSceneId(1, "HomeScene");
}

public class HomeTransitionData : TransitionDataBase
{
    public override MainSceneId MainSceneId => SceneIds.Home;
}
```

### 2. Implement a Scene

```csharp
public class HomeScene : CanvasMainSceneBase<HomeTransitionData>
{
    protected override UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        return UniTask.CompletedTask;
    }
}
```

### 3. Transition

```csharp
await sceneManager.TransitionScene(new HomeTransitionData());
await sceneManager.BackScene();
```

---

## Runtime: Launcher Scene Operations

`Lighthouse.Scene.ILauncherSceneController` operates the bootstrap Launcher scene outside MainScene / ModuleScene groups. It does not select the entry scene or own the reboot sequence, scene history, or game cleanup.

Create a `LauncherSceneSettings` asset using **Create > Lighthouse > Launcher Scene Settings**, set `launcherSceneName` to your bootstrap scene's name, and assign it to a serialized `LauncherSceneSettings` field in your Product lifetime scope. There is no default scene name. This runtime asset is independent of the Editor Play Mode start-scene settings below. Register the assigned asset and controller in that scope:

```csharp
builder.RegisterInstance(launcherSceneSettings);
builder.Register<LauncherSceneController>(Lifetime.Singleton).As<ILauncherSceneController>();
```

Inject `ILauncherSceneController` into your launcher / reboot flow. After awaiting the entry MainScene transition, await `UnloadLauncherSceneAsync()`. During reboot, perform your cleanup and await `ISceneManager.PreReboot()` **before** awaiting `ReloadLauncherSceneAsync()`, then transition to your entry MainScene and unload Launcher again. Reload uses Unity's Single load mode; it does not find, destroy, or recreate DontDestroyOnLoad Root / Product objects, rerun Product initialization, or execute a launch process.

Both methods take no arguments and must be called sequentially on Unity's main thread, without concurrent scene transitions. Completion means the Unity operation has finished. Unloading an absent / unloaded Launcher succeeds without an operation; reloading always attempts to load it. Null settings throw `ArgumentNullException` at construction. A null, empty, or whitespace-only scene name throws `InvalidOperationException` before scene lookup. Unity exceptions propagate, and a null operation throws `InvalidOperationException` instead of reporting success. There is no retry, recursive reboot, cancellation token, or support for identifying multiple loaded scenes with the same name.

---

## Editor: Play Mode Start Scene

Entering Play Mode from an arbitrary open scene builds that scene's scopes before the product starts. `PlayModeStartSceneSettings` (`Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset`, menu `Lighthouse/Settings/PlayModeStartSceneSettings`) makes the Editor always enter Play Mode from `startScene` instead. It is disabled by default. While one of `excludedScenes` is the active scene, Play Mode starts from that scene as usual. During a Unity Test Framework run the start scene is never redirected.

---

## Documentation

Full feature reference, setup guide, and architecture overview:  
[https://github.com/lisearcheleeds/Lighthouse](https://github.com/lisearcheleeds/Lighthouse)

| Language | Link |
|---|---|
| English | [Docs/en](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/readme.md) |
| 日本語 | [Docs/ja](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/ja/readme.md) |
| 한국어 | [Docs/ko](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/ko/readme.md) |
| 中文 | [Docs/zh](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/zh/readme.md) |

---

## License

[MIT License](https://github.com/lisearcheleeds/Lighthouse/blob/master/LICENSE)
