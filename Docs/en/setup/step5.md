# Step 5: Launcher Scene and Launcher Implementation

## Setup Guide — Table of Contents

- [Step 1: Generate Settings Assets](./step1.md)
- [Step 2: ScreenStack Setup](./step2.md)
- [Step 3: TextTable Setup](./step3.md)
- [Step 4: VContainer LifetimeScope Implementation](./step4.md)
- [Step 5: Launcher Scene and Launcher Implementation](./step5.md)
- [Step 6: Create Scene Files and Register to Build Settings](./step6.md)
- [Step 7: Generate Scene Scripts](./step7.md)
- [Step 8: Scene LifetimeScope and Base Class Implementation](./step8.md)

---

### Role of the Launcher Scene

The Launcher scene is the **entry point scene** for the application.  
It is loaded first when Unity starts and serves as the origin from which VContainer creates the `RootLifetimeScope`.  
Keep the scene itself as empty as possible — do not put game logic in it.

Lighthouse **treats the scene at index 0 in Build Settings as the Launcher scene** (see [Step 6](./step6.md)). No scene name needs to be configured.

```
Build Settings:
  0: Launcher      ← loaded first on startup
  1: (game scenes)
```

### Launch and Reboot Flow

The launch and reboot sequence is owned by Lighthouse's `IApplicationLauncher` (implemented by `ApplicationLauncher`).  
The product implements `IApplicationLaunchProcess` and only writes what to do at each step.

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  * first time only     ├── Wait for any running scene transition to complete
  ├── OnLaunch()                             ├── OnPreReboot()
  ├── Transition to the first scene          ├── ISceneManager.PreReboot()
  │     (GetEntryTransitionData)             ├── Load the Launcher scene with Single
  └── Unload the Launcher scene              ├── OnFirstLaunch()  * only if it has never succeeded
                                             ├── OnLaunch()
                                             ├── Transition to the first scene
                                             └── Unload the Launcher scene
```

- `Launch()` / `Reboot()` complete only **after** the transition to the first scene and the unloading of the Launcher scene have finished.
- Exceptions from each step propagate to the caller as they are. There is no automatic retry.
- `Reboot()` does not recreate the Root / Product LifetimeScopes (they remain under `DontDestroyOnLoad`).

### Implementing IApplicationLaunchProcess

```csharp
public interface IApplicationLaunchProcess
{
    UniTask OnFirstLaunch(CancellationToken cancellationToken);  // work needed only once while the app is running
    UniTask OnLaunch(CancellationToken cancellationToken);       // work done on every launch and reboot
    UniTask OnPreReboot(CancellationToken cancellationToken);    // product-side cleanup before rebooting
    TransitionDataBase GetEntryTransitionData();                 // the first scene to transition to
}
```

Implementation example:

```csharp
public sealed class LaunchProcess : IApplicationLaunchProcess
{
    UniTask IApplicationLaunchProcess.OnFirstLaunch(CancellationToken cancellationToken)
    {
        // one-time initialization (cache building, etc.)
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
    {
        // per-launch initialization (master data loading, etc.)
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
    {
        // cleanup before rebooting (disconnecting from the server, discarding game state, etc.)
        return UniTask.CompletedTask;
    }

    TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
    {
        return new SplashTransitionData();
    }
}
```

> Do not inject `IApplicationLauncher` into your `IApplicationLaunchProcess` implementation. It creates a circular dependency.

### DI Registration and Launch

Register `ApplicationLauncher` and the product's `IApplicationLaunchProcess` implementation in `ProductLifetimeScope` (see [Step 4](./step4.md)).

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

Call `Launch()` from `ProductEntryPoint`.

```csharp
await applicationLauncher.Launch(cancellation);
```

### Rebooting

Call `IApplicationLauncher.Reboot()` in situations such as returning to the title or after an exception occurs during a transition.

```csharp
try
{
    await sceneManager.TransitionScene(new HomeTransitionData());
}
catch (Exception e) when (e is not OperationCanceledException)
{
    // After an exception during a transition, scene and data consistency is not guaranteed, so reboot
    await applicationLauncher.Reboot();
}
```

- When the app (or Play Mode in the Editor) ends during a transition, the transition throws `OperationCanceledException`. This is not a failure, so leave it out of the reboot as in the example above.
- If called during a scene transition, it waits for the transition to finish before rebooting. For this reason, **do not await** `Reboot()` from inside scene transition processing such as `OnEnter` (it would wait forever because the transition never finishes). When calling it from there, use `Reboot().Forget()`.
- Calling `Reboot()` again while a reboot is in progress waits for the running reboot to complete. Two reboots never run at the same time.
- Calling `Reboot()` while `Launch()` is running throws `InvalidOperationException`. Once `Launch()` has ended with an exception, `Reboot()` can be called.
- Calling `Launch()` twice throws `InvalidOperationException`.
- There is no need to call `ISceneManager.PreReboot()` directly. Calling it during a scene transition throws `InvalidOperationException`.

### Full Startup Flow

```
Unity starts
  └── Load Launcher scene (index 0)
        └── VContainerSettings auto-instantiates RootLifetimeScope Prefab
              └── RootEntryPoint.Start()
                    └── Instantiate ProductLifetimeScope Prefab as child scope
                          └── ProductEntryPoint.StartAsync()
                                ├── Register parent scope with scene managers
                                ├── Language initialization
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── Transition to first scene → Unload Launcher scene
```

### Migrating from 1.0.x

The 1.0.x setup guide had the product implement `ILauncher` / `Launcher` and call Unity's `SceneManager` directly. In 1.1.0, replace it as follows.

1. Delete the product's `ILauncher` / `Launcher` and move its logic into an `IApplicationLaunchProcess` implementation.
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - The destination of `TransitionNextScene()` → `GetEntryTransitionData()`
   - Cleanup done in `Reboot()` before `PreReboot()` → `OnPreReboot()`
2. Register `ApplicationLauncher` in `ProductLifetimeScope`.
3. Switch `ProductEntryPoint` and the code that called reboot over to `IApplicationLauncher`.
4. Make sure the Launcher scene is at index 0 in Build Settings.
