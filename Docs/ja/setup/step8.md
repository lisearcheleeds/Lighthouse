# Step 8: シーンの LifetimeScope と基底クラスの実装

## セットアップガイド — 目次

- [Step 1: 設定ファイルの生成と初期設定](./step1.md)
- [Step 2: ScreenStack の設定](./step2.md)
- [Step 3: TextTable の設定](./step3.md)
- [Step 4: VContainer LifetimeScope の実装](./step4.md)
- [Step 5: Launcher シーンと起動処理](./step5.md)
- [Step 6: シーンファイルの作成と Build Settings への登録](./step6.md)
- [Step 7: シーンスクリプトの生成](./step7.md)
- [Step 8: シーンの LifetimeScope と基底クラスの実装](./step8.md)
- [Step 9: ダイアログ（ScreenStack）](./step9.md)

---

この Step では、生成したスクリプトをシーンとつなぎます。8-5 まで進むと、アプリが動きます。

### 8-1. シーンのオブジェクトの作成

各シーン（メイン・モジュール）には、そのシーン専用の `LifetimeScope` を用意します。  
シーンの `LifetimeScope` は `ProductLifetimeScope` の子スコープとして自動的に構成されます。

`Home.unity` を開き、次のオブジェクトを作成します。

```
HomeScene                HomeScene, HomeLifetimeScope, Canvas Group, SceneCanvasInitializer
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster, HomeView
```

1. 空の GameObject を**シーンの直下に**作成します。Lighthouse は、シーンクラスを直下のオブジェクトからしか探しません。
2. シーンクラス（`HomeScene`）とスコープ（`HomeLifetimeScope`）を追加します。Canvas Group と `SceneCanvasInitializer` は、シーンクラスと一緒に追加されます。
3. その子として **GameObject > UI (Canvas) > Canvas** を作成します。Unity がシーンに追加する EventSystem は削除してください。アプリでは `CanvasSceneObject.prefab` のものを使います。
4. Canvas にビュー（`HomeView`）を追加します。
5. フィールドを設定します。

| コンポーネント | フィールド | 値 |
|---|---|---|
| HomeScene | Canvas Group、Canvas Initializer | 同じ GameObject のコンポーネント |
| HomeLifetimeScope | Home Scene | `HomeScene` |
| HomeLifetimeScope | Home View | `Canvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`。この一覧にない Canvas は、UI カメラに映りません |

`Title.unity` では `Title` のスクリプトを使い、`Background.unity` では `BackgroundModuleScene`・`BackgroundLifetimeScope`・`BackgroundView` を使って、同じように作成します。  
`Background.unity` では、メインシーンの後ろに来るように Canvas の **Order in Layer** を `-100` にし、Canvas 全体を覆う Image を追加してください。Render Mode が **Screen Space - Overlay** の間は、この項目の名前は **Sort Order** です。

シーンを保存してください。アプリはシーンをファイルから読み込むので、保存していない変更は Play Mode に反映されません。

### 8-2. タイトルシーンにボタンを追加

ビューがボタンを持ち、押された時に何をするかはプレゼンターが決めます。生成されたファイルを次の内容に置き換えます。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/ITitleView.cs
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Title
{
    public interface ITitleView
    {
        void SubscribeStartButtonClick(UnityAction onClick);
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/TitleView.cs
using LighthouseExtends.UIComponent.Button;
using UnityEngine;
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Title
{
    public sealed class TitleView : MonoBehaviour, ITitleView
    {
        [SerializeField] LHButton startButton;

        void ITitleView.SubscribeStartButtonClick(UnityAction onClick)
        {
            startButton.onClick.AddListener(onClick);
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Title/TitlePresenter.cs
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using VContainer;
using YourProduct.View.Scene.MainScene.Home;

namespace YourProduct.View.Scene.MainScene.Title
{
    public sealed class TitlePresenter : ITitlePresenter
    {
        ITitleView titleView;
        ISceneManager sceneManager;

        [Inject]
        public void Construct(ITitleView titleView, ISceneManager sceneManager)
        {
            this.titleView = titleView;
            this.sceneManager = sceneManager;
        }

        void ITitlePresenter.Setup()
        {
            titleView.SubscribeStartButtonClick(OnClickStartButton);
        }

        void ITitlePresenter.OnEnter()
        {
        }

        void OnClickStartButton()
        {
            sceneManager.TransitionScene(new HomeScene.HomeTransitionData()).Forget();
        }
    }
}
```

次に、`Title.unity` の Canvas にボタンを追加し、`TitleView` の **Start Button** に設定します。

```
Canvas
└── StartButton          Image, LHButton
    └── Label            LHTextMeshPro   （Text Key: TitleStart）
```

> `LHTextMeshPro` は、キーのテキストを現在の言語で表示します。TextMeshPro パッケージを使わない場合は、**Text - TextMeshPro** を使い、テキストを直接書いてください。  
> Unity に求められたら、TMP Essential Resources をインポートしてください。Image もテキストも最初は白なので、どちらかの色を変えてください。

### 8-3. SceneGroupProvider の実装

`ISceneGroupProvider` は、どのモジュールシーンをメインシーンに組み合わせるかと、どのメインシーンを `SceneGroup` としてまとめて読み込むかを定義します。

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/SceneGroupProvider.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Lighthouse.Scene;
using YourProduct.LighthouseGenerated;

namespace YourProduct.Core
{
    public sealed class SceneGroupProvider : ISceneGroupProvider
    {
        // 全シーンに必ず同伴するモジュールシーン
        static readonly ModuleSceneId[] RequireModuleSceneIds =
        {
        };

        // メインシーンごとに追加するモジュールシーン。ここにないメインシーンには、追加のモジュールシーンはありません。
        static readonly IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap =
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { YourProductMainSceneId.Home, new[] { YourProductModuleSceneId.Background } },
            };

        // 同時にキャッシュするメインシーンのグループ定義
        static readonly MainSceneId[][] MainSceneGroupList =
        {
            new[] { YourProductMainSceneId.Title },
            new[] { YourProductMainSceneId.Home },
        };

        static readonly SceneGroup[] SceneGroupList = CreateSceneGroups();

        // どのグループにもないシーンの場合は null を返します。Lighthouse がシーンの名前を付けて報告します。
        SceneGroup ISceneGroupProvider.GetSceneGroup(MainSceneId mainSceneId)
        {
            return SceneGroupList.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        static SceneGroup[] CreateSceneGroups()
        {
#if UNITY_EDITOR
            // 同一シーンが複数グループに割り当てられていないかエディター時に検証する
            var duplicates = MainSceneGroupList
                .SelectMany(group => group)
                .GroupBy(id => id.Name)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToArray();
            if (duplicates.Length > 0)
            {
                throw new Exception($"Duplicate scenes in MainSceneGroupList: {string.Join(", ", duplicates)}");
            }
#endif
            return MainSceneGroupList.Select(CreateSceneGroup).ToArray();
        }

        static SceneGroup CreateSceneGroup(MainSceneId[] mainSceneIds)
        {
            return new SceneGroup(mainSceneIds.ToDictionary(
                id => id,
                id => RequireModuleSceneIds
                    .Concat(SceneModuleMap.GetValueOrDefault(id, Array.Empty<ModuleSceneId>()))
                    .ToArray()));
        }
    }
}
```

> `MainSceneGroupList` の定義によってシーンのキャッシュ戦略が変わります。  
> 同じグループ内のシーンは同時に読み込まれてキャッシュされます。シーンは必ず1つのグループにのみ属してください。エディター時の重複チェックが設定ミスを早期に検出します。

新しいメインシーンを作ったら、`MainSceneGroupList` に追加してください。専用のモジュールシーンがある場合は、`SceneModuleMap` にも追加します。

### 8-4. LaunchProcess の実装

`IApplicationLaunchProcess`（[Step 5](./step5.md)）で、最初のシーンを指定します。

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/LaunchProcess.cs
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using YourProduct.View.Scene.MainScene.Title;

namespace YourProduct.Core
{
    public sealed class LaunchProcess : IApplicationLaunchProcess
    {
        UniTask IApplicationLaunchProcess.OnFirstLaunch(CancellationToken cancellationToken)
        {
            // 初回起動時のみ必要な処理（キャッシュ構築など）
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
        {
            // 毎回の起動処理（マスタデータ読み込みなど）
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
        {
            // 再起動前の後片付け（通信の切断、ゲーム状態の破棄など）。表示中のシーンを保存した後に呼ばれる
            return UniTask.CompletedTask;
        }

        TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
        {
            return new TitleScene.TitleTransitionData();
        }
    }
}
```

最後に、`ProductLifetimeScope` の次の 2 行のコメントを外します。

```csharp
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

### 8-5. 再生

`Launcher.unity` を開いて再生します。タイトルシーンが表示され、ボタンを押すと、背景の上にホームシーンが開きます。

どのシーンを開いていても Launcher シーンから始めるには、**Lighthouse > Settings > PlayModeStartSceneSettings** を選択し、**Enable Play Mode Start Scene** をオンにして、**Start Scene** に `Launcher.unity` を設定します。

### 8-6. ボタンを使わない遷移

`TransitionScene` と `BackScene` は、遷移の実行中に呼ぶと例外になります。シーンのフック（`OnEnter`、`InAnimation`、`OnSceneTransitionFinished` など）も遷移の一部です。スプラッシュ画面のように、フックから次のシーンへ進みたい場合は、先に遷移の終わりを待ってください。

```csharp
async UniTaskVoid GoToTitle(CancellationToken cancellationToken)
{
    await UniTask.WaitWhile(() => sceneManager.IsTransition, cancellationToken: cancellationToken);
    await sceneManager.TransitionScene(new TitleScene.TitleTransitionData());
}
```

要求されたシーンの代わりに別のシーンへ進む方法は、[8-8](#8-8-savescenestate-と遷移のリダイレクト) を見てください。

### 8-7. プロダクト共通の基底クラス（推奨）

アニメーション・InputLayer の Push/Pop・AssetScope の管理をまとめた中間基底クラスを用意します。各シーンは `CanvasMainSceneBase` を直接継承せず、このクラスを継承します。

この例では、Addressable・Animation・InputLayer のパッケージを使います。どれも使わない場合は、この節をスキップしてください。

InputLayer を使う場合は、先に次の InputLayer を作ります。[Step 4](./step4.md) の `Back` アクションが押されると、`BackScene` を呼びます。

```csharp
// Assets/YourProduct/Runtime/Scripts/Input/DefaultSceneInputLayer.cs
using System;
using LighthouseExtends.InputLayer;
using UnityEngine.InputSystem;

namespace YourProduct.Input
{
    public class DefaultSceneInputLayer : IInputLayer
    {
        readonly InputAction backAction;
        readonly Action onBack;

        public DefaultSceneInputLayer(InputActions inputActions, Action onBack)
        {
            backAction = inputActions.Scene.Back;
            this.onBack = onBack;
        }

        public virtual bool BlocksAllInput => false;

        public virtual bool OnActionStarted(InputAction.CallbackContext context)
        {
            return false;
        }

        public virtual bool OnActionPerformed(InputAction.CallbackContext context)
        {
            if (context.action != backAction)
            {
                return false;
            }

            onBack();
            return true;
        }

        public virtual bool OnActionCanceled(InputAction.CallbackContext context)
        {
            return false;
        }
    }
}
```

基底クラスは、パッケージごとに `#region` で分かれています。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Base/YourProductCanvasMainSceneBase.cs
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using Lighthouse.Scene.SceneBase;
using LighthouseExtends.Addressable; // Addressable
using LighthouseExtends.Animation; // Animation
using LighthouseExtends.InputLayer; // InputLayer
using UnityEngine;
using UnityEngine.InputSystem; // InputLayer
using VContainer;
using YourProduct.Input; // InputLayer

namespace YourProduct.View.Base
{
    [RequireComponent(typeof(LHSceneTransitionAnimatorManager))] // Animation
    public abstract class YourProductCanvasMainSceneBase<TTransitionData> : CanvasMainSceneBase<TTransitionData>
        where TTransitionData : TransitionDataBase
    {
        #region Addressable

        IAssetManager assetManager;

        // シーンがこのスコープで読み込んだものは、シーンのアンロード時に解放されます。
        protected IAssetScope AssetScope { get; private set; }

        [Inject]
        public void Construct(IAssetManager assetManager)
        {
            this.assetManager = assetManager;
        }

        protected override async UniTask OnSetup()
        {
            await base.OnSetup();
            AssetScope = assetManager.CreateScope();
        }

        public override async UniTask OnUnload()
        {
            await base.OnUnload();
            AssetScope?.Dispose();
            AssetScope = null;
        }

        #endregion

        #region Animation

        [SerializeField] LHSceneTransitionAnimatorManager sceneTransitionAnimatorManager;

        public override void ResetInAnimation(ISceneTransitionContext context)
        {
            sceneTransitionAnimatorManager.ResetInAnimation();
        }

        protected override UniTask InAnimation(ISceneTransitionContext context)
        {
            return sceneTransitionAnimatorManager.InAnimation();
        }

        protected override UniTask OutAnimation(ISceneTransitionContext context)
        {
            return sceneTransitionAnimatorManager.OutAnimation();
        }

        #endregion

        #region InputLayer

        ISceneManager sceneManager;
        IInputLayerController inputLayerController;
        InputActions inputActions;
        IInputLayer currentInputLayer;

        [Inject]
        public void Construct(ISceneManager sceneManager, IInputLayerController inputLayerController, InputActions inputActions)
        {
            this.sceneManager = sceneManager;
            this.inputLayerController = inputLayerController;
            this.inputActions = inputActions;
        }

        // シーン独自の InputLayer を使う場合にオーバーライドします（不要な場合は null を返します）
        protected virtual IInputLayer CreateInputLayer(InputActions inputActions)
        {
            return new DefaultSceneInputLayer(inputActions, OnBack);
        }

        protected virtual InputActionMap GetInputLayerActionMap(InputActions inputActions)
        {
            return inputActions.Scene;
        }

        // 遷移中には呼ばれません。Step 4 の登録で、入力を止めている間は InputLayer も止まるからです。
        protected virtual void OnBack()
        {
            sceneManager.BackScene().Forget();
        }

        protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            currentInputLayer = CreateInputLayer(inputActions);
            if (currentInputLayer != null)
            {
                inputLayerController.PushLayer(currentInputLayer, GetInputLayerActionMap(inputActions));
            }

            await base.OnEnter(context, cancelToken);
        }

        protected override async UniTask OnLeave(ISceneTransitionContext context, CancellationToken cancelToken)
        {
            await base.OnLeave(context, cancelToken);

            if (currentInputLayer != null)
            {
                inputLayerController.PopLayer(currentInputLayer);
                currentInputLayer = null;
            }
        }

        #endregion
    }
}
```

> シーンで `OnSetup`・`OnUnload`・`OnEnter(context, cancelToken)`・`OnLeave` をオーバーライドする時は、必ず基底クラスのメソッドを呼んでください。生成されたスクリプトは、そうなっています。

`TitleScene` と `HomeScene` の基底クラスを、新しいクラスに変えます。

1. スクリプトの `CanvasMainSceneBase<` を `YourProductCanvasMainSceneBase<` に、`using Lighthouse.Scene.SceneBase;` を `using YourProduct.View.Base;` に置き換えます。
2. Animation を使う場合は、2 つのシーンをそれぞれ開き、シーンクラスの GameObject にある `LHSceneTransitionAnimatorManager` を **Scene Transition Animator Manager** に設定して、シーンを保存します。このコンポーネントは、シーンを開いた時に Unity が追加します。シーンを既に開いていた場合は、自分で追加してください。

新しいシーンでは、生成ウィンドウ（[Step 7](./step7.md)）の **Base Class** で `YourProductCanvasMainSceneBase` を選びます。

InputLayer を使う場合は、これで、`Back` アクションで前のシーンに戻れます。

Animation を使う場合は、シーンの一部を表示時と非表示時に動かせます。**Assets > Create > Animation > Animation Clip** で In と Out のクリップを作り、動かすオブジェクトに `Animator` と `LHSceneTransitionAnimator` を追加して、クリップを **In Animation Clips** と **Out Animation Clips** に設定します。オブジェクトを選択している間は、Animation ウィンドウでクリップを編集できます。

### 8-8. SaveSceneState と遷移のリダイレクト

`MainSceneBase` では `SaveSceneState` をオーバーライドできます。このメソッドはシーンを離れる前（`SaveCurrentSceneStatePhase`）に呼ばれ、サーバー通信やドメインデータの保存に使います。再起動の前にも呼ばれます。どちらも保存が終わるまで待つので、通信をするときは時間の上限を付けてください。

```csharp
public override async UniTask SaveSceneState(CancellationToken cancelToken)
{
    await SaveProgress(cancelToken);
}
```

`LoadSceneState`（`TransitionDataBase` 側）で `LHSceneInterceptException` を投げると、遷移を別のシーンにリダイレクトできます。`SaveSceneState` が完了した後に `LoadSceneState` が実行されるため、セーブの整合性は保たれます。

```csharp
// TransitionData 内で期限切れを検知して別画面にリダイレクトする例
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    var isExpired = await CheckEventExpired(ct);
    if (isExpired)
    {
        throw new LHSceneInterceptException(new HomeScene.HomeTransitionData());
    }
}
```

> `LHSceneInterceptException` は `LoadNextSceneStatePhase`（`CanTransitionIntercept = true`）でのみ有効です。  
> それ以外のフェーズで投げた場合は `InvalidOperationException` として実装者に通知されます。

> 表示中のシーンへはリダイレクトできません。これも `InvalidOperationException` になります。ホームシーンからこの遷移を始めることがあるときは、別のシーンへリダイレクトするか、`TransitionScene` を呼ぶ前に期限を確認してください。

### 8-9. コードストリッピング

コンテナは、プレゼンターやサービスをリフレクションで生成します。**Managed Stripping Level**（**Project Settings > Player > Other Settings**）を **Minimal** より強くすると、Unity にはそれが分からず、コンストラクタを削除することがあります。ビルドしたアプリは、起動時に `Type does not found injectable constructor` で止まります。`Assets/link.xml` を作成して、プロダクトのアセンブリと VContainer を残してください：

```xml
<linker>
    <assembly fullname="YourProduct.Runtime" preserve="all"/>
    <assembly fullname="VContainer" preserve="all"/>
</linker>
```

IL2CPP の既定値である **Minimal** では、このファイルは必要ありません。Lighthouse のパッケージは、どの設定でも書く必要がありません。
