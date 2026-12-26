# Step 4: VContainer LifetimeScope の実装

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

Lighthouse のシーンシステムは VContainer の DI スコープと連携して動作します。  
この Step で作るスクリプト・Prefab・ScriptableObject が、アプリの起動時にスコープを作ります。

> VContainer の基本的な使い方: [https://vcontainer.hadashikick.jp](https://vcontainer.hadashikick.jp)

### 4-1. この Step で作るファイル

```
Assets/YourProduct/Runtime/
├── Scripts/
│   ├── Core/
│   │   ├── RootLifetimeScope.cs
│   │   ├── RootLifetimeScopeSettings.cs
│   │   ├── RootEntryPoint.cs
│   │   ├── ProductLifetimeScope.cs
│   │   ├── ProductLifetimeScopeSettings.cs
│   │   └── ProductEntryPoint.cs
│   └── Input/
│       └── InputActions.cs                    （自動生成、InputLayer）
└── StaticResources/
    ├── InputActions/
    │   └── InputActions.inputactions          （InputLayer）
    ├── LifetimeScope/
    │   ├── RootLifetimeScope.prefab
    │   ├── RootLifetimeScopeData.asset
    │   ├── ProductLifetimeScope.prefab
    │   ├── ProductLifetimeScopeSettings.asset
    │   ├── SupportedLanguageSettings.asset    （Language）
    │   ├── LanguageFontSettings.asset         （Font）
    │   └── VContainerSettings.asset
    └── LighthouseImplement/
        ├── CanvasSceneObject.prefab           （Step 1）
        └── InputBlocker.prefab
```

| スクリプト | 役割 |
|---|---|
| `RootLifetimeScope` | アプリ全体のルートスコープ。VContainer がアプリの起動時に作る |
| `RootLifetimeScopeSettings` | `ProductLifetimeScope` の Prefab 参照を持つ ScriptableObject |
| `RootEntryPoint` | `IStartable`。起動時に `ProductLifetimeScope` Prefab を子スコープとしてインスタンス化する |
| `ProductLifetimeScope` | Lighthouse のサービスとプロダクト固有のサービスをすべて登録する |
| `ProductLifetimeScopeSettings` | プロダクト固有の設定を保持する ScriptableObject。必要に応じてフィールドを追加する |
| `ProductEntryPoint` | `IAsyncStartable`。シーンマネージャーへの親スコープ設定・言語の初期化・アプリの起動を行う |

### 4-2. Input Actions の作成

> InputLayer を使用しない場合はこの節をスキップしてください。

1. `StaticResources/InputActions` で **Assets > Create > Input Actions** を選択し、`InputActions` という名前のアセットを作成します。
2. 開いて、アクションマップ `Scene` と、その中に **Button** 型のアクション `Back` を追加します。`Back` には **Escape [Keyboard]** を割り当てて（Android の戻るボタンもこれになります）、アセットを保存します。
3. アセットを選択します。Inspector で **Generate C# Class** をオンにし、次の項目を設定して **Apply** を押します。

| フィールド | 値 |
|---|---|
| C# Class File | `Assets/YourProduct/Runtime/Scripts/Input/InputActions.cs` |
| C# Class Name | `InputActions` |
| C# Class Namespace | `YourProduct.Input` |

### 4-3. スクリプトの作成

> **注意:** 名前が `LifetimeScope.cs` で終わる新しいファイルは、Unity が最初に読み込む時に、VContainer が空のクラスに書き換えます。  
> 先に Unity でファイルを作成し、そのあとでコードを貼り付けてください。Unity の外で作成した場合は、読み込まれたあとに中身を確認してください。

#### ルートスコープ

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/RootLifetimeScope.cs
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace YourProduct.Core
{
    public class RootLifetimeScope : LifetimeScope
    {
        [SerializeField] RootLifetimeScopeSettings rootLifetimeScopeSettings;

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<RootEntryPoint>();
            builder.RegisterInstance(rootLifetimeScopeSettings);
        }
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/RootLifetimeScopeSettings.cs
using UnityEngine;

namespace YourProduct.Core
{
    [CreateAssetMenu(fileName = "RootLifetimeScopeData", menuName = "YourProduct/RootLifetimeScopeSettings")]
    public class RootLifetimeScopeSettings : ScriptableObject
    {
        [SerializeField] ProductLifetimeScope productLifetimeScopePrefab;

        public ProductLifetimeScope ProductLifetimeScopePrefab => productLifetimeScopePrefab;
    }
}
```

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/RootEntryPoint.cs
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace YourProduct.Core
{
    public class RootEntryPoint : IStartable
    {
        readonly RootLifetimeScope rootLifetimeScope;
        readonly RootLifetimeScopeSettings rootLifetimeScopeSettings;

        [Inject]
        public RootEntryPoint(RootLifetimeScope rootLifetimeScope, RootLifetimeScopeSettings rootLifetimeScopeSettings)
        {
            this.rootLifetimeScope = rootLifetimeScope;
            this.rootLifetimeScopeSettings = rootLifetimeScopeSettings;
        }

        public void Start()
        {
            using (LifetimeScope.EnqueueParent(rootLifetimeScope))
            {
                var instance = Object.Instantiate(rootLifetimeScopeSettings.ProductLifetimeScopePrefab);
                Object.DontDestroyOnLoad(instance.gameObject);
            }
        }
    }
}
```

#### プロダクトスコープ

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/ProductLifetimeScope.cs
using Lighthouse.Input; // InputLayer
using Lighthouse.Scene;
using Lighthouse.Scene.SceneCamera;
using LighthouseExtends.Addressable; // Addressable
using LighthouseExtends.Font; // Font
using LighthouseExtends.InputLayer; // InputLayer
using LighthouseExtends.Language; // Language
using LighthouseExtends.ScreenStack; // ScreenStack
using LighthouseExtends.TextTable; // TextTable
using LighthouseExtends.UIComponent.CanvasSceneObject;
using LighthouseExtends.UIComponent.ExclusiveInput;
using LighthouseExtends.UIComponent.InputBlocker;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using YourProduct.Infrastructure; // TextTable
using YourProduct.Input; // InputLayer

namespace YourProduct.Core
{
    public class ProductLifetimeScope : LifetimeScope
    {
        [SerializeField] ProductLifetimeScopeSettings productLifetimeScopeSettings;
        [SerializeField] LHCanvasSceneObject canvasSceneObjectPrefab;
        [SerializeField] LHInputBlocker inputBlockerPrefab;
        [SerializeField] SupportedLanguageSettings supportedLanguageSettings; // Language
        [SerializeField] LanguageFontSettings languageFontSettings; // Font

        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterEntryPoint<ProductEntryPoint>();
            builder.RegisterInstance(productLifetimeScopeSettings);

            // シーンシステム。すべて必須です。
            builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

            // これも必須ですが、この 2 つのクラスにはプロダクトのシーンが必要です。Step 8 で作成し、この 2 行を有効にします。
            // builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            // builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

            // UI カメラ（ICanvasSceneObject）と入力ブロッカー（IInputBlocker）。シーンシステムにはどちらも必要です。
            builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();

            // LHButton が 2 本目の指を無視するようになります。
            builder.RegisterExclusiveInput();

            // Addressable
            builder.Register<AssetManager>(Lifetime.Singleton).AsImplementedInterfaces();

            // InputLayer
            var inputActions = new InputActions();
            builder.RegisterInstance(inputActions);
            builder.RegisterDisposeCallback(_ => inputActions.Dispose());
            builder.Register<IInputLayerController>(container =>
            {
                // シーン遷移中など、入力を止めている間は、レイヤーにも届きません。
                var inputBlocker = container.Resolve<IInputBlocker>();
                return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
            }, Lifetime.Singleton);

            // Language
            builder.RegisterInstance(supportedLanguageSettings);
            builder.Register<SupportedLanguageService>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<LanguageService>(Lifetime.Singleton).AsImplementedInterfaces();

            // Font
            builder.RegisterInstance(languageFontSettings);
            builder.Register<FontService>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterBuildCallback(container => container.Resolve<IFontService>());

            // TextTable
            builder.Register<TextTableLoader>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<TextTableService>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterBuildCallback(container => container.Resolve<ITextTableService>());

            // ScreenStack
            builder.Register<ScreenStackModuleProxy>(Lifetime.Singleton).AsImplementedInterfaces();
        }
    }
}
```

> **FontService と TextTableService に `RegisterBuildCallback` が必要な理由**  
> VContainer のシングルトンはデフォルトで遅延解決されます。FontService と TextTableService は、`ProductEntryPoint` で `SetLanguage` が呼ばれる前に、`ILanguageService` へハンドラを登録しておく必要があります。これを省略すると、最初の言語切り替えが終わった時点でフォントとテキストがまだ読み込まれておらず、UI が正しく表示されません。

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/ProductLifetimeScopeSettings.cs
using UnityEngine;

namespace YourProduct.Core
{
    [CreateAssetMenu(fileName = "ProductLifetimeScopeSettings", menuName = "YourProduct/ProductLifetimeScopeSettings")]
    public class ProductLifetimeScopeSettings : ScriptableObject
    {
    }
}
```

`ProductEntryPoint` は、シーンマネージャーに親スコープを設定し、端末の言語から最初の言語を決めて、アプリを起動します。

```csharp
// Assets/YourProduct/Runtime/Scripts/Core/ProductEntryPoint.cs
using System.Linq; // Language
using System.Threading;
using Cysharp.Threading.Tasks;
using Lighthouse.Scene;
using LighthouseExtends.Language; // Language
using UnityEngine; // Language
using VContainer;
using VContainer.Unity;

namespace YourProduct.Core
{
    public class ProductEntryPoint : IAsyncStartable
    {
        readonly ProductLifetimeScope productLifetimeScope;
        readonly IMainSceneManager mainSceneManager;
        readonly IModuleSceneManager moduleSceneManager;
        readonly IApplicationLauncher applicationLauncher;
        readonly ILanguageService languageService; // Language
        readonly ISupportedLanguageService supportedLanguageService; // Language

        [Inject]
        public ProductEntryPoint(
            ProductLifetimeScope productLifetimeScope,
            IMainSceneManager mainSceneManager,
            IModuleSceneManager moduleSceneManager,
            ILanguageService languageService, // Language
            ISupportedLanguageService supportedLanguageService, // Language
            IApplicationLauncher applicationLauncher)
        {
            this.productLifetimeScope = productLifetimeScope;
            this.mainSceneManager = mainSceneManager;
            this.moduleSceneManager = moduleSceneManager;
            this.applicationLauncher = applicationLauncher;
            this.languageService = languageService; // Language
            this.supportedLanguageService = supportedLanguageService; // Language
        }

        // Language: 端末の言語。対応していない言語の場合はデフォルトの言語。
        string GetFirstLanguage()
        {
            var language = Application.systemLanguage switch
            {
                SystemLanguage.Japanese => "ja",
                SystemLanguage.ChineseSimplified => "zh",
                SystemLanguage.ChineseTraditional => "zh",
                SystemLanguage.Korean => "ko",
                _ => "en",
            };
            return supportedLanguageService.SupportedLanguages.Contains(language) ? language : supportedLanguageService.DefaultLanguage;
        }

        public async UniTask StartAsync(CancellationToken cancellation)
        {
            // 各シーンの LifetimeScope は、このスコープの子になります。
            mainSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));
            moduleSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));

            await languageService.SetLanguage(GetFirstLanguage(), cancellation); // Language

            await applicationLauncher.Launch(cancellation);
        }
    }
}
```

### 4-4. InputBlocker Prefab の作成

Lighthouse は、シーン遷移中の入力をこの Prefab で止めます。`StaticResources/LighthouseImplement` に `InputBlocker.prefab` を作成します。

```
InputBlocker             LHInputBlocker
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
    └── Blocker          LHRaycastTargetObject   （オフにしておく）
```

| コンポーネント | フィールド | 値 |
|---|---|---|
| Canvas | Render Mode | Screen Space - Camera。**Render Camera** は空のままにします。UI カメラは実行時に設定されます |
| Blocker | Rect Transform | Canvas 全体に広げます（アンカーは 0〜1、オフセットはすべて 0） |
| LHInputBlocker | Blocker Canvas | `Canvas` |
| LHInputBlocker | System Block Sorting Order | `10000` |
| LHInputBlocker | Block Sorting Order | `1000` |
| LHInputBlocker | Blocker Object | `Blocker` |

シーンの Canvas の **Order in Layer** は、`1000` より小さくしてください。システムダイアログは 2 つの値の間に置きます（[Step 9](./step9.md)）。

### 4-5. 残りのアセットの作成

`StaticResources/LifetimeScope` に次のアセットを作成します。

1. `ProductLifetimeScopeSettings.asset`: **Assets > Create > YourProduct > ProductLifetimeScopeSettings** から作成します。
2. `SupportedLanguageSettings.asset`（Language）: **Assets > Create > Lighthouse > Language > Supported Language Settings** から作成します。**Supported Languages** に `en` と `ja` を、**Default Language** に `en` を設定します。
3. `LanguageFontSettings.asset`（Font）: **Assets > Create > Lighthouse > Font > Language Font Settings** から作成します。フォントを登録していない言語では、テキストは自分に設定されたフォントのまま表示されます。TextMesh Pro の標準フォントには日本語の文字がないので、`ja` には登録が必要です。**Window > TextMeshPro > Import TMP Essential Resources** で TMP Essential Resources をインポートし、日本語の文字を持つフォントファイルを選択して、**Assets > Create > TextMeshPro > Font Asset > SDF** でフォントアセットを作成し、設定してください。
4. `ProductLifetimeScope.prefab`: `ProductLifetimeScope` コンポーネントを付けた GameObject です。上のアセットと、`CanvasSceneObject.prefab`、`InputBlocker.prefab` を各フィールドに設定します。
5. `RootLifetimeScopeData.asset`: **Assets > Create > YourProduct > RootLifetimeScopeSettings** から作成します。**Product Lifetime Scope Prefab** に `ProductLifetimeScope.prefab` を設定します。
6. `RootLifetimeScope.prefab`: `RootLifetimeScope` コンポーネントを付けた GameObject です。**Root Lifetime Scope Settings** に `RootLifetimeScopeData.asset` を設定します。
7. `VContainerSettings.asset`: **Assets > Create > VContainer > VContainer Settings** から作成します。**Root Lifetime Scope** に `RootLifetimeScope.prefab` を設定します。

> `VContainerSettings.asset` をメニューから作成すると、**Project Settings > Player > Preloaded Assets** にも追加されます。VContainer はこの一覧からしか設定を見つけられません。アプリを起動できるのは、[Step 8](./step8.md) が終わってからです。その時に起動しなければ、この一覧に入っているかを確認してください。
