# Step 9: Dialogs (ScreenStack)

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

> Skip this step if you are not using ScreenStack.

Dialogs live in a module scene of their own. It holds the Canvases of the dialogs and the scope that creates them. This step builds this scene and a first dialog with the name `Message`.

### 9-1. Create the Scene File

Create a scene from the **Empty** template, save it as `Assets/YourProduct/Runtime/Scene/ModuleScene/ScreenStack/ScreenStack.unity`, and add it to the scene list ([step 6](./step6.md)).

### 9-2. Generate the First Dialog

Open **Lighthouse > Generate > Open ScreenStack scripts generator**, enter `Message` as **Name**, leave the other fields at their defaults, and press **Generate**.

| File in `View/Dialog/Message/` | Role |
|---|---|
| `MessageData.cs` | The data that opens the dialog. Add properties for what the dialog has to show |
| `MessageDialog.cs` | The component of the dialog Prefab |
| `MessagePresenter.cs` | The logic of the dialog |
| `MessageView.cs` | The references to the UI of the dialog |

After the compilation, `ScreenStackEntityFactory.g.cs` appears in the `LighthouseGenerated` folder. It connects every data class with its dialog and is updated after each compilation. The next section needs it, so generate the dialog first.

### 9-3. Scripts of the Module Scene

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

`IScreenStackInstanceFactory` creates the GameObject of a dialog. The address is the name of the dialog class:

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

                // ScreenStackEntityFactory injects the dependencies, so a plain Instantiate is enough.
                var instance = Object.Instantiate(prefab.Asset);

                // The Prefab is released when the dialog is destroyed.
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

Without the Addressable package, load the dialogs in another way, for example from a `Resources` folder:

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

            // ScreenStackEntityFactory injects the dependencies, so a plain Instantiate is enough.
            return Object.Instantiate((GameObject)prefab).GetComponent<TScreenStack>();
        }
    }
}
```

The scope registers the scene and the factories:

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
            // Registers the scene, the Canvas controller and the services of ScreenStack.
            base.Configure(builder);

            builder.Register<ScreenStackInstanceFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ScreenStackEntityFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(backgroundInputBlockerPrefab, Lifetime.Singleton).AsImplementedInterfaces();
        }
    }
}
```

> As in [step 4](./step4.md#4-3-create-the-scripts), VContainer empties a new `*LifetimeScope.cs` when it is imported. Check the content of this file.

### 9-4. Build the Module Scene

The input behind the top dialog is blocked by a Prefab. Create `ScreenStackBackgroundInputBlocker.prefab` in `StaticResources/LighthouseImplement`: a UI object with `LHRaycastTargetObject` and `ScreenStackBackgroundInputBlocker`. Assign its `LHRaycastTargetObject` to **Raycast Target Object**.

Then open `ScreenStack.unity` and create these objects:

```
ScreenStackModuleScene   ScreenStackModuleScene, ScreenStackLifetimeScope, ScreenStackCanvasController,
│                        Canvas Group, SceneCanvasInitializer
├── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
└── SystemCanvas         Canvas, Canvas Scaler, Graphic Raycaster
```

| Component | Field | Value |
|---|---|---|
| Canvas of `Canvas` | Order in Layer | `600`. In front of the main scenes, behind the input blocker (`1000`) |
| Canvas of `SystemCanvas` | Order in Layer | `1100`. In front of the input blocker, so that system dialogs work during a transition |
| ScreenStackModuleScene | Canvas Group, Canvas Initializer | The components of the same GameObject |
| ScreenStackLifetimeScope | Screen Stack Module Scene Base | `ScreenStackModuleScene` |
| ScreenStackLifetimeScope | Screen Stack Canvas Controller | The component of the same GameObject |
| ScreenStackLifetimeScope | Background Input Blocker Prefab | `ScreenStackBackgroundInputBlocker.prefab` |
| ScreenStackCanvasController | Default Layer Canvas | `Canvas` |
| ScreenStackCanvasController | System Layer Canvas | `SystemCanvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas` and `SystemCanvas` |

As in [step 8](./step8.md#8-1-build-the-scene-objects), delete the EventSystem that Unity adds.

Dialogs should work everywhere, so load this scene with every main scene. In `SceneGroupProvider`, change `RequireModuleSceneIds`:

```csharp
static readonly ModuleSceneId[] RequireModuleSceneIds =
{
    YourProductModuleSceneId.ScreenStack,
};
```

> When the module scene is not loaded, calls to `IScreenStackModule` do nothing. `Enqueue` and `Open` log a warning.

### 9-5. Build the Dialog

Replace the generated view and presenter with:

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

Build the dialog in the `Canvas` of `ScreenStack.unity`, and assign **Message View** of `MessageDialog` and **Close Button** of `MessageView`:

```
MessageDialog            Image, MessageDialog, MessageView
└── CloseButton          Image, LHButton
    └── Label            LHTextMeshPro   (Text Key: DialogClose)
```

Drag it into the folder `Assets/YourProduct/Runtime/AddressableAssets` (without Addressable: `Assets/YourProduct/Runtime/Resources`), so that it becomes `MessageDialog.prefab`. Then delete it from the scene, because a dialog in the scene is always visible.

With Addressable, make the Prefab addressable:

1. Open **Window > Asset Management > Addressables > Groups** and press **Create Addressables Settings** if the project has none.
2. Select the Prefab, turn on **Addressable** in the Inspector, and change the address to `MessageDialog`, the name of the dialog class.

### 9-6. Open the Dialog

Inject `IScreenStackModule` wherever you want to open a dialog. For the home scene, replace the generated files with:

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

Add a button to `Home.unity` in the same way as in [step 8](./step8.md#8-2-add-a-button-to-the-title-scene) (Text Key: `HomeOpenDialog`) and assign it to **Open Dialog Button** of `HomeView`. Save the scene, open `Launcher.unity`, and press Play: the button of the home scene opens the dialog, and the button of the dialog closes it.

### 9-7. Product-Wide Dialog Base Class (Recommended)

> This section uses InputLayer and the classes of [step 8](./step8.md#8-7-product-wide-common-base-class-recommended).

So far the `Back` action still reaches the scene behind the dialog. Give every dialog an input layer of its own:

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

        // The scene behind the dialog receives no input.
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

        // Override to close the dialog with the Back action.
        protected virtual void OnBack()
        {
        }

        public override async UniTask OnEnter(bool isResume)
        {
            await base.OnEnter(isResume);

            currentInputLayer = new DefaultScreenStackInputLayer(inputActions, OnBack);

            // The dialog only uses Back. The priority 1 keeps it above the scene, which has 0, whichever is pushed later.
            inputLayerController.PushLayer(currentInputLayer, new[] { inputActions.Scene.Back }, 1);
        }

        public override async UniTask OnLeave()
        {
            // Still null when OnEnter has failed.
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

For new dialogs, choose `YourProductScreenStackBase` as **Base Class** in the generator window. The generated scripts do not close the dialog, so add `OnBack` and `Close` as in `MessageDialog` and `MessagePresenter`.

To animate dialogs, override `PlayInAnimation`, `PlayOutAnimation` and the reset and end methods in the same base class and forward them to an `LHTransitionAnimator`. The out animation is also what hides a dialog when another one opens in front of it. See [ScreenStackBase Lifecycle](../readme.md#screenstackbase-lifecycle).
