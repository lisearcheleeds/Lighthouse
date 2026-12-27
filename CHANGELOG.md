# Changelog

All packages of Lighthouse have the same version. The versions before 1.2.0 are described in the [releases](https://github.com/lisearcheleeds/Lighthouse/releases).

## 1.2.0

Most of this version is about what happens when something goes wrong: a scene that fails to load, a dialog that cancels itself, a transition that is interrupted, a file that cannot be read.

Projects with 1.1.0 can update without changes to their registration code. No public method of the runtime was removed. New members of interfaces have default implementations, so your own implementations still compile. Read the next section before you update.

### Behaviour That Changes

**Transitions**

- `TransitionScene` and `BackScene` throw an `OperationCanceledException` when the transition is canceled. They returned normally before. If you reboot on every exception, leave this one out. (#30)
- The `CancellationToken` of the scene hooks is canceled when the app or the scope of `SceneManager` ends, and when another part of the transition fails. It was never canceled before. (#30, #39)
- Requests that cannot start (during a transition or a reboot, to the scene on screen, with a `backMainSceneId` that is not in the history) throw the new `LHSceneTransitionRefusedException`. It derives from `InvalidOperationException`, so an existing `catch` still gets it. (#39)
- More than 10 redirects of `LoadSceneState` in a row throw. (#43)
- `OnLoad` is called in the frame in which Unity activates a scene. Other scenes of the group may still be loading. No camera of the group is on in the meantime, so a loading screen can stand still for longer than before if the UI camera does not have the new `UICameraFallback`. (#43)
- Mistakes in the setup, for example a scene that is not in the build or a group that is missing, throw an `InvalidOperationException` that says what to do. Some of them only logged an error. (#33)

**Reboot** (#39)

- The order is `SaveSceneState`, `OnPreReboot`, `OnLeave` and `OnUnload`, Launcher scene, `OnLaunch`. Until 1.1.0, `SaveSceneState` came after `OnPreReboot`, and `OnLeave` and `OnUnload` were not called. In a reboot, `context.SceneTransitionDiff.NextMainSceneId` is `null` in these two.
- What a scene throws is logged, and the reboot goes on.
- Transitions and buttons are blocked from the call of `Reboot()` on. A dialog that waits for the user in `OnPreReboot` needs `IsSystem`.

**Dialogs**

- A back transition closes the dialogs of the scene that is left. (#38)
- `Open()` opens the data that was enqueued first. It was the last one. `Close()` leaves the queue alone. (#37)
- A failed call throws, and changes nothing else. The dialogs that are open stay, and the calls that wait behind it still run. All dialogs were removed before. (#37)
- `OnLeave` is called once for every `OnEnter`. (#37)
- In subclasses of `ScreenStackManager`, `ScreenStackDataList` holds only the open dialogs. The others are in the new `WaitingScreenStackDataList`. (#37)
- When all dialogs are closed, the visible ones go out together. (#38)

**Input**

- `LHButton` ignores the submit of a key or a gamepad while an input block or a dialog is in front of it. (#42)
- A layer below a blocking layer receives the `canceled` of a press that it has received. (#32)
- `LHInputBlocker` releases every block once, also when both `Dispose` and `UnBlock` are called for it. (#33) It covers the screen until the end of the frame in which the last block is released. (#42)

**Assets and animations**

- `TryLoadAsync` throws an `OperationCanceledException` when its token is canceled. (#41)
- The start delay of `LHTransitionAnimator` runs in real time, like the clips, also while the game is paused. (#40)
- The three **Invoke** check boxes of `LHSceneTransitionAnimator` have an effect now. (#40)

**Texts**

- `TextData.CreateTextData` returns the key that the generator writes (category + textKey). (#35)
- The TextTable window does not write empty texts. Clearing a text removes its line. (#35)
- `ComponentRow`, an editor class of this window, has another constructor and is obsolete. (#33, #35)

**Editor**

- With domain reload disabled, Play Mode does not start while scripts are compiling. (#31)
- The object that `SceneEditSettings` adds to an open scene does not exist in Play Mode any more. (#34)
- `LHRaycastTargetObject` never draws anything. (#34)
- The generated factory of the dialogs changes once: its constructor has `[Inject]`, and the order of the dialogs can be another one. (#43, #45)
- `LighthouseEditor.GetOrCreateSettings` returns `null` for a settings file that cannot be read. (#43)

### New

- `UICameraFallback`, a component for the UI camera: a loading screen or an error dialog is also rendered between two scenes when one of them has a camera of its own. (#43)
- `IInputBlocker.IsBlocked`, and a constructor of `InputLayerController` that stops the layers while the input is blocked. If you have your own `IInputBlocker`, implement `IsBlocked` before you use it. (#42)
- `IInputLayerController.PushLayer` with single actions and a priority. (#42)
- `SceneCanvasInitializer`: **Plane Distance**. (#43)
- `ITextKeyComponentProvider`: components of your own can appear in the TextTable window. (#33)
- The TextTable window keeps unsaved edits when scripts are reloaded, in Play Mode and when it is closed, and asks before it overwrites the change of somebody else. (#35)
- **Check Missing** looks at every language. (#35)
- The script generators ask before they overwrite files. (#43)

### Fixed

**Lighthouse**

- The packages install into an empty project. R3 is no longer needed by `Lighthouse` and `UIComponent`. (#33)
- An app with a **Managed Stripping Level** above **Minimal** can start. It needs a `link.xml` for your own assembly and VContainer, see step 8-9 of the setup guide. (#45)
- While the scenes of a group are loaded, the ones that are ready first are not visible any more. When one scene cannot be loaded, the others keep their parent scope. (#43)
- Ending Play Mode or the app during a transition leaves no errors. (#30, issue #27)
- Hooks that end on another thread do not leave the input blocked. (#39)
- A start scene that another tool has set for Play Mode stays. (#31)
- Entering Play Mode while scripts are compiling does not run the first scene without its injected objects. (#31, issue #26)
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
- `LHButtonHitChecker` checks the visible part of a button. (#42)

**Addressable, Animation, TextTable**

- An address or a label can be loaded with several types. (#41)
- Transitions with an animation do not hang while `Time.timeScale` is 0. (#40)
- `EndInAnimation` and the next animation stop one that is still delayed. (#40)
- Clips with **Loop Time** end at their last frame. (#40)
- The TextTable tools do not lose unsaved scenes, texts of files that cannot be read, or code that they cannot convert. (#35)

### Documents and Tools

- The [setup guide](https://github.com/lisearcheleeds/Lighthouse/blob/master/Docs/en/setup.md) is rewritten. It leads from an empty project to an app with two scenes and a dialog. (#34)
- The feature guide says in which order the hooks run, when scenes are loaded, and where to load data. (#44)
- `Tools/InstallCheck` installs the packages into empty projects and follows the setup guide. `Tools/DocsCheck` compares the languages. (#33, #34)
- `Tools/Tests` runs all tests in batch mode. `Tools/Release` sets the version and makes the `.unitypackage` files. (#46)
