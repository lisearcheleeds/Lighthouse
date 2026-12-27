# Step 9: ダイアログ（ScreenStack）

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

> ScreenStack を使用しない場合はこの Step をスキップしてください。

ダイアログは、専用のモジュールシーンに置きます。このシーンは、ダイアログの Canvas と、ダイアログを作るスコープを持ちます。この Step では、このシーンと、`Message` という名前の最初のダイアログを作ります。

### 9-1. シーンファイルの作成

**Empty** テンプレートからシーンを作成し、`Assets/YourProduct/Runtime/Scene/ModuleScene/ScreenStack/ScreenStack.unity` として保存して、シーンの一覧に追加します（[Step 6](./step6.md)）。

### 9-2. 最初のダイアログの生成

**Lighthouse > Generate > Open ScreenStack scripts generator** を開き、**Name** に `Message` と入力します。ほかの項目はデフォルトのまま **Generate** を押します。

| `View/Dialog/Message/` のファイル | 役割 |
|---|---|
| `MessageData.cs` | ダイアログを開くためのデータ。ダイアログに表示するものをプロパティとして追加する |
| `MessageDialog.cs` | ダイアログの Prefab に付けるコンポーネント |
| `MessagePresenter.cs` | ダイアログのロジック |
| `MessageView.cs` | ダイアログの UI への参照 |

コンパイルが終わると、`LighthouseGenerated` フォルダに `ScreenStackEntityFactory.g.cs` ができます。これは、データのクラスとダイアログを対応させるもので、コンパイルのたびに更新されます。次の節で必要になるので、先にダイアログを生成してください。

### 9-3. モジュールシーンのスクリプト

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/ModuleScene/ScreenStack/ScreenStackModuleScene.cs
using Lighthouse.Scene;
using LighthouseExtends.ScreenStack;
using YourProduct.LighthouseGenerated;

namespace YourProduct.View.Scene.ModuleScene.ScreenStack
{
    public sealed class ScreenStackModuleScene : ScreenStackModuleSceneBase
    {
        public override ModuleSceneId ModuleSceneId => YourProductModuleSceneId.ScreenStack;
    }
}
```

`IScreenStackInstanceFactory` は、ダイアログの GameObject を作ります。アドレスは、ダイアログのクラス名です。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/ModuleScene/ScreenStack/ScreenStackInstanceFactory.cs
using System.Threading;
using Cysharp.Threading.Tasks;
using LighthouseExtends.Addressable;
using LighthouseExtends.ScreenStack;
using UnityEngine;
using VContainer;

namespace YourProduct.View.Scene.ModuleScene.ScreenStack
{
    public sealed class ScreenStackInstanceFactory : IScreenStackInstanceFactory
    {
        readonly IAssetManager assetManager;

        [Inject]
        public ScreenStackInstanceFactory(IAssetManager assetManager)
        {
            this.assetManager = assetManager;
        }

        async UniTask<TScreenStack> IScreenStackInstanceFactory.CreateScreenStackInstance<TScreenStack>(
            string screenStackAddress, IScreenStackData data, CancellationToken ct)
        {
            var assetScope = assetManager.CreateScope();
            try
            {
                var prefab = await assetScope.LoadAsync<GameObject>(screenStackAddress, ct);

                // 依存関係は ScreenStackEntityFactory が注入するので、普通の Instantiate で構いません。
                var instance = Object.Instantiate(prefab.Asset);

                // ダイアログが破棄されると、Prefab も解放されます。
                assetScope.AddTo(instance.GetCancellationTokenOnDestroy());
                return instance.GetComponent<TScreenStack>();
            }
            catch
            {
                assetScope.Dispose();
                throw;
            }
        }
    }
}
```

Addressable パッケージを使わない場合は、別の方法でダイアログを読み込みます。例えば、`Resources` フォルダから読み込むには、次のようにします。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/ModuleScene/ScreenStack/ScreenStackInstanceFactory.cs
using System.Threading;
using Cysharp.Threading.Tasks;
using LighthouseExtends.ScreenStack;
using UnityEngine;

namespace YourProduct.View.Scene.ModuleScene.ScreenStack
{
    public sealed class ScreenStackInstanceFactory : IScreenStackInstanceFactory
    {
        async UniTask<TScreenStack> IScreenStackInstanceFactory.CreateScreenStackInstance<TScreenStack>(
            string screenStackAddress, IScreenStackData data, CancellationToken ct)
        {
            var prefab = await Resources.LoadAsync<GameObject>(screenStackAddress).ToUniTask(cancellationToken: ct);

            // 依存関係は ScreenStackEntityFactory が注入するので、普通の Instantiate で構いません。
            return Object.Instantiate((GameObject)prefab).GetComponent<TScreenStack>();
        }
    }
}
```

スコープは、シーンとファクトリーを登録します。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/ModuleScene/ScreenStack/ScreenStackLifetimeScope.cs
using LighthouseExtends.ScreenStack;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using YourProduct.LighthouseGenerated;

namespace YourProduct.View.Scene.ModuleScene.ScreenStack
{
    public sealed class ScreenStackLifetimeScope : ScreenStackLifetimeScopeBase
    {
        [SerializeField] ScreenStackBackgroundInputBlocker backgroundInputBlockerPrefab;

        protected override void Configure(IContainerBuilder builder)
        {
            // シーン、Canvas のコントローラー、ScreenStack のサービスを登録します。
            base.Configure(builder);

            builder.Register<ScreenStackInstanceFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ScreenStackEntityFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(backgroundInputBlockerPrefab, Lifetime.Singleton).AsImplementedInterfaces();
        }
    }
}
```

> [Step 4](./step4.md#4-3-スクリプトの作成) と同じように、VContainer は新しい `*LifetimeScope.cs` を読み込み時に空にします。このファイルの中身を確認してください。

### 9-4. モジュールシーンの作成

最前面のダイアログの後ろへの入力は、Prefab で止めます。`StaticResources/LighthouseImplement` に `ScreenStackBackgroundInputBlocker.prefab` を作成します。`LHRaycastTargetObject` と `ScreenStackBackgroundInputBlocker` を付けた UI オブジェクトです。**Raycast Target Object** に、同じオブジェクトの `LHRaycastTargetObject` を設定します。

次に `ScreenStack.unity` を開き、次のオブジェクトを作成します。

```
ScreenStackModuleScene   ScreenStackModuleScene, ScreenStackLifetimeScope, ScreenStackCanvasController,
│                        Canvas Group, SceneCanvasInitializer
├── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
└── SystemCanvas         Canvas, Canvas Scaler, Graphic Raycaster
```

| コンポーネント | フィールド | 値 |
|---|---|---|
| `Canvas` の Canvas | Order in Layer | `600`。メインシーンより前、入力ブロッカー（`1000`）より後ろ |
| `SystemCanvas` の Canvas | Order in Layer | `1100`。入力ブロッカーより前なので、システムダイアログは遷移中でも操作できます |
| ScreenStackModuleScene | Canvas Group、Canvas Initializer | 同じ GameObject のコンポーネント |
| ScreenStackLifetimeScope | Screen Stack Module Scene Base | `ScreenStackModuleScene` |
| ScreenStackLifetimeScope | Screen Stack Canvas Controller | 同じ GameObject のコンポーネント |
| ScreenStackLifetimeScope | Background Input Blocker Prefab | `ScreenStackBackgroundInputBlocker.prefab` |
| ScreenStackCanvasController | Default Layer Canvas | `Canvas` |
| ScreenStackCanvasController | System Layer Canvas | `SystemCanvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas` と `SystemCanvas` |

[Step 8](./step8.md#8-1-シーンのオブジェクトの作成) と同じように、Unity が追加する EventSystem は削除してください。

ダイアログをどの画面でも使えるように、このシーンをすべてのメインシーンと一緒に読み込みます。`SceneGroupProvider` の `RequireModuleSceneIds` を次のように変えます。

```csharp
static readonly ModuleSceneId[] RequireModuleSceneIds =
{
    YourProductModuleSceneId.ScreenStack,
};
```

> このモジュールシーンが読み込まれていない間は、`IScreenStackModule` を呼んでも何も起きません。`Enqueue` と `Open` は Warning を出します。

### 9-5. ダイアログの作成

生成されたビューとプレゼンターを、次の内容に置き換えます。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Dialog/Message/MessageView.cs
using LighthouseExtends.UIComponent.Button;
using UnityEngine;
using UnityEngine.Events;

namespace YourProduct.View.Dialog.Message
{
    public class MessageView : MonoBehaviour
    {
        [SerializeField] LHButton closeButton;

        public void SubscribeCloseButtonClick(UnityAction onClick)
        {
            closeButton.onClick.AddListener(onClick);
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Dialog/Message/MessagePresenter.cs
using Cysharp.Threading.Tasks;
using LighthouseExtends.ScreenStack;
using VContainer;

namespace YourProduct.View.Dialog.Message
{
    public sealed class MessagePresenter
    {
        IScreenStackModule screenStackModule;

        MessageData screenStackData;

        [Inject]
        public void Construct(IScreenStackModule screenStackModule)
        {
            this.screenStackModule = screenStackModule;
        }

        public void Bind(MessageView dialogView, MessageData screenStackData)
        {
            this.screenStackData = screenStackData;
            dialogView.SubscribeCloseButtonClick(Close);
        }

        public void Close()
        {
            screenStackModule.Close(screenStackData).Forget();
        }
    }
}
```

`ScreenStack.unity` の `Canvas` の中にダイアログを作り、`MessageDialog` の **Message View** と、`MessageView` の **Close Button** を設定します。

```
MessageDialog            Image, MessageDialog, MessageView
└── CloseButton          Image, LHButton
    └── Label            LHTextMeshPro   （Text Key: DialogClose）
```

これを `Assets/YourProduct/Runtime/AddressableAssets` フォルダ（Addressable を使わない場合は `Assets/YourProduct/Runtime/Resources`）にドラッグして、`MessageDialog.prefab` にします。そのあと、シーンからは削除してください。シーンに残したダイアログは、常に表示されてしまいます。

Addressable を使う場合は、この Prefab を Addressables に登録します。

1. **Window > Asset Management > Addressables > Groups** を開きます。設定がまだない場合は **Create Addressables Settings** を押します。
2. Prefab を選択し、Inspector の **Addressable** をオンにして、アドレスをダイアログのクラス名 `MessageDialog` に変えます。

### 9-6. ダイアログを開く

ダイアログを開きたい場所に `IScreenStackModule` を注入します。ホームシーンの生成されたファイルを、次の内容に置き換えます。

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Home/IHomeView.cs
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Home
{
    public interface IHomeView
    {
        void SubscribeOpenDialogButtonClick(UnityAction onClick);
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Home/HomeView.cs
using LighthouseExtends.UIComponent.Button;
using UnityEngine;
using UnityEngine.Events;

namespace YourProduct.View.Scene.MainScene.Home
{
    public sealed class HomeView : MonoBehaviour, IHomeView
    {
        [SerializeField] LHButton openDialogButton;

        void IHomeView.SubscribeOpenDialogButtonClick(UnityAction onClick)
        {
            openDialogButton.onClick.AddListener(onClick);
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Scene/MainScene/Home/HomePresenter.cs
using Cysharp.Threading.Tasks;
using LighthouseExtends.ScreenStack;
using VContainer;
using YourProduct.View.Dialog.Message;

namespace YourProduct.View.Scene.MainScene.Home
{
    public sealed class HomePresenter : IHomePresenter
    {
        IHomeView homeView;
        IScreenStackModule screenStackModule;

        [Inject]
        public void Construct(IHomeView homeView, IScreenStackModule screenStackModule)
        {
            this.homeView = homeView;
            this.screenStackModule = screenStackModule;
        }

        void IHomePresenter.Setup()
        {
            homeView.SubscribeOpenDialogButtonClick(OnClickOpenDialogButton);
        }

        void IHomePresenter.OnEnter()
        {
        }

        void OnClickOpenDialogButton()
        {
            screenStackModule.Open(new MessageData()).Forget();
        }
    }
}
```

[Step 8](./step8.md#8-2-タイトルシーンにボタンを追加) と同じように `Home.unity` にボタンを追加し（Text Key: `HomeOpenDialog`）、`HomeView` の **Open Dialog Button** に設定します。シーンを保存し、`Launcher.unity` を開いて再生すると、ホームシーンのボタンでダイアログが開き、ダイアログのボタンで閉じます。

### 9-7. プロダクト共通のダイアログ基底クラス（推奨）

> この節では、InputLayer と [Step 8](./step8.md#8-7-プロダクト共通の基底クラス推奨) のクラスを使います。

このままでは、`Back` アクションがダイアログの後ろのシーンに届きます。ダイアログごとに専用の InputLayer を持たせます。

```csharp
// Assets/YourProduct/Runtime/Scripts/Input/DefaultScreenStackInputLayer.cs
using System;

namespace YourProduct.Input
{
    public class DefaultScreenStackInputLayer : DefaultSceneInputLayer
    {
        public DefaultScreenStackInputLayer(InputActions inputActions, Action onBack) : base(inputActions, onBack)
        {
        }

        // ダイアログの後ろのシーンには入力が届きません。
        public override bool BlocksAllInput => true;
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Base/YourProductScreenStackBase.cs
using Cysharp.Threading.Tasks;
using LighthouseExtends.InputLayer;
using LighthouseExtends.ScreenStack;
using VContainer;
using YourProduct.Input;

namespace YourProduct.View.Base
{
    public abstract class YourProductScreenStackBase : ScreenStackBase
    {
        IInputLayerController inputLayerController;
        InputActions inputActions;
        IInputLayer currentInputLayer;

        [Inject]
        public void Construct(IInputLayerController inputLayerController, InputActions inputActions)
        {
            this.inputLayerController = inputLayerController;
            this.inputActions = inputActions;
        }

        // Back アクションでダイアログを閉じる場合にオーバーライドします。
        protected virtual void OnBack()
        {
        }

        public override async UniTask OnEnter(bool isResume)
        {
            await base.OnEnter(isResume);

            currentInputLayer = new DefaultScreenStackInputLayer(inputActions, OnBack);

            // ダイアログが使うのは Back だけです。優先度が 1 なので、どちらを後にプッシュしても、優先度 0 のシーンより上に残ります。
            inputLayerController.PushLayer(currentInputLayer, new[] { inputActions.Scene.Back }, 1);
        }

        public override async UniTask OnLeave()
        {
            // OnEnter が途中で失敗した場合は、null のままです。
            if (currentInputLayer != null)
            {
                inputLayerController.PopLayer(currentInputLayer);
                currentInputLayer = null;
            }

            await base.OnLeave();
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/View/Dialog/Message/MessageDialog.cs
using LighthouseExtends.ScreenStack;
using UnityEngine;
using VContainer;
using YourProduct.View.Base;

namespace YourProduct.View.Dialog.Message
{
    public sealed class MessageDialog : YourProductScreenStackBase, IScreenStackSetup<MessageData>
    {
        [SerializeField] MessageView messageView;

        MessagePresenter presenter;

        [Inject]
        public void Construct(IObjectResolver objectResolver)
        {
            presenter = new MessagePresenter();
            objectResolver.Inject(presenter);
        }

        public void Setup(MessageData screenStackData)
        {
            presenter.Bind(messageView, screenStackData);
        }

        protected override void OnBack()
        {
            presenter.Close();
        }
    }
}
```

新しいダイアログでは、生成ウィンドウの **Base Class** で `YourProductScreenStackBase` を選びます。生成されたスクリプトにはダイアログを閉じる処理がないので、`MessageDialog` と `MessagePresenter` と同じように、`OnBack` と `Close` を追加してください。

ダイアログを動かすには、同じ基底クラスで `PlayInAnimation`・`PlayOutAnimation` と、リセットと終了のメソッドをオーバーライドし、`LHTransitionAnimator` に渡します。別のダイアログが前に開いた時にダイアログを隠すのも、Out アニメーションの役目です。[ScreenStackBase ライフサイクル](../readme.md#screenstackbase-ライフサイクル) を見てください。
