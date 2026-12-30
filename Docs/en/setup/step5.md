# Step 5: Launcher Scene and Launch Process

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Connect the scenes and start the app](./step8.md)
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
- `Launch()` can be called only once. When it has failed, for example because the network is down, the app stays on the empty Launcher scene. Start again with `Reboot()`.
- `Reboot()` does not recreate the Root / Product LifetimeScopes (they remain under `DontDestroyOnLoad`).

You implement `IApplicationLaunchProcess` in [step 8](./step8.md), because it names the first scene of your product.

> Do not inject `IApplicationLauncher` into your `IApplicationLaunchProcess` implementation. It creates a circular dependency.

### 5-3. Rebooting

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

All rules are in [Launch and Reboot](../readme.md#launch-and-reboot).

### 5-4. Full Startup Flow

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
