# Step 8: 场景 LifetimeScope 及基类实现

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

本步骤将生成的脚本与场景连接起来。完成 8-5 之后，应用就可以运行。

### 8-1. 创建场景对象

每个场景（主场景和模块场景）都需要准备该场景专用的 `LifetimeScope`。  
场景的 `LifetimeScope` 会自动配置为 `ProductLifetimeScope` 的子作用域。

打开 `Home.unity`，创建以下对象：

```
HomeScene                HomeScene, HomeLifetimeScope, Canvas Group, SceneCanvasInitializer
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster, HomeView
```

1. **在场景的根层级**创建一个空的 GameObject。Lighthouse 只在根对象上查找场景类。
2. 添加场景类（`HomeScene`）和作用域（`HomeLifetimeScope`）。Canvas Group 和 `SceneCanvasInitializer` 会随场景类一起添加。
3. 创建 **GameObject > UI (Canvas) > Canvas** 作为它的子对象。请删除 Unity 添加到场景中的 EventSystem：应用使用 `CanvasSceneObject.prefab` 中的那一个。
4. 为 Canvas 添加视图（`HomeView`）。
5. 设置各字段：

| 组件 | 字段 | 值 |
|---|---|---|
| HomeScene | Canvas Group、Canvas Initializer | 同一 GameObject 上的组件 |
| HomeLifetimeScope | Home Scene | `HomeScene` |
| HomeLifetimeScope | Home View | `Canvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`。不在此列表中的 Canvas 不会由 UI 摄像机显示 |

在 `Title.unity` 中使用 `Title` 的脚本，在 `Background.unity` 中使用 `BackgroundModuleScene`、`BackgroundLifetimeScope` 和 `BackgroundView`，以同样的方式创建。  
在 `Background.unity` 中，将 Canvas 的 **Order in Layer** 设为 `-100`，使其显示在主场景后面，并添加一个覆盖整个 Canvas 的 Image。当 Render Mode 为 **Screen Space - Overlay** 时，该字段的名称是 **Sort Order**。

请保存场景。应用从文件加载场景，因此未保存的修改不会反映在 Play Mode 中。

### 8-2. 在标题场景中添加按钮

视图持有按钮，由 Presenter 决定按下时的行为。将生成的文件替换为以下内容：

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

然后在 `Title.unity` 的 Canvas 中添加按钮，并设置到 `TitleView` 的 **Start Button**：

```
Canvas
└── StartButton          Image, LHButton
    └── Label            LHTextMeshPro   （Text Key: TitleStart）
```

> `LHTextMeshPro` 以当前语言显示键所对应的文本。不使用 TextMeshPro 包时，请使用 **Text - TextMeshPro** 并直接填写文本。  
> 当 Unity 提示时，请导入 TMP Essential Resources。Image 和文本最初都是白色，请修改其中一个的颜色。

### 8-3. SceneGroupProvider 实现

`ISceneGroupProvider` 定义主场景与哪些模块场景组合，以及哪些主场景作为一个 `SceneGroup` 一起加载。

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
        // 所有场景必须携带的模块场景
        static readonly ModuleSceneId[] RequireModuleSceneIds =
        {
        };

        // 各主场景附加的模块场景。未列出的主场景没有附加的模块场景。
        static readonly IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap =
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { YourProductMainSceneId.Home, new[] { YourProductModuleSceneId.Background } },
            };

        // 同时缓存的主场景组定义
        static readonly MainSceneId[][] MainSceneGroupList =
        {
            new[] { YourProductMainSceneId.Title },
            new[] { YourProductMainSceneId.Home },
        };

        static readonly SceneGroup[] SceneGroupList = CreateSceneGroups();

        // 对于不属于任何组的场景返回 null。Lighthouse 会连同场景名称一起报告。
        SceneGroup ISceneGroupProvider.GetSceneGroup(MainSceneId mainSceneId)
        {
            return SceneGroupList.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        static SceneGroup[] CreateSceneGroups()
        {
#if UNITY_EDITOR
            // 编辑器模式下检测是否有场景被分配到多个组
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

> `MainSceneGroupList` 的定义决定了场景的缓存策略。  
> 同一组内的场景会同时加载并缓存。场景必须且只能属于一个组。编辑器模式下的重复检查可提前发现配置错误。

创建新的主场景后，请将其添加到 `MainSceneGroupList`。如果它有专用的模块场景，也要添加到 `SceneModuleMap`。

### 8-4. LaunchProcess 实现

通过 `IApplicationLaunchProcess`（[Step 5](./step5.md)）指定第一个场景：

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
            // 应用运行期间只需执行一次的初始化（构建缓存等）
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
        {
            // 每次启动时的初始化（加载配置表等）
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
        {
            // 重启前的清理（断开与服务器的连接、丢弃游戏状态等）。在画面上的场景保存之后调用
            return UniTask.CompletedTask;
        }

        TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
        {
            return new TitleScene.TitleTransitionData();
        }
    }
}
```

最后，取消 `ProductLifetimeScope` 中以下两行的注释：

```csharp
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

### 8-5. 运行

打开 `Launcher.unity`，点击 Play 按钮。标题场景会显示出来，点击其中的按钮后，主页场景会在背景之上打开。

若要在打开任意场景时都从 Launcher 场景开始，请选择 **Lighthouse > Settings > PlayModeStartSceneSettings**，启用 **Enable Play Mode Start Scene**，并将 `Launcher.unity` 设置到 **Start Scene**。

### 8-6. 不通过按钮进行跳转

在跳转执行过程中调用 `TransitionScene` 和 `BackScene` 会抛出异常。场景的钩子（`OnEnter`、`InAnimation`、`OnSceneTransitionFinished` 等）也是跳转的一部分。如果要像启动画面那样从钩子进入下一个场景，请先等待跳转结束：

```csharp
async UniTaskVoid GoToTitle(CancellationToken cancellationToken)
{
    await UniTask.WaitWhile(() => sceneManager.IsTransition, cancellationToken: cancellationToken);
    await sceneManager.TransitionScene(new TitleScene.TitleTransitionData());
}
```

关于如何跳转到其他场景来代替所请求的场景，请参阅 [8-8](#8-8-savescenestate-与跳转重定向)。

### 8-7. 产品公共基类（推荐）

创建一个中间基类，统一管理动画、InputLayer 的 Push/Pop 以及 AssetScope。各场景不直接继承 `CanvasMainSceneBase`，而是继承此类。

这个示例使用 Addressable、Animation 和 InputLayer 包。如果这些包都不使用，可跳过本节。

使用 InputLayer 时，请先创建下面的 InputLayer。当玩家触发 [Step 4](./step4.md) 中的 `Back` 操作时，它会调用 `BackScene`：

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

基类按包划分为不同的 `#region`：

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

        // 场景通过此作用域加载的内容，会在场景卸载时释放。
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

        // 需要场景专用的 InputLayer 时重写（不需要时返回 null）
        protected virtual IInputLayer CreateInputLayer(InputActions inputActions)
        {
            return new DefaultSceneInputLayer(inputActions, OnBack);
        }

        protected virtual InputActionMap GetInputLayerActionMap(InputActions inputActions)
        {
            return inputActions.Scene;
        }

        // 跳转过程中不会被调用：按照 Step 4 的注册，在屏蔽输入期间 InputLayer 也会停止。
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

> 场景重写 `OnSetup`、`OnUnload`、`OnEnter(context, cancelToken)` 或 `OnLeave` 时，必须调用基类的方法。生成的脚本已经这样做了。

将 `TitleScene` 和 `HomeScene` 的基类改为新的类：

1. 在脚本中，将 `CanvasMainSceneBase<` 替换为 `YourProductCanvasMainSceneBase<`，将 `using Lighthouse.Scene.SceneBase;` 替换为 `using YourProduct.View.Base;`。
2. 使用 Animation 时，分别打开这两个场景，将场景类所在 GameObject 上的 `LHSceneTransitionAnimatorManager` 设置到 **Scene Transition Animator Manager**，然后保存场景。该组件会在打开场景时由 Unity 添加。如果场景本来就已打开，请自行添加。

对于新场景，请在脚本生成器窗口（[Step 7](./step7.md)）的 **Base Class** 中选择 `YourProductCanvasMainSceneBase`。

使用 InputLayer 时，现在可以通过 `Back` 操作返回上一个场景。

使用 Animation 时，可以让场景的某一部分在出现和消失时播放动画。通过 **Assets > Create > Animation > Animation Clip** 创建 In 和 Out 剪辑，为要播放动画的对象添加 `Animator` 和 `LHSceneTransitionAnimator`，然后把剪辑设置到 **In Animation Clips** 和 **Out Animation Clips**。选中该对象时，可以在 Animation 窗口中编辑剪辑。

### 8-8. SaveSceneState 与跳转重定向

`MainSceneBase` 提供了可重写的 `SaveSceneState`。该方法在离开场景前（`SaveCurrentSceneStatePhase`）调用，用于服务器通信或持久化领域数据。重启前也会调用。两者都会等待保存结束，因此进行通信时请设置时限。

```csharp
public override async UniTask SaveSceneState(CancellationToken cancelToken)
{
    await SaveProgress(cancelToken);
}
```

在 `LoadSceneState`（`TransitionDataBase` 侧）中抛出 `LHSceneInterceptException`，可将跳转重定向到其他场景。由于 `SaveSceneState` 在 `LoadSceneState` 之前完成，因此保存的一致性得到保证。

```csharp
// 在 TransitionData 中检测到过期后重定向到其他画面的示例
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    var isExpired = await CheckEventExpired(ct);
    if (isExpired)
    {
        throw new LHSceneInterceptException(new HomeScene.HomeTransitionData());
    }
}
```

> `LHSceneInterceptException` 仅在 `LoadNextSceneStatePhase`（`CanTransitionIntercept = true`）中有效。  
> 在其他阶段抛出时，会以 `InvalidOperationException` 的形式提醒开发者。

> 不能重定向到当前显示的场景，这同样会导致 `InvalidOperationException`。如果可以从主页场景开始这次跳转，请重定向到其他场景，或者在调用 `TransitionScene` 之前检查是否过期。

### 8-9. 代码剥离

容器通过反射创建你的 Presenter 和服务。将 **Managed Stripping Level**（**Project Settings > Player > Other Settings**）设为高于 **Minimal** 的级别时，Unity 无法识别这种用法，可能会删除它们的构造函数。构建出的应用会在启动时因 `Type does not found injectable constructor` 而停止。请创建 `Assets/link.xml` 来保留产品的程序集和 VContainer：

```xml
<linker>
    <assembly fullname="YourProduct.Runtime" preserve="all"/>
    <assembly fullname="VContainer" preserve="all"/>
</linker>
```

使用 IL2CPP 的默认值 **Minimal** 时不需要这个文件。无论使用哪个级别，都不需要为 Lighthouse 的包添加条目。
