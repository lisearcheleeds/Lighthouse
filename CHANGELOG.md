# Changelog

All packages of Lighthouse have the same version. The versions before 1.2.0 are described in the [releases](https://github.com/lisearcheleeds/Lighthouse/releases).

## 1.2.0

Most of this version is about what happens when something goes wrong: a scene that fails to load, a dialog that cancels itself, a transition that is interrupted, a file that cannot be read.

Projects with 1.1.0 can update without changes to their registration code. No public method of the runtime was removed. Only the constructors of `SceneManager` and `ApplicationLauncher` have other parameters, which the container fills in. New members of interfaces have default implementations, so your own implementations still compile. Read the next section before you update.

### Behaviour That Changes

**Transitions**

- `TransitionScene` and `BackScene` throw an `OperationCanceledException` when the transition is canceled. They returned normally before. If you reboot on every exception, leave this one out. (#30)
- The `CancellationToken` of the scene hooks is canceled when the app or the scope of `SceneManager` ends, and when another part of the transition fails. It was never canceled before. (#30, #39)
- Requests that cannot start (during a transition or a reboot, to the scene on screen, with a `backMainSceneId` that is not in the history) throw the new `LHSceneTransitionRefusedException`. It derives from `InvalidOperationException`, so an existing `catch` still gets it. (#39)
- `OnLoad` is called in the frame in which Unity activates a scene. Other scenes of the group may still be loading. No camera of the group is on in the meantime, so the screen can stand still for longer than before. The [feature reference](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/readme.md#scenecameramanager) describes how to show a loading screen in this time. (#43)
- Mistakes in the setup, for example a scene that is not in the build or a group that is missing, throw an `InvalidOperationException` that says what to do. Some of them only logged an error. (#33)

**Reboot** (#39)

- The order is `SaveSceneState`, `OnPreReboot`, `OnLeave` and `OnUnload`, Launcher scene, `OnLaunch`. Until 1.1.0, `SaveSceneState` came after `OnPreReboot`, and `OnLeave` and `OnUnload` were not called. In a reboot, `context.SceneTransitionDiff.NextMainSceneId` is `null` in these two.
- What a scene throws is logged, and the reboot goes on. It waits until `OnLeave` and `OnUnload` have ended, like a transition.
- A scene whose `OnEnter` has not completed is not saved.
- An `ISceneTransitionContextFactory` of your own is also called in a reboot. There is no next scene then: `transitionData.MainSceneId`, `nextHistoryEntryId` and `sceneTransitionDiff.NextMainSceneId` are `null`. When the factory throws, the reboot fails.
- The `CancellationToken` of `Reboot()` counts until `OnPreReboot` has ended. After that it is ignored.
- Transitions and buttons are blocked from the call of `Reboot()` on. A dialog that waits for the user in `OnPreReboot` needs `IsSystem`.

**Dialogs**

- A back transition closes the dialogs of the scene that is left. (#38)
- `Open()` opens the data that was enqueued first. It was the last one. `Close()` leaves the queue alone. (#37)
- A wrong call, a dialog that cannot be created (for example a missing asset) and a cancellation throw, and the open dialogs stay. After the first two, all dialogs were removed before. Any other exception in a method of a dialog still removes all of them. The calls that wait behind the failed one run in every case. (#37)
- A dialog that cancels itself while a back transition restores it is left out, and the transition goes on. Its last phases were skipped before.
- `OnLeave` is called once for every `OnEnter`. (#37)
- In subclasses of `ScreenStackManager`, `ScreenStackDataList` holds only the open dialogs, and not the ones that wait in the queue. (#37)
- The input is free again one frame after the last command, when the blocker behind the dialog works. (#42)
- When all dialogs are closed, the visible ones go out together. (#38)

**Input**

- `LHButton` ignores the submit of a key or a gamepad while the `LHInputBlocker` is in front of it. (#42)
- A layer below a blocking layer receives the `canceled` of a press that it has received. (#32)
- `LHInputBlocker` releases every block once, also when both `Dispose` and `UnBlock` are called for it. (#33)

**Assets and animations**

- `TryLoadAsync` throws an `OperationCanceledException` when its token is canceled. (#41)
- The start delay of `LHTransitionAnimator` runs in real time, like the clips, also while the game is paused. (#40)
- `ResetAnimation` of `LHAnimationClipPlayer` ends a running `PlayAnimationAsync`. The clip went on before. (#40)
- The three **Invoke** check boxes of `LHSceneTransitionAnimator` have an effect now. (#40)

**Texts**

- `TextData.CreateTextData` returns the key that the generator writes (category + textKey). (#35)
- The TextTable window does not write empty texts. Clearing a text removes its line. (#35)
- `ComponentRow`, an editor class of this window, was removed. (#35)

**Editor**

- The object that `SceneEditSettings` adds to an open scene does not exist in Play Mode any more. (#34)
- `LHRaycastTargetObject` never draws anything. (#34)
- The generated factory of the dialogs changes once: its constructor has `[Inject]`, and the order of the dialogs can be another one. (#43, #45)
- `LighthouseEditor.GetOrCreateSettings` returns `null` for a settings file that cannot be read. (#43)
- Scene ids are generated only when **Generated File Directory Asset** of `GenerateSettings` is set, and a warning says so. Without it they were written to `Assets`. (#33)
- Public members of the editor code that nothing used any more were removed: `InitializeDefaults` with parameters and `DefaultDialogTemplateDir` of the settings, `MissingKeysWindow.Show` with a list, `TextTableTsvRepository.LoadAllTsvData`. (#47)

### New

- `IInputBlocker.IsBlocked`, and a constructor of `InputLayerController` that stops the layers while the input is blocked. If you have your own `IInputBlocker`, implement `IsBlocked` before you use it. (#42)
- `IInputLayerController.PushLayer` with a priority. A dialog that opens during a transition can stay above the layer of the next scene, which is pushed later. (#42)
- The TextTable window keeps unsaved edits when scripts are reloaded and in Play Mode, asks to save them when it is closed, and asks before it overwrites the change of somebody else. (#35)
- **Check Missing** looks at every language. (#35)
- The script generators ask before they overwrite files. (#43)

### Fixed

**Lighthouse**

- The packages install into an empty project. R3 is no longer needed by `Lighthouse` and `UIComponent`. (#33)
- An app with a **Managed Stripping Level** above **Minimal** can start. It needs a `link.xml` for your own assembly and VContainer, see step 8-6 of the setup guide. (#45)
- While the scenes of a group are loaded, the ones that are ready first are not visible any more. When one scene cannot be loaded, the others keep their parent scope. (#43)
- Ending Play Mode or the app during a transition leaves no errors. (#30, issue #27)
- A start scene that another tool has set for Play Mode stays. (#31)
- Default settings do not replace `SceneEditSettings.asset` after a clone, or a settings file with conflict markers. (#43)
- Scripts that are generated for a base class without a namespace compile. (#45)

**ScreenStack**

- A dialog that is opened in `OnEnter` of the next scene opens correctly, and a dialog that is open during a back transition does not stay. (#38)
- A failed or canceled command does not stop the commands behind it, and no caller waits forever. (#37)
- The generated factory is right for dialogs that inherit from other dialogs, and compiles when the data of a dialog inherits from the data of another one. (#43)
- The dialog generator can write `LifetimeScope` files. (#43)

**UIComponent and InputLayer**

- An `LHButton` that is hidden, destroyed or dragged while it is pressed does not block all other buttons. (#28)
- Layers can push and pop layers during an event. (#42)
- `LHButtonHitChecker` checks the center of a button. The pivot can be on its edge, where no raycast finds it. (#42)

**Addressable, Animation, TextTable**

- An address or a label can be loaded with several types. (#41)
- Transitions with an animation do not hang while `Time.timeScale` is 0. (#40)
- `EndInAnimation` and the next animation stop one that is still delayed. (#40)
- Clips with **Loop Time** end at their last frame. (#40)
- The TextTable tools do not lose unsaved scenes, texts of files that cannot be read, or code that they cannot convert. (#35)

### Documents and Tools

- The [setup guide](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup.md) is rewritten. It leads from an empty project to an app with two scenes and a dialog. (#34)
- The feature guide says in which order the hooks run, when scenes are loaded, and where to load data. (#44)
- [Tips for your project](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/tips.md): what Lighthouse leaves to the product, for example time limits, dialogs during a transition, and Play Mode without domain reload. (#48)
- `Tools/InstallCheck` installs the packages into empty projects and follows the setup guide. `Tools/DocsCheck` compares the languages. (#33, #34)
- `Tools/Tests` runs all tests in batch mode. `Tools/Release` sets the version and makes the `.unitypackage` files. (#46)
