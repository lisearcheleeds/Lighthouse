# Step 8: Scene LifetimeScope and Base Class Implementation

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

This step connects the generated scripts with the scenes. At the end of section 8-5 the app runs.

### 8-1. Build the Scene Objects

Each scene (main and module) has its own dedicated `LifetimeScope`.  
The scene's `LifetimeScope` is automatically configured as a child scope of `ProductLifetimeScope`.

Open `Home.unity` and create these objects:

```
HomeScene                HomeScene, HomeLifetimeScope, Canvas Group, SceneCanvasInitializer
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster, HomeView
```

1. Create an empty GameObject **at the root of the scene**. Lighthouse looks for the scene class only on root objects.
2. Add the scene class (`HomeScene`) and the scope (`HomeLifetimeScope`). The Canvas Group and the `SceneCanvasInitializer` are added together with the scene class.
3. Create **GameObject > UI (Canvas) > Canvas** as its child. Delete the EventSystem that Unity adds to the scene: the app uses the one in `CanvasSceneObject.prefab`.
4. Add the view (`HomeView`) to the Canvas.
5. Assign the fields:

| Component | Field | Value |
|---|---|---|
| HomeScene | Canvas Group, Canvas Initializer | The components of the same GameObject |
| HomeLifetimeScope | Home Scene | `HomeScene` |
| HomeLifetimeScope | Home View | `Canvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`. A Canvas that is not in this list is not shown by the UI camera |

Do the same in `Title.unity` with the scripts of `Title`, and in `Background.unity` with `BackgroundModuleScene`, `BackgroundLifetimeScope` and `BackgroundView`.  
In `Background.unity`, set **Order in Layer** of the Canvas to `-100`, so that it lies behind the main scenes, and add an Image that fills the Canvas. The field is called **Sort Order** while the Render Mode is **Screen Space - Overlay**.

Save the scenes. The app loads them from their files, so a change that is not saved is missing in Play Mode.

### 8-2. Add a Button to the Title Scene

The view holds the button, and the presenter decides what it does. Replace the generated files with:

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

Then add the button to the Canvas of `Title.unity` and assign it to **Start Button** of `TitleView`:

```
Canvas
└── StartButton          Image, LHButton
    └── Label            LHTextMeshPro   (Text Key: TitleStart)
```

> `LHTextMeshPro` shows the text of the key in the current language. Without the TextMeshPro package, use **Text - TextMeshPro** and write the text yourself.  
> Import the TMP Essential Resources when Unity asks for them. Images and texts are both white at first, so change the color of one of them.

### 8-3. SceneGroupProvider Implementation

`ISceneGroupProvider` defines which module scenes belong to a main scene, and which main scenes are loaded together as a `SceneGroup`.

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
        // Module scenes that always accompany every scene
        static readonly ModuleSceneId[] RequireModuleSceneIds =
        {
        };

        // Module scenes of a single main scene. Main scenes without an entry have none.
        static readonly IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap =
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { YourProductMainSceneId.Home, new[] { YourProductModuleSceneId.Background } },
            };

        // Definition of main scene groups to cache simultaneously
        static readonly MainSceneId[][] MainSceneGroupList =
        {
            new[] { YourProductMainSceneId.Title },
            new[] { YourProductMainSceneId.Home },
        };

        static readonly SceneGroup[] SceneGroupList = CreateSceneGroups();

        // Returns null for a scene that is in no group. Lighthouse reports this with the name of the scene.
        SceneGroup ISceneGroupProvider.GetSceneGroup(MainSceneId mainSceneId)
        {
            return SceneGroupList.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        static SceneGroup[] CreateSceneGroups()
        {
#if UNITY_EDITOR
            // Detect scenes assigned to more than one group at edit time.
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

> The `MainSceneGroupList` definition determines the scene caching strategy.  
> Scenes in the same group are loaded and cached simultaneously. A scene must appear in exactly one group — the editor-mode duplicate check catches misconfiguration early.

Add every new main scene to `MainSceneGroupList`, and to `SceneModuleMap` if it has module scenes of its own.

### 8-4. LaunchProcess Implementation

`IApplicationLaunchProcess` ([step 5](./step5.md)) names the first scene:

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
            // one-time initialization (cache building, etc.)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
        {
            // per-launch initialization (master data loading, etc.)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
        {
            // cleanup before rebooting (disconnecting from the server, discarding game state, etc.); called after the scene on screen has been saved
            return UniTask.CompletedTask;
        }

        TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
        {
            return new TitleScene.TitleTransitionData();
        }
    }
}
```

Now remove the comment marks of these two lines in `ProductLifetimeScope`:

```csharp
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

### 8-5. Play

Open `Launcher.unity` and press Play. The title scene appears, and its button opens the home scene in front of the background.

To start from the Launcher scene no matter which scene is open, select **Lighthouse > Settings > PlayModeStartSceneSettings**, turn on **Enable Play Mode Start Scene**, and assign `Launcher.unity` to **Start Scene**.

### 8-6. Transitions Without a Button

`TransitionScene` and `BackScene` throw while a transition is running. The hooks of a scene (`OnEnter`, `InAnimation`, `OnSceneTransitionFinished` and so on) are part of the transition. To go on from them, for example from a splash scene, wait for the end of the transition first:

```csharp
async UniTaskVoid GoToTitle(CancellationToken cancellationToken)
{
    await UniTask.WaitWhile(() => sceneManager.IsTransition, cancellationToken: cancellationToken);
    await sceneManager.TransitionScene(new TitleScene.TitleTransitionData());
}
```

To go to another scene instead of the one that was requested, see [8-8](#8-8-savescenestate-and-transition-redirect).

### 8-7. Product-Wide Common Base Class (Recommended)

Create an intermediate base class that consolidates animation, input layer push/pop, and asset scope management common to all scenes. Individual scenes inherit from this class instead of `CanvasMainSceneBase` directly.

This one uses the packages Addressable, Animation and InputLayer. Skip this section if you use none of them.

With InputLayer, create this input layer first. It calls `BackScene` when the player presses the `Back` action of [step 4](./step4.md):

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

The base class has one region for each package:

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

        // What a scene loads through this scope is released when the scene is unloaded.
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

        // Override to give a scene its own input layer (return null for no input layer)
        protected virtual IInputLayer CreateInputLayer(InputActions inputActions)
        {
            return new DefaultSceneInputLayer(inputActions, OnBack);
        }

        protected virtual InputActionMap GetInputLayerActionMap(InputActions inputActions)
        {
            return inputActions.Scene;
        }

        // Not called during a transition: step 4 registers the input layers so that they stop while the input is blocked.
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

> When a scene overrides `OnSetup`, `OnUnload`, `OnEnter(context, cancelToken)` or `OnLeave`, it must call the base method. The generated scripts do.

Change the base class of `TitleScene` and `HomeScene`:

1. In the scripts, replace `CanvasMainSceneBase<` with `YourProductCanvasMainSceneBase<` and `using Lighthouse.Scene.SceneBase;` with `using YourProduct.View.Base;`.
2. With Animation, open each of the two scenes, assign the `LHSceneTransitionAnimatorManager` on the GameObject of the scene class to **Scene Transition Animator Manager**, and save the scene. Unity adds this component when it opens the scene. If the scene was open already, add it yourself.

For new scenes, choose `YourProductCanvasMainSceneBase` as **Base Class** in the generator window ([step 7](./step7.md)).

With InputLayer, the scenes now go back with the `Back` action.

With Animation, you can animate a part of a scene when it appears and disappears. Create an In and an Out clip with **Assets > Create > Animation > Animation Clip**, add an `Animator` and an `LHSceneTransitionAnimator` to the object that you want to animate, and assign the clips to **In Animation Clips** and **Out Animation Clips**. While the object is selected, you can edit them in the Animation window.

### 8-8. SaveSceneState and Transition Redirect

`MainSceneBase` provides a `SaveSceneState` override point. It is called before leaving the scene (in `SaveCurrentSceneStatePhase`) and is the place to persist domain state or communicate with a server. It is also called before a reboot. Both wait until it has ended, so set a time limit when you communicate with a server.

```csharp
public override async UniTask SaveSceneState(CancellationToken cancelToken)
{
    await SaveProgress(cancelToken);
}
```

By throwing `LHSceneInterceptException` inside `LoadSceneState` (on the `TransitionDataBase` side), you can redirect the transition to a different scene. Because `SaveSceneState` completes before `LoadSceneState` runs, save consistency is guaranteed.

```csharp
// Example: detect expiry inside TransitionData and redirect to a different screen
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    var isExpired = await CheckEventExpired(ct);
    if (isExpired)
    {
        throw new LHSceneInterceptException(new HomeScene.HomeTransitionData());
    }
}
```

> `LHSceneInterceptException` is only valid in `LoadNextSceneStatePhase` (`CanTransitionIntercept = true`).  
> Throwing it in any other phase is reported as an `InvalidOperationException` to alert the developer.

> Do not redirect to the scene that is on screen: that ends with an `InvalidOperationException` too. If the home scene can start this transition, redirect to another scene, or check the expiry before you call `TransitionScene`.

### 8-9. Managed Code Stripping

The container creates your presenters and services by reflection. With a **Managed Stripping Level** above **Minimal** (**Project Settings > Player > Other Settings**), Unity does not see that and can remove their constructors. The player then stops at the start with `Type does not found injectable constructor`. Keep your assembly and VContainer with a file `Assets/link.xml`:

```xml
<linker>
    <assembly fullname="YourProduct.Runtime" preserve="all"/>
    <assembly fullname="VContainer" preserve="all"/>
</linker>
```

With **Minimal**, the default of IL2CPP, you do not need this file. The packages of Lighthouse need no entry at any level.
