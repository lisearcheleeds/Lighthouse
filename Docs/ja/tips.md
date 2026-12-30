# Lighthouse — プロジェクト側でできること

Lighthouse に入れているのは、シーン遷移、起動と再起動、ダイアログなど、どのプロダクトでも同じになるものだけです。値や方針、エディターの設定は、プロジェクト側で決めます。このページには、そこでできることをまとめています。

ほかの例は [LighthouseSample](https://github.com/lisearcheleeds/LighthouseSample) にあります。

---

## OnLeave と OnUnload の中で待つ

遷移も再起動も、`OnLeave` と `OnUnload` が終わるまで待ちます。`SaveSceneState` も同じです。どれかが終わらないと、遷移や再起動も終わりません。サーバーなど、自分で制御できないものを待つときは、時間の上限を付けてください。

```csharp
protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
{
    await base.OnLeave(context, cancelToken);
    try
    {
        // Realtime にすると、Time.timeScale が 0 の間も進む
        await playLogClient.SendAsync(cancelToken).Timeout(TimeSpan.FromSeconds(5), DelayType.Realtime);
    }
    catch (TimeoutException)
    {
        // ここでどうするかはプロダクトが決める。どちらにしてもシーンは離脱する
    }
}
```

---

## 遷移中に開くダイアログ

通信が切れたことを知らせるダイアログなどは、次のシーンを準備している間に開くことがあります。次のシーンは、ダイアログより後に入力レイヤーをプッシュします。優先度が同じだとシーンのほうが上になり、戻るキーはダイアログではなく、後ろのシーンに届きます。そこで、ダイアログのレイヤーにはシーンより高い優先度を付けます。たとえば、ダイアログの基底クラスでは次のように書きます。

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

## シーンとシーンの間に画面に映るもの

すべてのシーンが専用のカメラを持つ場合、シーンを離れてから次のシーンが見えるまで、何も描かれません。この間にローディング画面を出す方法は、[機能リファレンス](./readme.md#scenecameramanager)にあります。

---

## ドメインリロードなしの Play Mode

**Project Settings > Editor > Enter Play Mode Settings** でドメインリロードを無効にしているプロジェクトだけの話です。

ブランチを切り替えた直後など、変更したスクリプトがまだコンパイルされていないと、Unity は Play Mode に入る途中でコンパイルすることがあります。すると途中でドメインが作り直され、依存性が注入される前に最初のシーンが動きます。`OnEnter` は `NullReferenceException` で失敗しますが、原因はゲームのコードではありません。コンパイルが終わるのを待って、もう一度 Play Mode に入ってください。

これをエラーで知らせるには、次のスクリプトを `Editor` フォルダーに置きます。スクリプトのコンパイル中は、Play Mode に入るのを取り消します。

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

ドメインリロードが有効なときは使わないでください。Play Mode に入る途中でコンパイルしても問題はなく、必要のない取り消しが起きます。
