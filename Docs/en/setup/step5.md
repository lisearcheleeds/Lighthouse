# Step 5: Launcher Scene and Launch Process

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Scene LifetimeScope and base class implementation](./step8.md)
- [Step 9: Dialogs (ScreenStack)](./step9.md)

---

### 5-1. Create the Launcher Scene

The Launcher scene is the **entry point scene** for the application.  
It is loaded first when Unity starts and serves as the origin from which VContainer creates the `RootLifetimeScope`.  
Keep the scene itself as empty as possible — do not put game logic in it.

Create a scene from the **Empty** template (**File > New Scene**) and save it as `Assets/YourProduct/Runtime/Scene/Launcher.unity`.

Lighthouse **treats the scene at index 0 in Build Settings as the Launcher scene** (see [step 6](./step6.md)). No scene name needs to be configured.

### 5-2. Launch and Reboot Flow

The launch and reboot sequence is owned by Lighthouse's `IApplicationLauncher` (implemented by `ApplicationLauncher`).  
The product implements `IApplicationLaunchProcess` and only writes what to do at each step.

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  * first time only     ├── Wait for any running scene transition to complete
  ├── OnLaunch()                             ├── SaveSceneState() of the scene on screen
  ├── Transition to the first scene          ├── OnPreReboot()
  │     (GetEntryTransitionData)             ├── OnLeave() and OnUnload() of the scenes
  └── Unload the Launcher scene              ├── Load the Launcher scene with Single
                                             ├── OnFirstLaunch()  * only if it has never succeeded
                                             ├── OnLaunch()
                                             ├── Transition to the first scene
                                             └── Unload the Launcher scene
```

- `Launch()` / `Reboot()` complete only **after** the transition to the first scene and the unloading of the Launcher scene have finished.
- Exceptions from `IApplicationLaunchProcess` and from the first transition propagate to the caller as they are. There is no automatic retry.
- `Reboot()` does not recreate the Root / Product LifetimeScopes (they remain under `DontDestroyOnLoad`).

`IApplicationLaunchProcess` has these methods:

```csharp
public interface IApplicationLaunchProcess
{
    UniTask OnFirstLaunch(CancellationToken cancellationToken);  // work needed only once while the app is running
    UniTask OnLaunch(CancellationToken cancellationToken);       // work done on every launch and reboot
    UniTask OnPreReboot(CancellationToken cancellationToken);    // product-side cleanup before rebooting
    TransitionDataBase GetEntryTransitionData();                 // the first scene to transition to
}
```

You implement it in [step 8](./step8.md), because it names the first scene of your product.

> Do not inject `IApplicationLauncher` into your `IApplicationLaunchProcess` implementation. It creates a circular dependency.

### 5-3. When the First Launch Fails

When `OnFirstLaunch`, `OnLaunch` or the first transition throws (for example because the network is down), `Launch()` throws the exception and the app stays on the empty Launcher scene. `Launch()` can be called only once. After it has failed, start again with `Reboot()`.

If your launch can fail, make this change after [step 8](./step8.md): replace `await applicationLauncher.Launch(cancellation);` in `ProductEntryPoint` with `await LaunchWithRetry(cancellation);`, and add this method. It needs `using System;` and `using UnityEngine;`, and `launchErrorView` stands for a class that you write yourself.

```csharp
async UniTask LaunchWithRetry(CancellationToken cancellation)
{
    var isFirst = true;
    while (true)
    {
        try
        {
            await (isFirst ? applicationLauncher.Launch(cancellation) : applicationLauncher.Reboot(cancellation));
            return;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Debug.LogException(e);
        }

        isFirst = false;

        // Your own screen with a retry button. Keep it outside of the Launcher scene, because Reboot loads that scene again.
        await launchErrorView.WaitForRetryClick(cancellation);
    }
}
```

### 5-4. Rebooting

Call `IApplicationLauncher.Reboot()` in situations such as returning to the title or after an exception occurs during a transition.

```csharp
try
{
    await sceneManager.TransitionScene(new HomeScene.HomeTransitionData());
}
catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))
{
    // After an exception during a transition, scene and data consistency is not guaranteed, so reboot
    await applicationLauncher.Reboot();
}
```

- When the app (or Play Mode in the Editor) ends during a transition, the transition throws `OperationCanceledException`. This is not a failure, so leave it out of the reboot as in the example above.
- A request that cannot start, for example during another transition or a reboot, is refused with an `LHSceneTransitionRefusedException` (see [the list](../readme.md#refused-requests)). Nothing has changed then, so leave it out too.
- If called during a scene transition, it waits for the transition to finish before rebooting. For this reason, **do not await** `Reboot()` from inside scene transition processing such as `OnEnter` (it would wait forever because the transition never finishes). When calling it from there, use `Reboot().Forget()`.
- Calling `Reboot()` again while a reboot is in progress waits for the running reboot to complete. Two reboots never run at the same time.
- From the call of `Reboot()` until the Launcher scene is loaded, the input is blocked and new transitions are refused.
- Write the cleanup of a scene in `OnLeave` and `OnUnload`. They are also called before a reboot, as in a transition. Disconnect from the server in `OnPreReboot`, which is called after the scene has been saved.
- When a scene throws while it is saved or left, the exception is logged and the reboot goes on. It waits at most 5 seconds in total for `OnLeave` and `OnUnload`.
- A `CancellationToken` passed to `Reboot()` works until `OnPreReboot` has ended. After that it is ignored, so even the `destroyCancellationToken` of a scene does not stop the reboot halfway.
- Calling `Reboot()` while `Launch()` is running throws `InvalidOperationException`. Once `Launch()` has ended with an exception, `Reboot()` can be called.
- Calling `Launch()` twice throws `InvalidOperationException`.
- There is no need to call `ISceneManager.PreReboot()` directly. Calling it during a scene transition throws `InvalidOperationException`.

### 5-5. Full Startup Flow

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

The 1.0.x setup guide had the product implement `ILauncher` / `Launcher` and call Unity's `SceneManager` directly. Since 1.1.0, Lighthouse does this. Replace it as follows.

1. Delete the product's `ILauncher` / `Launcher` and move its logic into an `IApplicationLaunchProcess` implementation.
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - The destination of `TransitionNextScene()` → `GetEntryTransitionData()`
   - Cleanup done in `Reboot()` before `PreReboot()` → `OnPreReboot()`
2. Register `ApplicationLauncher` in `ProductLifetimeScope`.
3. Switch `ProductEntryPoint` and the code that called reboot over to `IApplicationLauncher`.
4. Make sure the Launcher scene is at index 0 in Build Settings.
