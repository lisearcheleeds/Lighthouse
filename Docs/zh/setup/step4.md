# Step 4: VContainer LifetimeScope 实现

## 设置指南 — 目录

- [Step 1: 生成设置资源](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及启动流程](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./step8.md)
- [Step 9: 对话框（ScreenStack）](./step9.md)

---

Lighthouse 的场景系统与 VContainer DI 作用域协同工作。  
本步骤中创建的脚本、Prefab 和 ScriptableObject 会在应用启动时创建这些作用域。

> VContainer 基本用法：[https://vcontainer.hadashikick.jp](https://vcontainer.hadashikick.jp)

### 4-1. 本步骤创建的文件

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
│       └── InputActions.cs                    （自动生成，InputLayer）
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

| 脚本 | 职责 |
|---|---|
| `RootLifetimeScope` | 整个应用的根作用域。应用启动时由 VContainer 创建 |
| `RootLifetimeScopeSettings` | 持有 `ProductLifetimeScope` Prefab 引用的 ScriptableObject |
| `RootEntryPoint` | `IStartable`。启动时将 `ProductLifetimeScope` Prefab 实例化为子作用域 |
| `ProductLifetimeScope` | 注册所有 Lighthouse 服务和产品专属服务 |
| `ProductLifetimeScopeSettings` | 保存产品专属设置的 ScriptableObject。按需添加字段 |
| `ProductEntryPoint` | `IAsyncStartable`。为场景管理器设置父作用域、初始化语言、启动应用 |

### 4-2. 创建 Input Actions

> 不使用 InputLayer 时，可跳过本节。

1. 在 `StaticResources/InputActions` 中选择 **Assets > Create > Input Actions**，创建名为 `InputActions` 的资源。
2. 打开它，添加操作映射（Action Map）`Scene`，并在其中添加 **Button** 类型的操作（Action）`Back`。将 `Back` 绑定到 **Escape [Keyboard]**（这也对应 Android 的返回键），然后保存资源。
3. 选中该资源。在 Inspector 中启用 **Generate C# Class**，设置以下字段后点击 **Apply**。

| 字段 | 值 |
|---|---|
| C# Class File | `Assets/YourProduct/Runtime/Scripts/Input/InputActions.cs` |
| C# Class Name | `InputActions` |
| C# Class Namespace | `YourProduct.Input` |

### 4-3. 创建脚本

> **注意：** 对于名称以 `LifetimeScope.cs` 结尾的新文件，当 Unity 首次导入时，VContainer 会把它改写为一个空的类。  
> 请先在 Unity 中创建文件，然后再粘贴代码。如果是在 Unity 之外创建的，请在导入之后检查文件的内容。

#### 根作用域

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

#### 产品作用域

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

            // 场景系统。全部都是必需的。
            builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

            // 这些同样是必需的，但这两个类需要产品的场景。在 Step 8 中创建它们，并启用这两行。
            // builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
            // builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

            // UI 摄像机（ICanvasSceneObject）和输入屏蔽器（IInputBlocker）。场景系统需要这两者。
            builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton)
                .DontDestroyOnLoad().AsImplementedInterfaces();

            // 使 LHButton 忽略第二根手指。
            builder.RegisterExclusiveInput();

            // Addressable
            builder.Register<AssetManager>(Lifetime.Singleton).AsImplementedInterfaces();

            // InputLayer
            var inputActions = new InputActions();
            builder.RegisterInstance(inputActions);
            builder.RegisterDisposeCallback(_ => inputActions.Dispose());
            builder.Register<IInputLayerController>(container =>
            {
                // 在屏蔽输入期间（例如场景跳转中），层也不会收到输入。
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

> **为什么 FontService 和 TextTableService 需要 `RegisterBuildCallback`？**  
> VContainer 的单例默认延迟解析。FontService 和 TextTableService 必须在 `ProductEntryPoint` 调用 `SetLanguage` 之前，向 `ILanguageService` 注册处理器。若省略此步骤，首次语言切换完成时字体和文本尚未加载，UI 将无法正确显示。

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

`ProductEntryPoint` 为场景管理器设置父作用域，根据设备的语言决定初始语言，然后启动应用。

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

        // Language: 设备的语言。如果不支持该语言，则使用默认语言。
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
            // 每个场景的 LifetimeScope 都会成为此作用域的子作用域。
            mainSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));
            moduleSceneManager.SetEnqueueParentLifetimeScope(() => LifetimeScope.EnqueueParent(productLifetimeScope));

            await languageService.SetLanguage(GetFirstLanguage(), cancellation); // Language

            await applicationLauncher.Launch(cancellation);
        }
    }
}
```

### 4-4. 创建 InputBlocker Prefab

Lighthouse 通过这个 Prefab 在场景跳转期间屏蔽输入。在 `StaticResources/LighthouseImplement` 中创建 `InputBlocker.prefab`：

```
InputBlocker             LHInputBlocker
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
    └── Blocker          LHRaycastTargetObject   （保持关闭）
```

| 组件 | 字段 | 值 |
|---|---|---|
| Canvas | Render Mode | Screen Space - Camera。**Render Camera** 保持为空，UI 摄像机会在运行时设置 |
| Blocker | Rect Transform | 拉伸到整个 Canvas（锚点为 0 到 1，偏移全部为 0） |
| LHInputBlocker | Blocker Canvas | `Canvas` |
| LHInputBlocker | System Block Sorting Order | `10000` |
| LHInputBlocker | Block Sorting Order | `1000` |
| LHInputBlocker | Blocker Object | `Blocker` |

场景中 Canvas 的 **Order in Layer** 必须小于 `1000`。系统对话框位于这两个值之间（[Step 9](./step9.md)）。

### 4-5. 创建其余资源

在 `StaticResources/LifetimeScope` 中创建以下资源：

1. `ProductLifetimeScopeSettings.asset`：通过 **Assets > Create > YourProduct > ProductLifetimeScopeSettings** 创建。
2. `SupportedLanguageSettings.asset`（Language）：通过 **Assets > Create > Lighthouse > Language > Supported Language Settings** 创建。将 **Supported Languages** 设为 `en` 和 `ja`，将 **Default Language** 设为 `en`。
3. `LanguageFontSettings.asset`（Font）：通过 **Assets > Create > Lighthouse > Font > Language Font Settings** 创建。对于没有登记字体的语言，文本会保持自身设置的字体。TextMesh Pro 的默认字体不包含日文字符，因此需要在这里为 `ja` 添加条目：通过 **Window > TextMeshPro > Import TMP Essential Resources** 导入 TMP Essential Resources，选中包含日文字符的字体文件，通过 **Assets > Create > TextMeshPro > Font Asset > SDF** 创建字体资源，然后将其指定给该条目。
4. `ProductLifetimeScope.prefab`：带有 `ProductLifetimeScope` 组件的 GameObject。将上面的资源、`CanvasSceneObject.prefab` 和 `InputBlocker.prefab` 设置到各个字段。
5. `RootLifetimeScopeData.asset`：通过 **Assets > Create > YourProduct > RootLifetimeScopeSettings** 创建。将 `ProductLifetimeScope.prefab` 设置到 **Product Lifetime Scope Prefab**。
6. `RootLifetimeScope.prefab`：带有 `RootLifetimeScope` 组件的 GameObject。将 `RootLifetimeScopeData.asset` 设置到 **Root Lifetime Scope Settings**。
7. `VContainerSettings.asset`：通过 **Assets > Create > VContainer > VContainer Settings** 创建。将 `RootLifetimeScope.prefab` 设置到 **Root Lifetime Scope**。

> 从菜单创建 `VContainerSettings.asset` 时，它也会被添加到 **Project Settings > Player > Preloaded Assets**。VContainer 只能从这个列表中找到该设置。完成 [Step 8](./step8.md) 之后，应用才能启动。如果届时无法启动，请确认该资源是否在列表中。
