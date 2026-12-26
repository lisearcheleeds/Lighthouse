# Step 4: VContainer LifetimeScope 구현

## 세팅 가이드 — 목차

- [Step 1: 설정 에셋 생성](./step1.md)
- [Step 2: ScreenStack 설정](./step2.md)
- [Step 3: TextTable 설정](./step3.md)
- [Step 4: VContainer LifetimeScope 구현](./step4.md)
- [Step 5: Launcher 씬 및 시작 처리](./step5.md)
- [Step 6: 씬 파일 생성 및 Build Settings 등록](./step6.md)
- [Step 7: 씬 스크립트 생성](./step7.md)
- [Step 8: 씬 LifetimeScope 및 기반 클래스 구현](./step8.md)
- [Step 9: 다이얼로그 (ScreenStack)](./step9.md)

---

Lighthouse 씬 시스템은 VContainer DI 스코프와 연동하여 동작합니다.  
이 단계에서 만드는 스크립트, Prefab, ScriptableObject가 앱이 시작될 때 이 스코프를 만듭니다.

> VContainer 기본 사용법: [https://vcontainer.hadashikick.jp](https://vcontainer.hadashikick.jp)

### 4-1. 이 단계에서 만드는 파일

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
│       └── InputActions.cs                    (자동 생성, InputLayer)
└── StaticResources/
    ├── InputActions/
    │   └── InputActions.inputactions          (InputLayer)
    ├── LifetimeScope/
    │   ├── RootLifetimeScope.prefab
    │   ├── RootLifetimeScopeData.asset
    │   ├── ProductLifetimeScope.prefab
    │   ├── ProductLifetimeScopeSettings.asset
    │   ├── SupportedLanguageSettings.asset    (Language)
    │   ├── LanguageFontSettings.asset         (Font)
    │   └── VContainerSettings.asset
    └── LighthouseImplement/
        ├── CanvasSceneObject.prefab           (Step 1)
        └── InputBlocker.prefab
```

| 스크립트 | 역할 |
|---|---|
| `RootLifetimeScope` | 앱 전체의 루트 스코프. 앱이 시작될 때 VContainer가 만든다 |
| `RootLifetimeScopeSettings` | `ProductLifetimeScope` Prefab 참조를 가지는 ScriptableObject |
| `RootEntryPoint` | `IStartable`. 시작 시 `ProductLifetimeScope` Prefab을 자식 스코프로 인스턴스화한다 |
| `ProductLifetimeScope` | Lighthouse 서비스와 프로덕트 고유 서비스를 모두 등록한다 |
| `ProductLifetimeScopeSettings` | 프로덕트 고유 설정을 보관하는 ScriptableObject. 필요에 따라 필드를 추가한다 |
| `ProductEntryPoint` | `IAsyncStartable`. 씬 매니저에 부모 스코프 설정, 언어 초기화, 앱 시작을 수행한다 |

### 4-2. Input Actions 생성

> InputLayer를 사용하지 않는 경우 이 절을 건너뛰세요.

1. `StaticResources/InputActions`에서 **Assets > Create > Input Actions** 를 선택하여 `InputActions`라는 이름의 에셋을 생성합니다.
2. 에셋을 열어 액션 맵 `Scene`과 그 안에 **Button** 타입의 액션 `Back`을 추가합니다. `Back`에는 **Escape [Keyboard]** 를 바인딩하고(Android의 뒤로 가기 버튼도 이 키로 인식됩니다) 에셋을 저장합니다.
3. 에셋을 선택합니다. Inspector에서 **Generate C# Class** 를 켜고 다음 항목을 설정한 뒤 **Apply** 를 누릅니다.

| 필드 | 값 |
|---|---|
| C# Class File | `Assets/YourProduct/Runtime/Scripts/Input/InputActions.cs` |
| C# Class Name | `InputActions` |
| C# Class Namespace | `YourProduct.Input` |

### 4-3. 스크립트 작성

> **주의:** 이름이 `LifetimeScope.cs`로 끝나는 새 파일은 Unity가 처음 임포트할 때 VContainer가 빈 클래스로 바꿔 씁니다.  
> 먼저 Unity에서 파일을 만들고 그다음에 코드를 붙여 넣으세요. Unity 밖에서 만든 경우에는 임포트된 후에 내용을 확인하세요.

#### 루트 스코프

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

#### 프로덕트 스코프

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

            // 씬 시스템. 모두 필수입니다.
            builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

            // 이것도 필수이지만, 이 두 클래스에는 프로덕트의 씬이 필요합니다. Step 8에서 만들고 이 두 줄을 활성화합니다.
            // builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            // builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

            // UI 카메라(ICanvasSceneObject)와 입력 차단기(IInputBlocker). 씬 시스템에는 둘 다 필요합니다.
            builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();

            // LHButton이 두 번째 손가락을 무시하게 합니다.
            builder.RegisterExclusiveInput();

            // Addressable
            builder.Register<AssetManager>(Lifetime.Singleton).AsImplementedInterfaces();

            // InputLayer
            var inputActions = new InputActions();
            builder.RegisterInstance(inputActions);
            builder.RegisterDisposeCallback(_ => inputActions.Dispose());
            builder.Register<IInputLayerController>(container =>
            {
                // 씬 전환 중처럼 입력이 차단된 동안에는 레이어에도 전달되지 않습니다.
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

> **FontService와 TextTableService에 `RegisterBuildCallback`이 필요한 이유**  
> VContainer는 기본적으로 싱글턴을 처음 Resolve할 때 생성합니다. FontService와 TextTableService는 `ProductEntryPoint`에서 `SetLanguage`가 호출되기 전에 `ILanguageService`에 핸들러를 등록해 두어야 합니다. 이를 생략하면 첫 번째 언어 전환이 끝난 시점에 폰트와 텍스트가 아직 로드되지 않아 UI가 올바르게 표시되지 않습니다.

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

`ProductEntryPoint`는 씬 매니저에 부모 스코프를 설정하고, 단말기의 언어를 바탕으로 처음 사용할 언어를 정한 다음 앱을 시작합니다.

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

        // Language: 단말기의 언어. 지원하지 않는 언어이면 기본 언어.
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
            // 각 씬의 LifetimeScope는 이 스코프의 자식이 됩니다.
            mainSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));
            moduleSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));

            await languageService.SetLanguage(GetFirstLanguage(), cancellation); // Language

            await applicationLauncher.Launch(cancellation);
        }
    }
}
```

### 4-4. InputBlocker Prefab 생성

Lighthouse는 씬 전환 중의 입력을 이 Prefab으로 막습니다. `StaticResources/LighthouseImplement`에 `InputBlocker.prefab`을 만듭니다:

```
InputBlocker             LHInputBlocker
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
    └── Blocker          LHRaycastTargetObject   (꺼 둔다)
```

| 컴포넌트 | 필드 | 값 |
|---|---|---|
| Canvas | Render Mode | Screen Space - Camera. **Render Camera** 는 비워 둡니다. UI 카메라는 런타임에 설정됩니다 |
| Blocker | Rect Transform | Canvas 전체로 늘립니다 (앵커는 0~1, 오프셋은 모두 0) |
| LHInputBlocker | Blocker Canvas | `Canvas` |
| LHInputBlocker | System Block Sorting Order | `10000` |
| LHInputBlocker | Block Sorting Order | `1000` |
| LHInputBlocker | Blocker Object | `Blocker` |

씬의 Canvas의 **Order in Layer** 는 `1000`보다 작아야 합니다. 시스템 다이얼로그는 두 값 사이에 둡니다([Step 9](./step9.md)).

### 4-5. 나머지 에셋 생성

`StaticResources/LifetimeScope`에 다음 에셋을 만듭니다:

1. `ProductLifetimeScopeSettings.asset`: **Assets > Create > YourProduct > ProductLifetimeScopeSettings** 에서 생성합니다.
2. `SupportedLanguageSettings.asset` (Language): **Assets > Create > Lighthouse > Language > Supported Language Settings** 에서 생성합니다. **Supported Languages** 에 `en`과 `ja`를, **Default Language** 에 `en`을 설정합니다.
3. `LanguageFontSettings.asset` (Font): **Assets > Create > Lighthouse > Font > Language Font Settings** 에서 생성합니다. 폰트를 등록하지 않은 언어에서는 텍스트가 자신에게 설정된 폰트를 그대로 사용합니다. TextMesh Pro의 기본 폰트에는 일본어 문자가 없으므로 `ja`에는 등록이 필요합니다. **Window > TextMeshPro > Import TMP Essential Resources** 로 TMP Essential Resources를 임포트하고, 일본어 문자가 있는 폰트 파일을 선택하여 **Assets > Create > TextMeshPro > Font Asset > SDF** 로 폰트 에셋을 만든 다음 설정하세요.
4. `ProductLifetimeScope.prefab`: `ProductLifetimeScope` 컴포넌트를 붙인 GameObject입니다. 위의 에셋과 `CanvasSceneObject.prefab`, `InputBlocker.prefab`을 각 필드에 설정합니다.
5. `RootLifetimeScopeData.asset`: **Assets > Create > YourProduct > RootLifetimeScopeSettings** 에서 생성합니다. **Product Lifetime Scope Prefab** 에 `ProductLifetimeScope.prefab`을 설정합니다.
6. `RootLifetimeScope.prefab`: `RootLifetimeScope` 컴포넌트를 붙인 GameObject입니다. **Root Lifetime Scope Settings** 에 `RootLifetimeScopeData.asset`을 설정합니다.
7. `VContainerSettings.asset`: **Assets > Create > VContainer > VContainer Settings** 에서 생성합니다. **Root Lifetime Scope** 에 `RootLifetimeScope.prefab`을 설정합니다.

> `VContainerSettings.asset`을 메뉴에서 생성하면 **Project Settings > Player > Preloaded Assets** 에도 추가됩니다. VContainer는 이 목록에서만 설정을 찾을 수 있습니다. 앱은 [Step 8](./step8.md)을 마친 뒤에 시작할 수 있습니다. 그때 시작되지 않으면 이 목록에 들어 있는지 확인하세요.
