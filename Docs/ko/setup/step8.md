# Step 8: 씬 LifetimeScope 및 기반 클래스 구현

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

이 단계에서는 생성한 스크립트를 씬과 연결합니다. 8-5까지 진행하면 앱이 동작합니다.

### 8-1. 씬 오브젝트 만들기

각 씬(메인·모듈)에는 해당 씬 전용의 `LifetimeScope`를 준비합니다.  
씬의 `LifetimeScope`는 `ProductLifetimeScope`의 자식 스코프로 자동 구성됩니다.

`Home.unity`를 열고 다음 오브젝트를 만듭니다:

```
HomeScene                HomeScene, HomeLifetimeScope, Canvas Group, SceneCanvasInitializer
└── Canvas               Canvas, Canvas Scaler, Graphic Raycaster, HomeView
```

1. 빈 GameObject를 **씬의 최상위에** 만듭니다. Lighthouse는 씬 클래스를 최상위 오브젝트에서만 찾습니다.
2. 씬 클래스(`HomeScene`)와 스코프(`HomeLifetimeScope`)를 추가합니다. Canvas Group과 `SceneCanvasInitializer`는 씬 클래스와 함께 추가됩니다.
3. 그 자식으로 **GameObject > UI (Canvas) > Canvas** 를 만듭니다. Unity가 씬에 추가하는 EventSystem은 삭제하세요. 앱에서는 `CanvasSceneObject.prefab`에 있는 것을 사용합니다.
4. Canvas에 뷰(`HomeView`)를 추가합니다.
5. 필드를 설정합니다:

| 컴포넌트 | 필드 | 값 |
|---|---|---|
| HomeScene | Canvas Group, Canvas Initializer | 같은 GameObject의 컴포넌트 |
| HomeLifetimeScope | Home Scene | `HomeScene` |
| HomeLifetimeScope | Home View | `Canvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`. 이 목록에 없는 Canvas는 UI 카메라에 표시되지 않습니다 |

`Title.unity`에서는 `Title`의 스크립트를, `Background.unity`에서는 `BackgroundModuleScene`, `BackgroundLifetimeScope`, `BackgroundView`를 사용하여 같은 방법으로 만듭니다.  
`Background.unity`에서는 메인 씬의 뒤에 오도록 Canvas의 **Order in Layer** 를 `-100`으로 하고, Canvas 전체를 덮는 Image를 추가하세요. Render Mode가 **Screen Space - Overlay** 인 동안에는 이 필드의 이름이 **Sort Order** 입니다.

씬을 저장하세요. 앱은 씬을 파일에서 로드하므로 저장하지 않은 변경은 Play Mode에 반영되지 않습니다.

### 8-2. 타이틀 씬에 버튼 추가

뷰가 버튼을 가지고, 눌렸을 때 무엇을 할지는 프레젠터가 정합니다. 생성된 파일을 다음 내용으로 바꿉니다:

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

그런 다음 `Title.unity`의 Canvas에 버튼을 추가하고 `TitleView`의 **Start Button** 에 설정합니다:

```
Canvas
└── StartButton          Image, LHButton
    └── Label            LHTextMeshPro   (Text Key: TitleStart)
```

> `LHTextMeshPro`는 키의 텍스트를 현재 언어로 표시합니다. TextMeshPro 패키지를 사용하지 않는 경우에는 **Text - TextMeshPro** 를 사용하고 텍스트를 직접 적으세요.  
> Unity가 요청하면 TMP Essential Resources를 임포트하세요. Image와 텍스트는 처음에 모두 흰색이므로 둘 중 하나의 색을 바꾸세요.

### 8-3. SceneGroupProvider 구현

`ISceneGroupProvider`는 메인 씬에 어떤 모듈 씬을 조합할지, 그리고 어떤 메인 씬을 `SceneGroup`으로 묶어 함께 로드할지를 정의합니다.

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
        // 모든 씬에 반드시 동반하는 모듈 씬
        static readonly ModuleSceneId[] RequireModuleSceneIds =
        {
        };

        // 메인 씬별로 추가하는 모듈 씬. 여기에 없는 메인 씬에는 추가 모듈 씬이 없습니다.
        static readonly IReadOnlyDictionary<MainSceneId, ModuleSceneId[]> SceneModuleMap =
            new Dictionary<MainSceneId, ModuleSceneId[]>
            {
                { YourProductMainSceneId.Home, new[] { YourProductModuleSceneId.Background } },
            };

        // 동시에 캐시할 메인 씬 그룹 정의
        static readonly MainSceneId[][] MainSceneGroupList =
        {
            new[] { YourProductMainSceneId.Title },
            new[] { YourProductMainSceneId.Home },
        };

        static readonly SceneGroup[] SceneGroupList = CreateSceneGroups();

        // 어느 그룹에도 없는 씬이면 null을 반환합니다. 이 경우 Lighthouse가 씬의 이름을 포함한 예외로 알려 줍니다.
        SceneGroup ISceneGroupProvider.GetSceneGroup(MainSceneId mainSceneId)
        {
            return SceneGroupList.FirstOrDefault(group => group.MainSceneIds.Contains(mainSceneId));
        }

        static SceneGroup[] CreateSceneGroups()
        {
#if UNITY_EDITOR
            // 에디터에서는 같은 씬이 여러 그룹에 할당되지 않았는지 검증합니다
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

> `MainSceneGroupList`의 정의에 따라 씬의 캐시 전략이 달라집니다.  
> 같은 그룹 내의 씬은 동시에 로드되어 캐시됩니다. 씬은 반드시 하나의 그룹에만 속해야 합니다. 에디터에서는 중복 검사가 설정 오류를 조기에 감지합니다.

새 메인 씬을 만들면 `MainSceneGroupList`에 추가하세요. 전용 모듈 씬이 있으면 `SceneModuleMap`에도 추가합니다.

### 8-4. LaunchProcess 구현

`IApplicationLaunchProcess`([Step 5](./step5.md))에서 첫 번째 씬을 지정합니다:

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
            // 앱 실행 중 한 번만 필요한 처리 (캐시 구축 등)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
        {
            // 매 실행마다 필요한 처리 (마스터 데이터 로드 등)
            return UniTask.CompletedTask;
        }

        UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
        {
            // 재시작 전 정리 (통신 연결 해제, 게임 상태 폐기 등). 화면에 있는 씬을 저장한 뒤에 호출된다
            return UniTask.CompletedTask;
        }

        TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
        {
            return new TitleScene.TitleTransitionData();
        }
    }
}
```

이제 `ProductLifetimeScope`에서 다음 두 줄의 주석을 해제합니다:

```csharp
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

### 8-5. 재생

`Launcher.unity`를 열고 재생합니다. 타이틀 씬이 표시되고, 버튼을 누르면 배경 앞에 홈 씬이 열립니다.

어떤 씬을 열고 있어도 Launcher 씬에서 시작하려면 **Lighthouse > Settings > PlayModeStartSceneSettings** 를 선택하고, **Enable Play Mode Start Scene** 을 켠 다음 **Start Scene** 에 `Launcher.unity`를 설정합니다.

### 8-6. 버튼 없이 전환하기

`TransitionScene`과 `BackScene`은 전환이 실행되는 동안 호출하면 예외가 발생합니다. 씬의 훅(`OnEnter`, `InAnimation`, `OnSceneTransitionFinished` 등)도 전환의 일부입니다. 스플래시 화면처럼 훅에서 다음 씬으로 진행하려면 먼저 전환이 끝나기를 기다리세요:

```csharp
async UniTaskVoid GoToTitle(CancellationToken cancellationToken)
{
    await UniTask.WaitWhile(() => sceneManager.IsTransition, cancellationToken: cancellationToken);
    await sceneManager.TransitionScene(new TitleScene.TitleTransitionData());
}
```

요청된 씬 대신 다른 씬으로 가는 방법은 [8-8](#8-8-savescenestate와-전환-리다이렉트)을 참조하세요.

### 8-7. 프로덕트 공통 기반 클래스 (권장)

애니메이션, InputLayer의 Push/Pop, AssetScope 관리를 통합한 중간 기반 클래스를 준비합니다. 각 씬은 `CanvasMainSceneBase`를 직접 상속하지 않고 이 클래스를 상속합니다.

이 예시는 Addressable, Animation, InputLayer 패키지를 사용합니다. 하나도 사용하지 않는다면 이 절을 건너뛰세요.

InputLayer를 사용한다면 먼저 다음 InputLayer를 만듭니다. [Step 4](./step4.md)의 `Back` 액션이 눌리면 `BackScene`을 호출합니다:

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

기반 클래스는 패키지별로 `#region`으로 나누어져 있습니다:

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

        // 씬이 이 스코프로 로드한 것은 씬이 언로드될 때 해제됩니다.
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

        // 씬 고유의 InputLayer를 사용할 때 오버라이드합니다 (불필요한 경우 null 반환)
        protected virtual IInputLayer CreateInputLayer(InputActions inputActions)
        {
            return new DefaultSceneInputLayer(inputActions, OnBack);
        }

        protected virtual InputActionMap GetInputLayerActionMap(InputActions inputActions)
        {
            return inputActions.Scene;
        }

        // 전환 중에는 호출되지 않습니다. Step 4의 등록에 따라 입력이 차단된 동안에는 InputLayer도 멈추기 때문입니다.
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

> 씬에서 `OnSetup`, `OnUnload`, `OnEnter(context, cancelToken)`, `OnLeave`를 오버라이드할 때는 반드시 기반 클래스의 메서드를 호출하세요. 생성된 스크립트는 그렇게 되어 있습니다.

`TitleScene`과 `HomeScene`의 기반 클래스를 새 클래스로 바꿉니다:

1. 스크립트의 `CanvasMainSceneBase<`를 `YourProductCanvasMainSceneBase<`로, `using Lighthouse.Scene.SceneBase;`를 `using YourProduct.View.Base;`로 바꿉니다.
2. Animation을 사용한다면 두 씬을 각각 열고, 씬 클래스의 GameObject에 있는 `LHSceneTransitionAnimatorManager`를 **Scene Transition Animator Manager** 에 설정한 다음 씬을 저장합니다. 이 컴포넌트는 씬을 열 때 Unity가 추가합니다. 씬이 이미 열려 있었다면 직접 추가하세요.

새 씬에서는 생성 창([Step 7](./step7.md))의 **Base Class** 에서 `YourProductCanvasMainSceneBase`를 선택합니다.

InputLayer를 사용한다면 이제 `Back` 액션으로 이전 씬으로 돌아갈 수 있습니다.

Animation을 사용한다면 씬의 일부가 나타나거나 사라질 때 애니메이션을 재생할 수 있습니다. **Assets > Create > Animation > Animation Clip** 으로 In 클립과 Out 클립을 만들고, 애니메이션을 적용할 오브젝트에 `Animator`와 `LHSceneTransitionAnimator`를 추가한 다음 **In Animation Clips** 와 **Out Animation Clips** 에 클립을 설정합니다. 오브젝트를 선택한 동안에는 Animation 창에서 클립을 편집할 수 있습니다.

### 8-8. SaveSceneState와 전환 리다이렉트

`MainSceneBase`에서는 `SaveSceneState`를 오버라이드할 수 있습니다. 이 메서드는 씬을 떠나기 전(`SaveCurrentSceneStatePhase`)에 호출되며, 서버 통신이나 도메인 데이터 저장에 사용합니다. 재시작 전에도 호출됩니다. 둘 다 저장이 끝날 때까지 기다리므로, 통신을 할 때는 시간 제한을 두세요.

```csharp
public override async UniTask SaveSceneState(CancellationToken cancelToken)
{
    await SaveProgress(cancelToken);
}
```

`LoadSceneState`(`TransitionDataBase` 측)에서 `LHSceneInterceptException`을 던지면 전환을 다른 씬으로 리다이렉트할 수 있습니다. `SaveSceneState`가 완료된 후 `LoadSceneState`가 실행되므로 저장 정합성이 보장됩니다.

```csharp
// TransitionData 내에서 만료를 감지해 다른 화면으로 리다이렉트하는 예시
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    var isExpired = await CheckEventExpired(ct);
    if (isExpired)
    {
        throw new LHSceneInterceptException(new HomeScene.HomeTransitionData());
    }
}
```

> `LHSceneInterceptException`은 `LoadNextSceneStatePhase`(`CanTransitionIntercept = true`)에서만 유효합니다.  
> 다른 페이즈에서 던진 경우 `InvalidOperationException`으로 구현자에게 알립니다.

> 표시 중인 씬으로는 리다이렉트할 수 없습니다. 이 경우에도 `InvalidOperationException`이 발생합니다. 홈 씬에서 이 전환을 시작할 수 있다면, 다른 씬으로 리다이렉트하거나 `TransitionScene`을 호출하기 전에 만료 여부를 확인하세요.

### 8-9. 코드 스트리핑

컨테이너는 프레젠터와 서비스를 리플렉션으로 생성합니다. **Managed Stripping Level**(**Project Settings > Player > Other Settings**)을 **Minimal** 보다 높게 설정하면, Unity는 이를 알 수 없어 생성자를 제거할 수 있습니다. 그러면 빌드한 앱이 시작할 때 `Type does not found injectable constructor` 오류로 멈춥니다. `Assets/link.xml`을 만들어 프로덕트의 어셈블리와 VContainer를 유지하세요:

```xml
<linker>
    <assembly fullname="YourProduct.Runtime" preserve="all"/>
    <assembly fullname="VContainer" preserve="all"/>
</linker>
```

IL2CPP의 기본값인 **Minimal** 에서는 이 파일이 필요 없습니다. Lighthouse 패키지는 어떤 설정에서도 추가할 필요가 없습니다.
