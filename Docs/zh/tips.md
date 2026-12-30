# Lighthouse — 可以在项目中做的事

Lighthouse 只包含对所有产品都相同的部分：场景过渡、启动与重启、对话框，以及其他包各自的职责。数值、方针和编辑器设置由项目决定。本页汇总了可以在项目中做的事。

更多示例请参阅 [LighthouseSample](https://github.com/lisearcheleeds/LighthouseSample)。

---

## 在 OnLeave 和 OnUnload 中等待

过渡和重启都会等到 `OnLeave` 和 `OnUnload` 结束，`SaveSceneState` 也是如此。只要其中一个不结束，过渡或重启就不会结束。等待服务器等自己无法控制的操作时，请设置时限：

```csharp
protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
{
    await base.OnLeave(context, cancelToken);
    try
    {
        // 使用 Realtime 时，Time.timeScale 为 0 期间也会计时
        await playLogClient.SendAsync(cancelToken).Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
    }
    catch (TimeoutException)
    {
        // 此时如何处理由产品决定。无论如何都会离开该场景
    }
}
```

---

## 在过渡过程中打开的对话框

例如提示连接断开的对话框，可能会在准备下一个场景的过程中打开。下一个场景会在对话框之后推入自己的输入层。如果优先级相同，场景的层就会在上方，返回键会传给后面的场景，而不是对话框。因此，请为对话框的层指定比场景更高的优先级，例如在对话框的基类中：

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

## 两个场景之间画面上的内容

如果每个场景都有专用摄像机，那么从离开场景到下一个场景可见为止，不会绘制任何内容。如何在这段时间显示加载画面，请参阅[功能参考](./readme.md#scenecameramanager)。

---

## 禁用域重新加载时的 Play Mode

仅适用于在 **Project Settings > Editor > Enter Play Mode Settings** 中禁用了域重新加载的项目。

如果修改过的脚本尚未编译（例如刚切换分支之后），Unity 可能会在进入 Play Mode 的过程中进行编译。这时域会在中途重新加载，首个场景会在注入之前运行，`OnEnter` 会因 `NullReferenceException` 而失败。原因不在游戏代码。请等待编译结束后，再次进入 Play Mode。

如果希望以错误的形式得到提示，请将以下脚本放入 `Editor` 文件夹。脚本编译期间，它会取消进入 Play Mode：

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

启用域重新加载时请不要使用它。这种情况下，在进入 Play Mode 的过程中编译没有问题，使用它只会造成不必要的取消。
