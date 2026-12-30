# Lighthouse — Tips for Your Project

Lighthouse only contains what is the same for every product: scene transitions, launch and reboot, dialogs, and the jobs of the other packages. Values, policies and settings of the Editor are up to your project. This page collects what you can do there.

More examples are in [LighthouseSample](https://github.com/lisearcheleeds/LighthouseSample).

---

## Waiting in OnLeave and OnUnload

A transition and a reboot wait until `OnLeave` and `OnUnload` have ended. The same goes for `SaveSceneState`. When one of them never ends, neither does the transition or the reboot. Set a time limit when you wait for something that you do not control, for example a server:

```csharp
protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
{
    await base.OnLeave(context, cancelToken);
    try
    {
        // Realtime: goes on while Time.timeScale is 0
        await playLogClient.SendAsync(cancelToken).Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
    }
    catch (TimeoutException)
    {
        // Your product decides what happens now. The scene is left in any case
    }
}
```

---

## Dialogs That Open during a Transition

A message about a lost connection can open while the next scene is being prepared. This scene pushes its input layer after the one of the dialog. With the same priority it would be on top, and the Back key would go to the scene behind the dialog. So give the layers of dialogs a higher priority than the ones of scenes, for example in your base class for dialogs:

```csharp
public override UniTask OnEnter(bool isResume)
{
    inputLayerController.PushLayer(inputLayer, inputActionMap, 1);
    return UniTask.CompletedTask;
}

public override UniTask OnLeave()
{
    inputLayerController.PopLayer(inputLayer);
    return UniTask.CompletedTask;
}
```

---

## What Is on Screen between Two Scenes

When every scene has its own camera, nothing is drawn after a scene was left until the next one is visible. The [feature reference](./readme.md#scenecameramanager) describes how to show a loading screen in this time.

---

## Play Mode without Domain Reload

This is only for projects that disable the domain reload in **Project Settings > Editor > Enter Play Mode Settings**.

When scripts changed and are not compiled yet, for example right after switching branches, Unity can compile them while it enters Play Mode. The domain is then reloaded halfway, and the first scene runs before its injection: its `OnEnter` fails with a `NullReferenceException`. Your code is not the cause. Wait for the compilation, then enter Play Mode again.

To be told about it instead, put this script into an `Editor` folder. It cancels entering Play Mode while scripts are compiling:

```csharp
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace YourProduct.Editor
{
    [InitializeOnLoad]
    static class PlayModeCompileGuard
    {
        static bool isEntering;

        static PlayModeCompileGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            CompilationPipeline.compilationStarted += OnCompilationStarted;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            isEntering = change == PlayModeStateChange.ExitingEditMode;
            if ((isEntering || change == PlayModeStateChange.EnteredPlayMode) && EditorApplication.isCompiling)
            {
                Cancel();
            }
        }

        static void OnCompilationStarted(object context)
        {
            if (isEntering && EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Cancel();
            }
        }

        static void Cancel()
        {
            isEntering = false;
            EditorApplication.isPlaying = false;
            Debug.LogError("[PlayModeCompileGuard] Scripts are compiling. Enter Play Mode again when they are ready.");
        }
    }
}
```

Do not use it with the domain reload enabled. Compiling while entering Play Mode is harmless there, and the script would cancel it for nothing.
