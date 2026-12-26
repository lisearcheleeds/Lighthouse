# Step 9: 다이얼로그 (ScreenStack)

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

> ScreenStack을 사용하지 않는 경우 이 단계를 건너뛰세요.

다이얼로그는 전용 모듈 씬에 둡니다. 이 씬은 다이얼로그의 Canvas와 다이얼로그를 만드는 스코프를 가집니다. 이 단계에서는 이 씬과 `Message`라는 이름의 첫 번째 다이얼로그를 만듭니다.

### 9-1. 씬 파일 생성

**Empty** 템플릿으로 씬을 만들어 `Assets/YourProduct/Runtime/Scene/ModuleScene/ScreenStack/ScreenStack.unity`로 저장하고 씬 목록에 추가합니다([Step 6](./step6.md)).

### 9-2. 첫 번째 다이얼로그 생성

**Lighthouse > Generate > Open ScreenStack scripts generator** 를 열고 **Name** 에 `Message`를 입력합니다. 나머지 항목은 기본값 그대로 두고 **Generate** 를 누릅니다.

| `View/Dialog/Message/`의 파일 | 역할 |
|---|---|
| `MessageData.cs` | 다이얼로그를 여는 데이터. 다이얼로그에 표시할 것을 프로퍼티로 추가한다 |
| `MessageDialog.cs` | 다이얼로그 Prefab에 붙이는 컴포넌트 |
| `MessagePresenter.cs` | 다이얼로그의 로직 |
| `MessageView.cs` | 다이얼로그 UI에 대한 참조 |

컴파일이 끝나면 `LighthouseGenerated` 폴더에 `ScreenStackEntityFactory.g.cs`가 생깁니다. 이것은 데이터 클래스와 다이얼로그를 대응시키는 것으로, 컴파일할 때마다 갱신됩니다. 다음 절에서 필요하므로 먼저 다이얼로그를 생성하세요.

### 9-3. 모듈 씬의 스크립트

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

`IScreenStackInstanceFactory`는 다이얼로그의 GameObject를 만듭니다. 주소는 다이얼로그의 클래스 이름입니다:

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

                // 의존성은 ScreenStackEntityFactory가 주입하므로 일반 Instantiate로 충분합니다.
                var instance = Object.Instantiate(prefab.Asset);

                // 다이얼로그가 파괴되면 Prefab도 해제됩니다.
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

Addressable 패키지를 사용하지 않는다면 다른 방법으로 다이얼로그를 로드합니다. 예를 들어 `Resources` 폴더에서 로드하려면 다음과 같이 작성합니다:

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

            // 의존성은 ScreenStackEntityFactory가 주입하므로 일반 Instantiate로 충분합니다.
            return Object.Instantiate((GameObject)prefab).GetComponent<TScreenStack>();
        }
    }
}
```

스코프는 씬과 팩토리를 등록합니다:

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
            // 씬, Canvas 컨트롤러, ScreenStack의 서비스를 등록합니다.
            base.Configure(builder);

            builder.Register<ScreenStackInstanceFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.Register<ScreenStackEntityFactory>(Lifetime.Singleton).AsImplementedInterfaces();
            builder.RegisterComponentInNewPrefab(backgroundInputBlockerPrefab, Lifetime.Singleton).AsImplementedInterfaces();
        }
    }
}
```

> [Step 4](./step4.md#4-3-스크립트-작성)와 마찬가지로 새 `*LifetimeScope.cs`가 임포트될 때 VContainer가 그 내용을 비웁니다. 이 파일의 내용을 확인하세요.

### 9-4. 모듈 씬 만들기

맨 앞 다이얼로그 뒤에 있는 화면으로 전달되는 입력은 Prefab으로 막습니다. `StaticResources/LighthouseImplement`에 `ScreenStackBackgroundInputBlocker.prefab`을 만듭니다. `LHRaycastTargetObject`와 `ScreenStackBackgroundInputBlocker`를 붙인 UI 오브젝트입니다. **Raycast Target Object** 에 같은 오브젝트의 `LHRaycastTargetObject`를 설정합니다.

그런 다음 `ScreenStack.unity`를 열고 다음 오브젝트를 만듭니다:

```
ScreenStackModuleScene   ScreenStackModuleScene, ScreenStackLifetimeScope, ScreenStackCanvasController,
│                        Canvas Group, SceneCanvasInitializer
├── Canvas               Canvas, Canvas Scaler, Graphic Raycaster
└── SystemCanvas         Canvas, Canvas Scaler, Graphic Raycaster
```

| 컴포넌트 | 필드 | 값 |
|---|---|---|
| `Canvas`의 Canvas | Order in Layer | `600`. 메인 씬보다 앞, 입력 차단기(`1000`)보다 뒤 |
| `SystemCanvas`의 Canvas | Order in Layer | `1100`. 입력 차단기보다 앞이므로 시스템 다이얼로그는 전환 중에도 조작할 수 있습니다 |
| ScreenStackModuleScene | Canvas Group, Canvas Initializer | 같은 GameObject의 컴포넌트 |
| ScreenStackLifetimeScope | Screen Stack Module Scene Base | `ScreenStackModuleScene` |
| ScreenStackLifetimeScope | Screen Stack Canvas Controller | 같은 GameObject의 컴포넌트 |
| ScreenStackLifetimeScope | Background Input Blocker Prefab | `ScreenStackBackgroundInputBlocker.prefab` |
| ScreenStackCanvasController | Default Layer Canvas | `Canvas` |
| ScreenStackCanvasController | System Layer Canvas | `SystemCanvas` |
| SceneCanvasInitializer | Scene Canvas List | `Canvas`와 `SystemCanvas` |

[Step 8](./step8.md#8-1-씬-오브젝트-만들기)과 마찬가지로 Unity가 추가하는 EventSystem은 삭제하세요.

다이얼로그를 어느 화면에서나 사용할 수 있도록 이 씬을 모든 메인 씬과 함께 로드합니다. `SceneGroupProvider`의 `RequireModuleSceneIds`를 다음과 같이 바꿉니다:

```csharp
static readonly ModuleSceneId[] RequireModuleSceneIds =
{
    YourProductModuleSceneId.ScreenStack,
};
```

> 이 모듈 씬이 로드되어 있지 않은 동안에는 `IScreenStackModule`을 호출해도 아무 일도 일어나지 않습니다. `Enqueue`와 `Open`은 Warning을 출력합니다.

### 9-5. 다이얼로그 만들기

생성된 뷰와 프레젠터를 다음 내용으로 바꿉니다:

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

`ScreenStack.unity`의 `Canvas` 안에 다이얼로그를 만들고 `MessageDialog`의 **Message View** 와 `MessageView`의 **Close Button** 을 설정합니다:

```
MessageDialog            Image, MessageDialog, MessageView
└── CloseButton          Image, LHButton
    └── Label            LHTextMeshPro   (Text Key: DialogClose)
```

이것을 `Assets/YourProduct/Runtime/AddressableAssets` 폴더(Addressable을 사용하지 않는다면 `Assets/YourProduct/Runtime/Resources`)로 드래그하여 `MessageDialog.prefab`으로 만듭니다. 그런 다음 씬에서는 삭제하세요. 씬에 남아 있는 다이얼로그는 항상 표시됩니다.

Addressable을 사용한다면 이 Prefab을 Addressables에 등록합니다:

1. **Window > Asset Management > Addressables > Groups** 를 엽니다. 설정이 아직 없으면 **Create Addressables Settings** 를 누릅니다.
2. Prefab을 선택하고 Inspector의 **Addressable** 을 켠 다음 주소를 다이얼로그의 클래스 이름인 `MessageDialog`로 바꿉니다.

### 9-6. 다이얼로그 열기

다이얼로그를 열고 싶은 곳에 `IScreenStackModule`을 주입합니다. 홈 씬의 생성된 파일을 다음 내용으로 바꿉니다:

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

[Step 8](./step8.md#8-2-타이틀-씬에-버튼-추가)과 같은 방법으로 `Home.unity`에 버튼을 추가하고(Text Key: `HomeOpenDialog`) `HomeView`의 **Open Dialog Button** 에 설정합니다. 씬을 저장하고 `Launcher.unity`를 열어 재생하면 홈 씬의 버튼으로 다이얼로그가 열리고 다이얼로그의 버튼으로 닫힙니다.

### 9-7. 프로덕트 공통 다이얼로그 기반 클래스 (권장)

> 이 절에서는 InputLayer와 [Step 8](./step8.md#8-7-프로덕트-공통-기반-클래스-권장)의 클래스를 사용합니다.

이대로는 `Back` 액션이 다이얼로그 뒤의 씬에 전달됩니다. 다이얼로그마다 전용 InputLayer를 갖게 합니다:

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

        // 다이얼로그 뒤의 씬에는 입력이 전달되지 않습니다.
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

        // Back 액션으로 다이얼로그를 닫으려면 오버라이드합니다.
        protected virtual void OnBack()
        {
        }

        public override async UniTask OnEnter(bool isResume)
        {
            await base.OnEnter(isResume);

            currentInputLayer = new DefaultScreenStackInputLayer(inputActions, OnBack);

            // 다이얼로그는 Back만 사용합니다. 우선순위가 1이므로 어느 쪽을 나중에 푸시해도 우선순위가 0인 씬보다 위에 남습니다.
            inputLayerController.PushLayer(currentInputLayer, new[] { inputActions.Scene.Back }, 1);
        }

        public override async UniTask OnLeave()
        {
            // OnEnter가 도중에 실패한 경우에는 null 그대로입니다.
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

새 다이얼로그에서는 생성 창의 **Base Class** 에서 `YourProductScreenStackBase`를 선택합니다. 생성된 스크립트에는 다이얼로그를 닫는 코드가 없으므로 `MessageDialog`와 `MessagePresenter`처럼 `OnBack`과 `Close`를 추가하세요.

다이얼로그에 애니메이션을 적용하려면 같은 기반 클래스에서 `PlayInAnimation`, `PlayOutAnimation`과 리셋·종료 메서드를 오버라이드하여 `LHTransitionAnimator`에 전달합니다. 다른 다이얼로그가 앞에 열렸을 때 다이얼로그를 숨기는 것도 Out 애니메이션의 역할입니다. [ScreenStackBase 라이프사이클](../readme.md#screenstackbase-라이프사이클)을 참조하세요.
