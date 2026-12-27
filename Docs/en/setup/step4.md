# Step 4: VContainer LifetimeScope Implementation

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Scene LifetimeScope and base class implementation](./step8.md)
- [Step 9: Dialogs (ScreenStack)](./step9.md)

---

The Lighthouse scene system works in conjunction with VContainer DI scopes.  
The scripts, Prefabs, and ScriptableObjects of this step create these scopes when the app starts.

> VContainer basics: [https://vcontainer.hadashikick.jp](https://vcontainer.hadashikick.jp)

### 4-1. Files of This Step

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
│       └── InputActions.cs                    (generated, InputLayer)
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
        ├── CanvasSceneObject.prefab           (step 1)
        └── InputBlocker.prefab
```

| Script | Role |
|---|---|
| `RootLifetimeScope` | Root scope for the entire app. VContainer creates it when the app starts |
| `RootLifetimeScopeSettings` | ScriptableObject holding a Prefab reference to `ProductLifetimeScope` |
| `RootEntryPoint` | `IStartable`. Instantiates the `ProductLifetimeScope` Prefab as a child scope on startup |
| `ProductLifetimeScope` | Registers all Lighthouse services and product-specific services |
| `ProductLifetimeScopeSettings` | ScriptableObject holding product-specific settings. Add fields as needed |
| `ProductEntryPoint` | `IAsyncStartable`. Sets the parent scope on the scene managers, initializes the language, and starts the app |

### 4-2. Create the Input Actions

> Skip this section if you are not using InputLayer.

1. Create **Assets > Create > Input Actions** with the name `InputActions` in `StaticResources/InputActions`.
2. Open it, add an action map `Scene` with a **Button** action `Back`, bind the action to **Escape [Keyboard]** (this is also the back button of Android), and save the asset.
3. Select the asset. In the Inspector turn on **Generate C# Class**, set the following fields, and press **Apply**.

| Field | Value |
|---|---|
| C# Class File | `Assets/YourProduct/Runtime/Scripts/Input/InputActions.cs` |
| C# Class Name | `InputActions` |
| C# Class Namespace | `YourProduct.Input` |

### 4-3. Create the Scripts

> **Note:** VContainer writes an empty class into a new file whose name ends with `LifetimeScope.cs` when Unity imports it for the first time.  
> Create such a file in Unity first and paste the code afterwards. If you create it outside of Unity, check its content after the import.

#### Root scope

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

#### Product scope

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

            // The scene system. All of these are required.
            builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

            // Required as well, but these two classes need the scenes of your product. Step 8 creates them and turns on these lines.
            // builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            // builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

            // The UI camera (ICanvasSceneObject) and the input blocker (IInputBlocker). The scene system requires both.
            builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();

            // Makes LHButton ignore a second finger.
            builder.RegisterExclusiveInput();

            // Addressable
            builder.Register<AssetManager>(Lifetime.Singleton).AsImplementedInterfaces();

            // InputLayer
            var inputActions = new InputActions();
            builder.RegisterInstance(inputActions);
            builder.RegisterDisposeCallback(_ => inputActions.Dispose());
            builder.Register<IInputLayerController>(container =>
            {
                // The layers receive no input while it is blocked, for example during a scene transition.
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

> **Why `RegisterBuildCallback` for FontService and TextTableService?**  
> VContainer resolves singletons lazily by default. FontService and TextTableService must register their change handlers with `ILanguageService` *before* `SetLanguage` is called in `ProductEntryPoint`. Without this, the first language switch would complete before fonts or text tables are loaded, leaving the UI in an incorrect state.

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

`ProductEntryPoint` sets the parent scope on the scene managers, chooses the first language from the device, and starts the app.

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

        // Language: the language of the device, or the default when it is not supported.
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
            // The LifetimeScope of every scene becomes a child of this scope.
            mainSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));
            moduleSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));

            await languageService.SetLanguage(GetFirstLanguage(), cancellation); // Language

            await applicationLauncher.Launch(cancellation);
        }
    }
}
```

### 4-4. Create the InputBlocker Prefab

Lighthouse blocks the input during scene transitions with this Prefab. Create `InputBlocker.prefab` in `StaticResources/LighthouseImplement`:

```
InputBlocker             LHInputBlocker
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
    └── Blocker          LHRaycastTargetObject   (turned off)
```

| Component | Field | Value |
|---|---|---|
| Canvas | Render Mode | Screen Space - Camera. Leave **Render Camera** empty, the UI camera is set at runtime |
| Blocker | Rect Transform | Stretched over the whole Canvas (anchors 0 to 1, all offsets 0) |
| LHInputBlocker | Blocker Canvas | `Canvas` |
| LHInputBlocker | System Block Sorting Order | `10000` |
| LHInputBlocker | Block Sorting Order | `1000` |
| LHInputBlocker | Blocker Object | `Blocker` |

The Canvases of your scenes need a lower **Order in Layer** than `1000`. System dialogs lie between the two values ([step 9](./step9.md)).

### 4-5. Create the Remaining Assets

Create these assets in `StaticResources/LifetimeScope`:

1. `ProductLifetimeScopeSettings.asset` with **Assets > Create > YourProduct > ProductLifetimeScopeSettings**.
2. `SupportedLanguageSettings.asset` with **Assets > Create > Lighthouse > Language > Supported Language Settings** (Language). Set **Supported Languages** to `en` and `ja`, and **Default Language** to `en`.
3. `LanguageFontSettings.asset` with **Assets > Create > Lighthouse > Font > Language Font Settings** (Font). While it has no font for a language, texts keep the font that is set on them. The default font of TextMesh Pro has no Japanese characters, so `ja` needs an entry here: import the TMP Essential Resources with **Window > TextMeshPro > Import TMP Essential Resources**, select a font file that has Japanese characters, create a font asset with **Assets > Create > TextMeshPro > Font Asset > SDF**, and assign it.
4. `ProductLifetimeScope.prefab`, a GameObject with the `ProductLifetimeScope` component. Assign the assets above, `CanvasSceneObject.prefab` and `InputBlocker.prefab` to its fields.
5. `RootLifetimeScopeData.asset` with **Assets > Create > YourProduct > RootLifetimeScopeSettings**. Assign `ProductLifetimeScope.prefab` to **Product Lifetime Scope Prefab**.
6. `RootLifetimeScope.prefab`, a GameObject with the `RootLifetimeScope` component. Assign `RootLifetimeScopeData.asset` to **Root Lifetime Scope Settings**.
7. `VContainerSettings.asset` with **Assets > Create > VContainer > VContainer Settings**. Assign `RootLifetimeScope.prefab` to **Root Lifetime Scope**.

> Creating `VContainerSettings.asset` from the menu also adds it to **Project Settings > Player > Preloaded Assets**. VContainer finds it only there. The app can start after [step 8](./step8.md). If it does not start then, check that the asset is in this list.
