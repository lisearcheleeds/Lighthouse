# Step 9: 对话框（ScreenStack）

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

> 不使用 ScreenStack 时，可跳过此步骤。

对话框位于专用的模块场景中。该场景持有对话框的 Canvas 以及创建对话框的作用域。本步骤创建这个场景和第一个对话框 `Message`。

### 9-1. 创建场景文件

使用 **Empty** 模板创建场景，保存为 `Assets/YourProduct/Runtime/Scene/ModuleScene/ScreenStack/ScreenStack.unity`，并添加到场景列表中（[Step 6](./step6.md)）。

### 9-2. 生成第一个对话框

打开 **Lighthouse > Generate > Open ScreenStack scripts generator**，在 **Name** 中输入 `Message`，其他字段保持默认，然后点击 **Generate**。

| `View/Dialog/Message/` 中的文件 | 职责 |
|---|---|
| `MessageData.cs` | 用于打开对话框的数据。将对话框需要显示的内容添加为属性 |
| `MessageDialog.cs` | 对话框 Prefab 上的组件 |
| `MessagePresenter.cs` | 对话框的逻辑 |
| `MessageView.cs` | 对对话框 UI 的引用 |

编译完成后，`LighthouseGenerated` 文件夹中会出现 `ScreenStackEntityFactory.g.cs`。它将每个数据类与对应的对话框关联起来，并在每次编译后更新。下一节需要用到它，因此请先生成对话框。

### 9-3. 模块场景的脚本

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

`IScreenStackInstanceFactory` 创建对话框的 GameObject。地址就是对话框的类名：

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

                // 依赖由 ScreenStackEntityFactory 注入，因此普通的 Instantiate 就足够了。
                var instance = Object.Instantiate(prefab.Asset);

                // 对话框被销毁时，Prefab 也会被释放。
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

不使用 Addressable 包时，请以其他方式加载对话框。例如，从 `Resources` 文件夹加载：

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

            // 依赖由 ScreenStackEntityFactory 注入，因此普通的 Instantiate 就足够了。
            return Object.Instantiate((GameObject)prefab).GetComponent<TScreenStack>();
        }
    }
}
```

作用域注册场景和工厂：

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
            // 注册场景、Canvas 控制器以及 ScreenStack 的服务。
            base.Configure(builder);

            builder.Register<ScreenStackInstanceFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ScreenStackEntityFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(backgroundInputBlockerPrefab, Lifetime.Singleton).AsImplementedInterfaces();
        }
    }
}
```

> 与 [Step 4](./step4.md#4-3-创建脚本) 相同，VContainer 会在导入时清空新的 `*LifetimeScope.cs`。请检查该文件的内容。

### 9-4. 创建模块场景

最前面的对话框背后的输入由一个 Prefab 屏蔽。在 `StaticResources/LighthouseImplement` 中创建 `ScreenStackBackgroundInputBlocker.prefab`：它是带有 `LHRaycastTargetObject` 和 `ScreenStackBackgroundInputBlocker` 的 UI 对象。将同一对象上的 `LHRaycastTargetObject` 设置到 **Raycast Target Object**。

然后打开 `ScreenStack.unity`，创建以下对象：

```
ScreenStackModuleScene   ScreenStackModuleScene, ScreenStackLifetimeScope, ScreenStackCanvasController,
│                        Canvas Group, SceneCanvasInitializer
├── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
└── SystemCanvas         Canvas, Canvas Scaler, Graphic Raycaster
```

| 组件 | 字段 | 值 |
|---|---|---|
| `Canvas` 的 Canvas | Order in Layer | `600`。显示在主场景前面、输入屏蔽器（`1000`）后面 |
| `SystemCanvas` 的 Canvas | Order in Layer | `1100`。显示在输入屏蔽器前面，因此系统对话框在跳转过程中也可以操作 |
| ScreenStackModuleScene | Canvas Group、Canvas Initializer | 同一 GameObject 上的组件 |
| ScreenStackLifetimeScope | Screen Stack Module Scene Base | `ScreenStackModuleScene` |
| ScreenStackLifetimeScope | Screen Stack Canvas Controller | 同一 GameObject 上的组件 |
| ScreenStackLifetimeScope | Background Input Blocker Prefab | `ScreenStackBackgroundInputBlocker.prefab` |
| ScreenStackCanvasController | Default Layer Canvas | `Canvas` |
| ScreenStackCanvasController | System Layer Canvas | `SystemCanvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas` 和 `SystemCanvas` |

与 [Step 8](./step8.md#8-1-创建场景对象) 相同，请删除 Unity 添加的 EventSystem。

为了在任何画面中都能使用对话框，需要让此场景与所有主场景一起加载。在 `SceneGroupProvider` 中修改 `RequireModuleSceneIds`：

```csharp
static readonly ModuleSceneId[] RequireModuleSceneIds =
{
    YourProductModuleSceneId.ScreenStack,
};
```

> 在该模块场景尚未加载时，调用 `IScreenStackModule` 不会产生任何效果。`Enqueue` 和 `Open` 会输出 Warning。

### 9-5. 创建对话框

将生成的视图和 Presenter 替换为以下内容：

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

在 `ScreenStack.unity` 的 `Canvas` 中创建对话框，并设置 `MessageDialog` 的 **Message View** 和 `MessageView` 的 **Close Button**：

```
MessageDialog            Image, MessageDialog, MessageView
└── CloseButton          Image, LHButton
    └── Label            LHTextMeshPro   （Text Key: DialogClose）
```

将其拖拽到 `Assets/YourProduct/Runtime/AddressableAssets` 文件夹（不使用 Addressable 时为 `Assets/YourProduct/Runtime/Resources`），生成 `MessageDialog.prefab`。然后从场景中删除它，因为留在场景中的对话框会一直显示。

使用 Addressable 时，将该 Prefab 注册到 Addressables：

1. 打开 **Window > Asset Management > Addressables > Groups**。如果项目中还没有设置，请点击 **Create Addressables Settings**。
2. 选中 Prefab，在 Inspector 中启用 **Addressable**，并将地址改为对话框的类名 `MessageDialog`。

### 9-6. 打开对话框

在需要打开对话框的地方注入 `IScreenStackModule`。将主页场景中生成的文件替换为以下内容：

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

按照与 [Step 8](./step8.md#8-2-在标题场景中添加按钮) 相同的方式，在 `Home.unity` 中添加按钮（Text Key: `HomeOpenDialog`），并设置到 `HomeView` 的 **Open Dialog Button**。保存场景，打开 `Launcher.unity`，进入 Play Mode 后，点击主页场景的按钮会打开对话框，点击对话框的按钮会将其关闭。

### 9-7. 产品公共对话框基类（推荐）

> 本节使用 InputLayer 以及 [Step 8](./step8.md#8-7-产品公共基类推荐) 中的类。

到目前为止，`Back` 操作仍会传递到对话框背后的场景。为每个对话框提供专用的 InputLayer：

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

        // 对话框背后的场景不会收到输入。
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

        // 需要通过 Back 操作关闭对话框时重写。
        protected virtual void OnBack()
        {
        }

        public override async UniTask OnEnter(bool isResume)
        {
            await base.OnEnter(isResume);

            currentInputLayer = new DefaultScreenStackInputLayer(inputActions, OnBack);

            // 对话框只使用 Back。它的优先级为 1，因此无论哪一方后推入，都会保持在优先级为 0 的场景之上。
            inputLayerController.PushLayer(currentInputLayer, new[] { inputActions.Scene.Back }, 1);
        }

        public override async UniTask OnLeave()
        {
            // OnEnter 中途失败时，它仍为 null。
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

对于新对话框，请在脚本生成器窗口的 **Base Class** 中选择 `YourProductScreenStackBase`。生成的脚本不包含关闭对话框的逻辑，因此请像 `MessageDialog` 和 `MessagePresenter` 那样添加 `OnBack` 和 `Close`。

要为对话框添加动画，请在同一个基类中重写 `PlayInAnimation`、`PlayOutAnimation` 以及重置和结束的方法，并转发给 `LHTransitionAnimator`。当其他对话框在前面打开时，隐藏对话框也是由 Out 动画完成的。请参阅 [ScreenStackBase 生命周期](../readme.md#screenstackbase-生命周期)。
