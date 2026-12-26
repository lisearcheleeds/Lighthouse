# Lighthouse

A Unity scene management framework providing a structured scene transition pipeline, camera stack management, and back navigation — built on [VContainer](https://github.com/hadashiA/VContainer) and [UniTask](https://github.com/Cysharp/UniTask).

**Version:** 1.1.0 · **Unity:** 6000.0+

---

## Dependencies

| Package | Version |
|---|---|
| UniTask | >= 2.5.10 |
| VContainer | >= 1.17.0 |
| Universal RP | >= 17.0.0 |
| Unity UI | >= 2.0.0 |
| Test Framework (editor only) | >= 1.4.5 |

---

## Quick Start

The [setup guide](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup.md) leads from a new project to a running app. These are the central parts.

### 1. Register with VContainer

Register these in the scope that is the parent of your scenes. All of them are required.

```csharp
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// Your implementations of ISceneGroupProvider and IApplicationLaunchProcess
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

// ICanvasSceneObject and IInputBlocker: Prefabs with LHCanvasSceneObject and LHInputBlocker of the UIComponent package, or your own
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
```

### 2. Implement a Scene

Every main scene has a `MainSceneId` and a class for the data that opens it. The ids are generated from the scenes in Build Settings into classes such as `YourProductMainSceneId`.

```csharp
public class HomeScene : CanvasMainSceneBase<HomeScene.HomeTransitionData>
{
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    public class HomeTransitionData : TransitionDataBase
    {
        public override MainSceneId MainSceneId => YourProductMainSceneId.Home;
    }

    protected override UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        return UniTask.CompletedTask;
    }
}
```

### 3. Transition

```csharp
await sceneManager.TransitionScene(new HomeScene.HomeTransitionData());
await sceneManager.BackScene();
```

---

## Runtime: Launch and Reboot

`IApplicationLauncher` runs the launch and reboot sequence. The product implements `IApplicationLaunchProcess` and fills in its hooks. The Launcher scene is the scene at build index 0.

```csharp
await applicationLauncher.Launch(cancellation); // from your entry point
await applicationLauncher.Reboot();             // e.g. after a scene transition exception
```

See the [setup guide (step 5)](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup/step5.md) for the full sequence and rules.

---

## Editor: Play Mode Start Scene

Entering Play Mode from an arbitrary open scene builds that scene's scopes before the product starts. `PlayModeStartSceneSettings` (`Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset`, menu `Lighthouse/Settings/PlayModeStartSceneSettings`) makes the Editor always enter Play Mode from `startScene` instead. It is disabled by default. While one of `excludedScenes` is the active scene, Play Mode starts from that scene as usual. During a Unity Test Framework run the start scene is never redirected.

When Enter Play Mode Options are enabled with domain reload disabled, `PlayModeCompileGuard` cancels entering Play Mode while scripts need compiling or are compiling (for example right after switching branches), and logs an error. A compile and domain reload that cut into the entry would otherwise run the first scene before its injection. Wait for the compilation to finish, then enter Play Mode again. With domain reload enabled the guard does nothing.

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
