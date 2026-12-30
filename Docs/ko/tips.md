# Lighthouse — 프로젝트에서 할 수 있는 일

Lighthouse에는 씬 전환, 시작과 재시작, 다이얼로그처럼 어느 프로덕트에서나 같은 것만 들어 있습니다. 값과 방침, 에디터 설정은 프로젝트에서 정합니다. 이 페이지에는 프로젝트에서 할 수 있는 일을 모았습니다.

다른 예는 [LighthouseSample](https://github.com/lisearcheleeds/LighthouseSample)에 있습니다.

---

## OnLeave와 OnUnload 안에서 기다리기

전환과 재시작은 `OnLeave`와 `OnUnload`가 끝날 때까지 기다립니다. `SaveSceneState`도 마찬가지입니다. 그중 하나가 끝나지 않으면 전환이나 재시작도 끝나지 않습니다. 서버처럼 직접 제어할 수 없는 것을 기다릴 때는 시간 제한을 두세요.

```csharp
protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
{
    await base.OnLeave(context, cancelToken);
    try
    {
        // Realtime으로 하면 Time.timeScale이 0인 동안에도 진행된다
        await playLogClient.SendAsync(cancelToken).Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
    }
    catch (TimeoutException)
    {
        // 여기서 무엇을 할지는 프로덕트가 정한다. 어느 쪽이든 씬은 이탈한다
    }
}
```

---

## 전환 중에 열리는 다이얼로그

연결이 끊겼음을 알리는 다이얼로그 등은 다음 씬을 준비하는 동안 열릴 수 있습니다. 다음 씬은 다이얼로그보다 나중에 입력 레이어를 푸시합니다. 우선순위가 같으면 씬이 위가 되어, 뒤로 가기 키가 다이얼로그가 아니라 뒤에 있는 씬에 전달됩니다. 그러므로 다이얼로그의 레이어에는 씬보다 높은 우선순위를 지정합니다. 예를 들어 다이얼로그의 기반 클래스에서는 다음과 같이 씁니다.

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

## 씬과 씬 사이에 화면에 보이는 것

모든 씬이 전용 카메라를 가지면, 씬을 떠난 뒤 다음 씬이 보일 때까지 아무것도 그려지지 않습니다. 그동안 로딩 화면을 표시하는 방법은 [기능 레퍼런스](./readme.md#scenecameramanager)에 있습니다.

---

## 도메인 리로드 없는 Play Mode

**Project Settings > Editor > Enter Play Mode Settings** 에서 도메인 리로드를 비활성화한 프로젝트에만 해당합니다.

브랜치를 전환한 직후처럼 변경된 스크립트가 아직 컴파일되지 않았으면, Unity가 Play Mode에 들어가는 도중에 컴파일할 수 있습니다. 그러면 도중에 도메인이 다시 로드되어, 의존성이 주입되기 전에 첫 씬이 실행됩니다. `OnEnter`는 `NullReferenceException`으로 실패하지만 게임 코드가 원인은 아닙니다. 컴파일이 끝나기를 기다린 후 다시 Play Mode에 들어가세요.

이를 오류로 알리려면 다음 스크립트를 `Editor` 폴더에 두세요. 스크립트를 컴파일하는 동안에는 Play Mode 진입을 취소합니다.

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

도메인 리로드가 활성화되어 있으면 사용하지 마세요. 그 경우 Play Mode에 들어가는 도중에 컴파일해도 문제가 없으며, 불필요하게 취소됩니다.
