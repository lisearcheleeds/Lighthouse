# Lighthouse — 기능 레퍼런스

## 목차

- [씬 시스템](#씬-시스템)
  - [등록](#등록)
  - [SceneGroup](#scenegroup)
  - [TransitionDataBase](#transitiondatabase)
  - [씬 기반 클래스](#씬-기반-클래스)
  - [SceneBase 라이프사이클](#scenebase-라이프사이클)
  - [전환 타입](#전환-타입)
  - [전환 페이즈 파이프라인](#전환-페이즈-파이프라인)
  - [씬 인터셉트](#씬-인터셉트)
  - [뒤로 가기 내비게이션](#뒤로-가기-내비게이션)
  - [현재 메인 씬](#현재-메인-씬)
  - [거부된 요청](#거부된-요청)
  - [취소된 전환](#취소된-전환)
  - [실행과 재시작](#실행과-재시작)
  - [SceneCameraManager](#scenecameramanager)
  - [Play Mode 시작 씬 (에디터 전용)](#play-mode-시작-씬-에디터-전용)
  - [Play Mode 진입 시의 컴파일 감시 (에디터 전용)](#play-mode-진입-시의-컴파일-감시-에디터-전용)
- [ScreenStack](#screenstack)
  - [IScreenStackModule API](#iscreenstackmodule-api)
  - [호출이 실패했을 때](#호출이-실패했을-때)
  - [IScreenStackData](#iscreenstackdata)
  - [ScreenStackBase 라이프사이클](#screenstackbase-라이프사이클)
  - [Suspend / Resume](#suspend--resume)
  - [ScreenStackModuleProxy](#screenstackmoduleproxy)
  - [코드 생성](#코드-생성)
- [Addressable](#addressable)
- [Animation](#animation)
- [Language](#language)
- [Font](#font)
- [TextTable](#texttable)
- [TextMeshPro](#textmeshpro)
- [InputLayer](#inputlayer)
- [UIComponent](#uicomponent)

---

## 씬 시스템

**패키지:** `com.lisearcheleeds.lighthouse`  
**추가 의존 패키지:** VContainer · UniTask

씬 시스템은 프레임워크의 핵심입니다. 씬을 스택으로 관리하고 전환을 비동기 페이즈 파이프라인으로 실행합니다.

### 등록

씬의 부모가 되는 스코프에 다음을 모두 등록합니다. 빠진 것이 있으면 시작 시 VContainer가 예외로 알려 줍니다.

```csharp
// Lighthouse의 클래스
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// 프로덕트의 클래스: ISceneGroupProvider와 IApplicationLaunchProcess
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

// ICanvasSceneObject(UI 카메라)와 IInputBlocker. 이 둘은 UIComponent 패키지의 LHCanvasSceneObject와 LHInputBlocker입니다
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
```

이 클래스와 Prefab은 [세팅 가이드](./setup.md)에서 만듭니다.

---

### SceneGroup

`SceneGroup`은 동시에 로드·언로드되는 씬의 묶음을 나타내는 클래스입니다. 하나 이상의 **메인 씬**과 각각에 대응하는 **모듈 씬**의 조합으로 구성됩니다.

```csharp
// 예시: SceneGroup 정의 (ISceneGroupProvider를 구현하여 DI에 등록)
new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
{
    { YourProductMainSceneId.Home,    new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Setting, new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Detail,  new[] { YourProductModuleSceneId.Header } },
});
```

`SceneGroup`의 메인 씬은 그룹에 들어갈 때 모두 로드되고, 그룹을 벗어날 때까지 남아 있습니다. 따라서 그룹의 단위에 따라 성능과 메모리의 균형을 조절할 수 있습니다.

모듈 씬은 표시 중인 메인 씬에 맞춰 로드됩니다. 다음 메인 씬이 사용하지 않는 모듈은 같은 그룹 안에서도 언로드되고, 필요해지면 다시 로드됩니다. 위의 예에서는 `Detail`에서 `Home`으로 전환할 때마다 `Footer`를 로드합니다. 그룹 안의 전환에서 아무것도 로드하지 않으려면 메인 씬들의 모듈 구성을 같게 하세요.

표시되지 않는 메인 씬은 비활성 상태이므로 `Update`가 호출되지 않습니다. 반면 VContainer의 엔트리 포인트(`ITickable` 등)는 게임오브젝트에 속하지 않으므로, 씬이 로드되어 있는 동안 계속 동작합니다. `OnEnter` 전과 `OnLeave` 후에는 아무것도 하지 않도록 하세요.

---

### TransitionDataBase

전환 대상을 지정하는 데이터 클래스의 기반 클래스입니다. 전환마다 파생 클래스를 작성합니다.

```csharp
public class HomeTransitionData : TransitionDataBase
{
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    // CanTransition = false 로 하면 이 데이터로의 전환도 돌아가기도 하지 않음(예외 없이 건너뜀)
    // CanBackTransition = false 로 하면 뒤로 가기 스택 대상에서 제외됨

    // 전환 전에 비동기 처리가 필요한 경우 오버라이드
    // LHSceneInterceptException 을 throw하면 다른 씬으로 리다이렉트 가능
    public override async UniTask LoadSceneState(
        TransitionDirectionType direction, CancellationToken ct)
    {
        // 예시: 인증 확인 후 로그인 화면으로 리다이렉트
        if (!await authService.IsLoggedIn(ct))
            throw new LHSceneInterceptException(new LoginTransitionData());
    }
}
```

| 프로퍼티 / 메서드 | 설명 |
|---|---|
| `MainSceneId` | 전환 대상 메인 씬 ID |
| `CanTransition` | `false`로 하면 이 데이터로는 가지 않음. `TransitionScene`은 아무것도 하지 않고 반환하며(예외 없음), `BackScene`에서는 돌아갈 대상 후보에서 제외 |
| `CanBackTransition` | `false`로 하면 BackScene의 후보에서 제외 |
| `LoadSceneState(direction, ct)` | 전환 직전의 비동기 처리. 인터셉트도 여기서 수행 |

---

### 씬 기반 클래스

#### MainSceneBase\<TTransitionData\>

메인 씬에 부여하는 MonoBehaviour의 기반 클래스입니다.

```csharp
public class HomeScene : MainSceneBase<HomeTransitionData>
{
    // 이 컴포넌트가 놓인 씬의 ID여야 합니다
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    protected override async UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        // 전환 데이터를 사용한 초기화
    }

    // 이탈 전에 상태를 저장하려면 오버라이드
    // 여기서는 다른 씬으로 리다이렉트할 수 없음 (TransitionDataBase.LoadSceneState에서만 가능)
    public override UniTask SaveSceneState(CancellationToken ct) => UniTask.CompletedTask;
}
```

`OnEnter`는 이 컴포넌트가 놓인 게임오브젝트를 활성화하고, `OnLeave`는 비활성화합니다. 씬에 표시할 것은 모두 그 자식으로 두세요. 씬 파일의 다른 루트 오브젝트는 같은 그룹의 다른 씬이 표시되는 동안에도 활성 상태로 남습니다.

#### CanvasMainSceneBase\<TTransitionData\>

UI Canvas를 가진 메인 씬을 위한 기반 클래스입니다. `CanvasGroup`의 알파값을 자동 제어합니다(로드 시=0, 진입 시=1, 이탈 시=0). `CanvasGroup`과 `SceneCanvasInitializer` 컴포넌트가 필요합니다.

`SceneCanvasInitializer`는 목록에 있는 Canvas에 UI용 카메라를 할당합니다. **Plane Distance** 는 이 카메라에서 Canvas까지의 거리이며, 목록의 모든 Canvas에 사용됩니다. `0`이면 각 Canvas의 값을 바꾸지 않습니다.

#### ModuleSceneBase

여러 메인 씬에서 공유되는 모듈 씬(헤더·푸터 등)의 기반 클래스입니다. `SceneTransitionDiff`를 기반으로 게임오브젝트의 Active를 자동으로 전환합니다.

훅은 모든 전환에서 호출됩니다. 계속 표시되는 모듈도 마찬가지입니다.

- `Cross`: `OnEnter`, `InAnimation`과 `OutAnimation`, `OnLeave` 순서. 같은 `SceneGroup` 안에서는 들어오거나 나가는 모듈에서도 모두 호출됨
- `Exclusive`: `OutAnimation`, `OnLeave`, `OnEnter`, `InAnimation` 순서

따라서 `OnEnter`에서 활성화하고 `OnLeave`에서 비활성화하는 것은 `Cross` 전환 후에 모듈이 표시되고 있어도 비활성 상태가 됩니다. `OnEnter`에서 시작하는 구독은 `OnLeave`에서 해제하기 전에 한 번 더 시작됩니다. 이렇게 짝을 이루는 처리는 `OnSetup`과 `OnDestroy`에서 하세요. 모듈이 실제로 들어오거나 나가는지는 `SceneTransitionDiff`로 알 수 있습니다. 애니메이션의 예입니다.

```csharp
// 계속 표시되는 헤더는 애니메이션하지 않음
public override void ResetInAnimation(ISceneTransitionContext context)
{
    if (IsNew(context))
    {
        animator.ResetInAnimation();
    }
}

protected override UniTask InAnimation(ISceneTransitionContext context)
{
    return IsNew(context) ? animator.InAnimation() : UniTask.CompletedTask;
}

protected override UniTask OutAnimation(ISceneTransitionContext context)
{
    var isLeaving = context.SceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId);
    return isLeaving ? animator.OutAnimation() : UniTask.CompletedTask;
}

bool IsNew(ISceneTransitionContext context)
{
    return context.SceneTransitionDiff.ActivateSceneModuleIds.Contains(ModuleSceneId);
}
```

#### CanvasModuleSceneBase

`CanvasGroup` 알파 제어가 포함된 모듈 씬 기반 클래스입니다.

---

### SceneBase 라이프사이클

모든 씬 기반 클래스가 가진 라이프사이클 훅입니다.

| 메서드 | 타이밍 | 비고 |
|---|---|---|
| `OnSetup()` | 최초 진입 시만 | 한 번만 실행되는 초기화. 주입된 객체를 사용할 수 있음 |
| `OnLoad()` | Unity가 씬을 로드한 직후. 그려지기 전 | 기본적으로 `gameObject.SetActive(false)` 호출 |
| `OnEnter(context, ct)` | 진입 시 | 매번 호출됨. TransitionData는 여기서 수신 |
| `InAnimation(context)` | 진입 애니메이션 재생 시 | `OnBeginInAnimation` / `OnCompleteInAnimation`도 있음 |
| `OutAnimation(context)` | 이탈 애니메이션 재생 시 | `OnBeginOutAnimation` / `OnCompleteOutAnimation`도 있음 |
| `OnLeave(context, ct)` | 이탈 시 | 재시작 전에도 호출됨. 이때 `context.SceneTransitionDiff.NextMainSceneId`는 `null` |
| `OnUnload()` | 씬 그룹 언로드 시 | 재시작 전에도 호출됨 |
| `OnSceneTransitionFinished(diff)` | 전환의 마지막. 애니메이션 후 | `IsTransition`은 아직 `true`. 여기서 다음 전환을 시작하려면 `false`가 될 때까지 기다림 |
| `ResetInAnimation(context)` | 로드 페이즈 후와 `OnEnter` 후 | InAnimation의 초기 상태로 설정. 모든 전환에서 호출됨 |

`context` (`ISceneTransitionContext`)에서는 `TransitionData`·`SceneTransitionDiff`·`TransitionDirectionType`·`TransitionType`·`CurrentHistoryEntryId`·`NextHistoryEntryId` 등을 참조할 수 있습니다.

#### 데이터를 로드하는 위치

| 위치 | 타이밍 | 다음 씬의 상태 |
|---|---|---|
| 전환 데이터의 `LoadSceneState` | 전환할 때마다. 현재 씬을 떠나기 전 | 같은 그룹이 아니면 아직 로드되지 않음. 전환 데이터에는 아무것도 주입되지 않음 |
| `OnSetup()` | 첫 `OnEnter` 전 | 보이지 않음 |
| `OnEnter(context, ct)`의 오버라이드에서 기반 메서드를 호출하기 전 | 진입할 때마다 | 보이지 않음 |
| `OnEnter(data, context, ct)` | 그 후 | 이미 보임 |

씬을 활성화하는 것은 `OnEnter(context, ct)`의 기반 메서드입니다. 씬에 필요한 것은 그것을 호출하기 전에 로드하세요.

```csharp
protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken ct)
{
    var data = (ShopTransitionData)context.TransitionData;
    items = await itemRepository.LoadItems(data.ShopId, ct);

    // 여기서 씬이 보이게 됨
    await base.OnEnter(context, ct);
}
```

이전 씬이나 다음 씬에 전용 카메라가 있다면 그동안 UI용 카메라로 로딩 화면을 표시하는 데 `UICameraFallback`이 필요합니다([SceneCameraManager](#scenecameramanager) 참조).

---

### 전환 타입

`ISceneManager.TransitionScene`의 `transitionType` 인수로 지정합니다.

| 값 | 동작 |
|---|---|
| `Auto` (기본값) | 동일 SceneGroup 내라면 `Cross`, 그룹을 넘으면 `Exclusive`를 자동 선택 |
| `Exclusive` | OutAnimation → 이전 씬 이탈 → 씬 로드/언로드 → 새 씬 진입 → InAnimation 순서로 실행 |
| `Cross` | 이전 씬과 새 씬을 병렬로 교체. 크로스페이드 애니메이션을 사용할 때 활용 |

현재 메인 씬과 같은 `MainSceneId`로의 전환은 `LHSceneTransitionRefusedException`으로 거부되며 시작되지 않습니다. 같은 그룹 내 전환으로 처리되어 씬이 다시 만들어지지 않고 비활성화된 채로 끝나기 때문입니다. 인터셉트의 리다이렉트 대상이 현재 씬인 경우에는 `InvalidOperationException`이 발생합니다. `BackScene`은 현재 씬을 돌아갈 대상으로 고르지 않습니다.

---

### 전환 페이즈 파이프라인

씬 전환은 **페이즈**와 **스텝**의 2계층 구조로 이루어집니다.

**Exclusive 시퀀스 (기본값)**

```
SaveCurrentSceneStatePhase  → 현재 씬의 SaveSceneState 호출
LoadNextSceneStatePhase     → 다음 씬의 LoadSceneState 호출 (인터셉트 가능)
OutAnimationPhase           → 현재 씬의 OutAnimation 병렬 실행
LeaveScenePhase             → 현재 씬의 OnLeave 호출
LoadSceneGroupPhase         → 다음 씬 그룹을 어디티브 로드
UnloadSceneGroupPhase       → 불필요한 씬 그룹 언로드
EnterScenePhase             → 다음 씬의 OnEnter 호출 및 카메라 스택 재구성
InAnimationPhase            → 다음 씬의 InAnimation 병렬 실행
FinishTransitionPhase       → OnSceneTransitionFinished 알림
CleanupPhase                → 사용하지 않는 에셋 해제 및 GC
```

**Cross 시퀀스 (기본값)**

```
SaveCurrentSceneStatePhase
LoadNextSceneStatePhase
LoadSceneGroupPhase
EnterScenePhase
CrossAnimationPhase   → 이전 씬의 Out과 새 씬의 In을 병렬 실행
LeaveScenePhase
UnloadSceneGroupPhase
FinishTransitionPhase
```

`ISceneTransitionSequenceProvider`를 직접 구현하여 DI에 등록하면 페이즈의 순서·내용을 자유롭게 커스터마이즈할 수 있습니다.

---

### 씬 인터셉트

`LHSceneInterceptException`을 사용하면 전환 중에 다른 씬으로 리다이렉트할 수 있습니다.

```csharp
// TransitionDataBase.LoadSceneState 내에서 throw
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    if (!isLoggedIn)
        throw new LHSceneInterceptException(new LoginTransitionData());
}
```

인터셉트는 `LoadNextSceneStatePhase` 실행 중에만 유효합니다. 다른 페이즈에서 throw하면 `InvalidOperationException`이 됩니다.

리다이렉트된 씬도 다시 리다이렉트할 수 있습니다. 10회를 넘게 이어지면 전환은 `InvalidOperationException`으로 실패합니다. 서로 리다이렉트하는 씬이 있으면 끝나지 않기 때문입니다.

---

### 뒤로 가기 내비게이션

`ISceneManager.BackScene()`을 호출하면 전환 이력 스택을 거슬러 올라가 돌아갈 대상을 결정합니다.

- `CanTransition = false` 또는 `CanBackTransition = false`인 항목은 건너뜁니다
- 현재 씬과 같은 `MainSceneId`인 항목도 돌아갈 대상으로 삼지 않습니다
- 돌아갈 대상을 찾지 못하면 아무것도 하지 않으며 스택도 바뀌지 않습니다(예: A → B(`CanBackTransition = false`) → A로 진행한 뒤의 Back)
- 전환 중(`IsTransition`이 `true`)에 호출하면 예외가 발생합니다([거부된 요청](#거부된-요청)). 호출하기 전에 `IsTransition`을 확인하세요

```csharp
// 이전 씬으로 돌아가기
await sceneManager.BackScene();

// 전환 타입을 지정하여 돌아가기
await sceneManager.BackScene(TransitionType.Cross);
```

또한 `TransitionScene`의 `backMainSceneId` 인수를 지정하면 전환 후 스택을 지정된 씬까지 잘라내어, 전환한 씬에서 `BackScene`을 호출했을 때 지정된 씬으로 돌아가게 할 수 있습니다(특정 씬으로의 단축 전환에 유용). 예를 들어 스택이 A → B → C일 때 `backMainSceneId: A`로 D로 전환하면 스택은 A → D가 됩니다. 지정된 씬이 스택에 없으면 전환을 시작하기 전에 `LHSceneTransitionRefusedException`을 던집니다(전환도 스택 변경도 일어나지 않습니다). 전환 대상 씬 자신을 지정하면 스택에 있는 해당 씬의 항목과 그 위의 이력을 새 항목으로 대체합니다.

#### 히스토리 엔트리와 ISceneHistory

뒤로 가기 히스토리의 소유자는 `SceneManager`뿐입니다. 히스토리의 각 엔트리(1회 방문)에는 `SceneHistoryEntryId`가 붙습니다. 같은 `MainSceneId`라도 방문마다 다른 ID입니다.

- 전환의 `context`에는 떠나는 엔트리의 `CurrentHistoryEntryId`(첫 전환에서는 `null`)와 들어가는 엔트리의 `NextHistoryEntryId`가 들어갑니다. Forward에서는 새 ID, Back에서는 돌아갈 방문의 ID입니다
- 히스토리를 따라가려는 확장은 `ISceneHistory.AddObserver`로 `ISceneHistoryObserver`를 등록합니다. 히스토리에서 사라진 엔트리의 ID가 엔트리마다 한 번만 통지됩니다. 같은 observer의 중복 등록과 등록되지 않은 observer의 해제는 예외가 됩니다
- 통지 대상은 Back으로 떠난 엔트리, 돌아갈 대상을 찾는 도중 건너뛴 엔트리, 인터셉트된 Back의 대상, `backMainSceneId`로 잘라낸 엔트리입니다. 전환이 완료될 때 한꺼번에 통지합니다
- `PreReboot()`는 남아 있는 모든 엔트리를 통지합니다. 예외로 끝난 전환의 엔트리는 이때 통지됩니다
- observer가 예외를 던져도 전환은 실패하지 않습니다. 예외를 로그로 남기고 나머지 observer에도 통지합니다

`ISceneTransitionContextFactory`나 `ISceneTransitionController`를 직접 구현한 경우에는 `currentHistoryEntryId`와 `nextHistoryEntryId` 인수를 추가하세요.

---

### 현재 메인 씬

`ISceneManager.CurrentMainSceneId`로 현재 메인 씬의 ID를 가져올 수 있습니다.

- 전환이 완료될 때 갱신됩니다. 전환 중에는 전환 전 씬의 ID가 유지됩니다
- 인터셉트로 리다이렉트된 경우 리다이렉트 대상의 ID가 됩니다
- 첫 전환 전과 `PreReboot()` 이후에는 `null`입니다

---

### 거부된 요청

`TransitionScene` / `BackScene`은 다음 요청을 조용히 버리지 않고 `LHSceneTransitionRefusedException`으로 거부합니다. 전환은 시작되지 않으며, 씬도 히스토리도 바뀌지 않습니다.

- 다른 전환이 실행 중일 때(`IsTransition`이 `true`)의 호출
- 재시작 중의 호출(`Reboot()`를 호출한 때부터 Launcher 씬이 로드될 때까지)
- 현재 메인 씬으로의 `TransitionScene`
- 히스토리에 없는 씬을 `backMainSceneId`로 지정한 `TransitionScene`

`LHSceneTransitionRefusedException`은 `InvalidOperationException`의 파생 클래스입니다. 거부된 요청은 아무것도 망가뜨리지 않으므로 `Reboot()`는 필요하지 않습니다.

---

### 취소된 전환

`TransitionScene` / `BackScene`은 전환이 취소되면 `OperationCanceledException`을 던집니다. 앱(에디터에서는 Play Mode)이 끝났을 때, `SceneManager`를 가진 스코프가 파기되었을 때, 전환 안의 처리가 취소되었을 때 전환이 취소됩니다.

- `LoadSceneState`, `OnEnter`, `OnLeave` 등에 전달되는 `CancellationToken`은 앱이 끝날 때, 스코프가 파기될 때, 같은 전환의 다른 처리가 실패했을 때 취소됩니다. 그 안에서 await하는 처리에 전달하세요. 씬을 떠나도 취소되지 않으므로, 전환 뒤에도 계속되는 처리에는 `destroyCancellationToken`을 사용하세요
- 취소는 실패로 다루지 않습니다. 에러 로그를 남기지 않고, `IsTransition`은 `false`로 돌아가며, `CurrentMainSceneId`는 전환 전 씬의 ID 그대로입니다
- 취소된 `BackScene`에서는 떠나려던 엔트리와 돌아갈 대상이 이미 히스토리에서 빠져 있습니다. observer에는 다음 전환이 완료될 때 또는 `PreReboot()` 때 통지됩니다
- 예외를 잡아 `Reboot()`를 호출할 때는 취소와 [거부된 요청](#거부된-요청)을 제외하세요: `catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))`
- 앱이 실행되는 동안 직접 작성한 처리가 취소된 경우(`TaskCanceledException`으로 전달되는 타임아웃 등)에는 씬 전환이 도중에 멈춰 있을 수 있습니다. 호출자가 실패로 처리할 수 있도록 그곳에서 다른 예외를 던지세요
- `ISceneTransitionController`를 직접 구현한 경우에는 `OperationCanceledException`을 삼키지 마세요. 정상적으로 반환되면 전환이 완료된 것으로 처리됩니다

---

### 실행과 재시작

`IApplicationLauncher`(구현은 `ApplicationLauncher`)가 앱의 실행과 재시작 절차를 담당합니다. 프로덕트는 `IApplicationLaunchProcess`를 구현하고 각 타이밍의 처리만 작성합니다. Launcher 씬은 Build Settings의 index 0 씬입니다.

| 메서드 | 처리 순서 |
|---|---|
| `Launch()` | `OnFirstLaunch` → `OnLaunch` → `GetEntryTransitionData`의 씬으로 전환 → Launcher 씬 언로드 |
| `Reboot()` | 전환 완료를 기다림 → 화면에 있는 씬의 `SaveSceneState` → `OnPreReboot` → 로드된 씬의 `OnLeave`와 `OnUnload` → Launcher 씬을 Single로 로드 → `OnLaunch` → 전환 → Launcher 씬 언로드 |

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();  // IApplicationLaunchProcess 구현

await applicationLauncher.Launch(cancellation);  // ProductEntryPoint에서
await applicationLauncher.Reboot();               // 타이틀로 돌아갈 때, 전환 중 예외 발생 후 등
```

- 둘 다 전환과 Launcher 언로드가 끝난 후 완료되며, 예외는 호출자에게 전달됩니다.
- `OnFirstLaunch`는 한 번 성공할 때까지 `Reboot`할 때마다 다시 실행됩니다.
- 재시작 중의 `Reboot()`는 실행 중인 재시작에 합류합니다. `Launch()` 실행 중의 `Reboot()`와 두 번째 `Launch()`는 `InvalidOperationException`이 발생합니다.
- `Reboot()`는 씬 전환 완료를 기다리므로 `OnEnter` 등 씬 전환 처리 안에서 await하지 마세요(`Forget()`으로 호출합니다).
- `Reboot()`를 호출한 때부터 Launcher 씬이 로드될 때까지 입력이 막히고 새 전환은 거부됩니다. `OnPreReboot` 안에서도 전환할 수 없습니다. 거기서 사용자의 조작을 기다리는 다이얼로그는 `IsSystem`을 `true`로 설정하세요.
- 진입이 끝나지 않은 씬은 저장하지 않습니다. `OnEnter`가 호출된 씬에는 `OnEnter`가 실패했더라도 `OnLeave`를 호출합니다.
- 저장이나 이탈 도중에 씬이 예외를 던져도 로그를 남기고 재시작을 계속합니다. `OnLeave`와 `OnUnload`는 합쳐서 최대 5초까지 기다립니다. `SaveSceneState`에는 제한이 없으므로 통신을 할 때는 직접 시간 제한을 두세요.
- `OnPreReboot`가 예외를 던지면 재시작은 거기서 끝나고 화면에 있는 씬은 그대로 남습니다. `Reboot()`에 전달한 `CancellationToken`으로 멈출 수 있는 것도 `OnPreReboot`가 끝날 때까지입니다. 그 뒤에는 무시됩니다.
- `ISceneManager.PreReboot()`는 씬 전환 중에 호출하면 `InvalidOperationException`이 발생합니다.
- `ISceneManager`, `IMainSceneManager`, `IModuleSceneManager`, `ISceneTransitionController`를 직접 구현한 경우에는 `BeginReboot`, `GetLoadedScenes`, `BlockInput`, `UnblockInput`도 구현하세요. 기본 구현 그대로라면 재시작할 때 `OnLeave`와 `OnUnload`가 호출되지 않고 입력과 새 전환도 막히지 않습니다.

자세한 내용은 [세팅 가이드 Step 5](./setup/step5.md)를 참조하세요.

---

### SceneCameraManager

전환 시마다 URP 카메라 스택을 자동으로 재구성합니다.

- 메인 씬이 `GetSceneCameraList()`로 반환한 카메라를 `SceneCameraType`과 `CameraDefaultDepth`로 정렬
- 첫 번째 카메라를 **Base**, 나머지를 **Overlay**로 설정
- UI용 카메라(Canvas가 사용)는 항상 마지막 Overlay로 추가

3D나 2D 월드가 있는 씬에는 전용 카메라가 필요합니다. Camera가 있는 GameObject에 `SceneCamera`를 추가하고 **Scene Camera Type** 과 **Bind Camera** 를 설정한 다음 메인 씬에서 반환합니다. UI는 그 위에 그려집니다. 모듈 씬의 카메라는 수집되지 않습니다.

```csharp
public class BattleScene : CanvasMainSceneBase<BattleScene.BattleTransitionData>
{
    [SerializeField] SceneCamera battleCamera;

    public override ISceneCamera[] GetSceneCameraList()
    {
        return new ISceneCamera[] { battleCamera };
    }
}
```

`SceneCamera`는 기본 깊이를 Camera에서 가져옵니다. 다른 순서가 필요하면 `ISceneCamera`를 구현하고 `SceneCameraType`과 `CameraDefaultDepth`를 반환하면 됩니다.

이런 씬의 카메라는 씬이 보이는 동안에만 활성화되어 있습니다. 그리고 URP는 Overlay 카메라를 Base 카메라와 함께일 때만 그립니다. 그래서 이런 씬을 떠난 뒤 다음 씬이 보일 때까지 아무것도 그려지지 않습니다. 이런 씬이 보이기 전에 무언가를 로드하는 동안에도 마찬가지입니다. **Screen Space - Overlay** Canvas도 그려지지 않고 화면에는 직전의 그림이 남습니다. 재시작 중과 전환이 실패한 뒤에도 같습니다.

그동안 로딩 화면이나 오류 다이얼로그를 표시하려면 UI용 카메라의 GameObject에 `UICameraFallback`을 추가하세요. UI용 카메라를 스택에 가진 Base 카메라가 하나도 활성화되어 있지 않은 동안 이 컴포넌트가 UI용 카메라를 그립니다. 프로덕트에 깊이가 0 이하인 다른 Base 카메라가 있으면 UI는 그 위에 겹쳐 그려집니다. 없으면 **Background Color** 색 위에 단독으로 그려지고 직전의 그림은 남지 않습니다. **Viewport Rect** 나 렌더러의 종류가 달라서 URP가 겹쳐 그릴 수 없는 경우에도 단독으로 그려집니다. 프로덕트의 Base 카메라를 UI보다 앞에 계속 표시하려면 깊이를 UI용 카메라보다 큰 값(예: 100)으로 설정하세요.

재구성할 때마다 스택은 현재 카메라 목록만으로 다시 구성됩니다. 새 Base 카메라는 Base로 설정한 직후 스택을 비우고, 그 다음 Overlay 카메라를 순서대로 추가합니다. Inspector에서 카메라에 구성한 스택은 사용되지 않습니다. 이전 Base 카메라는 아직 살아 있고 새 Base 카메라와 다를 때만 비웁니다(`Exclusive` 전환으로 이미 파괴되었을 수 있습니다). Overlay 카메라는 비우지 않습니다.

---

### Play Mode 시작 씬 (에디터 전용)

임의로 열린 씬(예: 모듈 씬)에서 Play Mode에 들어가면 프로덕트가 시작되기 전에 그 씬의 LifetimeScope가 구성되어 시작이 깨집니다. `PlayModeStartSceneSettings`를 사용하면 에디터는 항상 정해진 시작 씬에서 Play Mode에 들어갑니다.

- 설정 에셋: `Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset` (메뉴 `Lighthouse/Settings/PlayModeStartSceneSettings`). `SceneEditSettings`와 마찬가지로 에디터가 스크립트를 로드할 때 기능의 활성화 여부와 관계없이 자동으로 생성됩니다(batch mode와 플레이어 빌드 중은 제외). 메뉴를 열 때도 생성됩니다. 기본적으로 비활성화되어 있으므로 Play Mode는 바뀌지 않습니다.
- `enablePlayModeStartScene`: 기본값은 비활성화. 패키지를 가져와도 Play Mode의 시작 방식은 바뀌지 않습니다. 비활성화되어 있는 동안에는 프로젝트나 다른 도구가 `EditorSceneManager.playModeStartScene`으로 설정한 시작 씬을 건드리지 않습니다.
- `startScene`: Play Mode를 시작할 씬. 활성화되어 있는데 시작 씬이 설정되지 않은 경우 오류로 로그에 출력하고, 열린 씬에서 Play Mode를 시작합니다.
- `excludedScenes`: 단독으로 재생하기 위한 씬(벤치마크, 샌드박스 등). 이 중 하나가 활성 씬일 때는 그 씬에서 Play Mode를 시작합니다.
- Unity Test Framework의 테스트 실행 중에는 시작 씬을 바꾸지 않습니다. Test Framework는 선택적 참조(`versionDefines`)이며, 없으면 PlayMode 테스트용 씬(`Assets/InitTestScene*`)만으로 감지합니다.

---

### Play Mode 진입 시의 컴파일 감시 (에디터 전용)

Play Mode에 들어갈 때의 도메인 리로드를 비활성화한 경우(Enter Play Mode Options), 진입 도중에 스크립트 컴파일이 끼어들면 도메인이 도중에 다시 로드되어 첫 씬이 주입 전에 실행됩니다. 예를 들어 브랜치를 전환한 직후에 Play를 누르면 발생합니다. `PlayModeCompileGuard`는 이때 Play Mode 진입을 취소하고 오류를 로그에 출력합니다.

- 컴파일이 끝나기를 기다린 후 다시 Play Mode에 들어가세요
- 설정은 없습니다. 도메인 리로드가 활성화되어 있으면 아무것도 하지 않습니다

---

## ScreenStack

**패키지:** `com.lisearcheleeds.lighthouse-extends.screenstack`  
**의존 패키지:** `com.lisearcheleeds.lighthouse` (코어)

다이얼로그나 오버레이를 스택으로 관리하는 모듈입니다. Open / Close 작업은 큐에 쌓이고 이전 작업이 완료된 후 다음이 실행됩니다.

### IScreenStackModule API

```csharp
// 데이터를 큐에만 추가 (즉시 열지 않음)
await screenStackModule.Enqueue(new SampleDialogData());

// 큐의 맨 앞을 열기 (직전에 Enqueue 필요)
await screenStackModule.Open();

// 이 스크린을 바로 열기. 큐에서 기다리는 것이 있어도 먼저 열림 (일반적으로 이것을 사용)
await screenStackModule.Open(new SampleDialogData());

// 가장 앞의 스크린 닫기
await screenStackModule.Close();

// 특정 데이터에 대응하는 스크린 닫기
await screenStackModule.Close(myDialogData);

// 현재 씬의 스택을 모두 닫기
await screenStackModule.ClearCurrentAll();

// 씬을 넘어선 전체 스택 초기화
await screenStackModule.ClearAll();
```

---

### 호출이 실패했을 때

각 호출은 각자의 결과를 받습니다. 실패한 호출 뒤에 쌓인 호출도 이어서 실행됩니다.

- **잘못된 호출:** 큐가 비어 있을 때의 `Open()`과 이미 맨 앞에 있는 스크린의 `Open(data)`는 `InvalidOperationException`을 던집니다. 스택은 바뀌지 않습니다.
- **생성 실패:** 에셋을 불러오지 못한 경우처럼 팩토리가 예외를 던지면 새 스크린은 열리지 않습니다. 열려 있는 스크린은 그대로 남고, 예외는 호출자에게 전달됩니다.
- **스크린 안의 예외:** 스크린의 메서드가 예외를 던지면 상태를 알 수 없으므로 모든 스크린을 제거합니다. 다른 씬의 저장도 버려집니다. 예외는 호출자에게 전달됩니다.
- **취소:** 다 열리기 전의 스크린이 `OperationCanceledException`을 던지면 그 스크린만 제거되고, 아래의 스크린은 열린 채로 남습니다. 이 예외는 `Open`의 호출자에게 전달됩니다. 닫는 도중의 취소는 아무것도 멈추지 않으며, 스크린은 닫힙니다.
- **스코프의 끝:** 앱(에디터에서는 Play Mode)이 끝나거나 모듈 씬이 언로드되면 `CreateScreenStackInstance`에 전달된 `CancellationToken`이 취소됩니다. 끝나지 않은 호출은 모두 `OperationCanceledException`을 던집니다. 재시작할 때도 마찬가지입니다.

`OnEnter`나 `OnLeave` 같은 스크린의 메서드 안에서 호출을 `await`하지 마세요. 호출은 현재 작업이 끝나기를 기다리고, 현재 작업은 호출이 끝나기를 기다리므로 둘 다 끝나지 않습니다. 그곳에서는 `Forget()`을 사용하세요. `TransitionScene`과 `BackScene`도 도중에 스크린을 닫으므로 마찬가지로 `await`하지 마세요. 버튼을 눌렀을 때의 처리는 작업 도중이 아니므로 모두 `await`할 수 있습니다.

---

### IScreenStackData

각 스크린의 데이터 클래스에 구현하는 인터페이스입니다.

| 프로퍼티 | 타입 | 설명 |
|---|---|---|
| `IsSystem` | `bool` | `true`로 하면 시스템 Canvas 레이어에 배치 (일반 UI 위에 표시) |
| `IsOverlayOpen` | `bool` | `true`로 하면 이전 스크린의 OutAnimation 없이 위에 열기 (오버레이 표시) |

```csharp
public class SampleDialogData : IScreenStackData
{
    public bool IsSystem => false;
    public bool IsOverlayOpen => false;

    public string Message { get; }
    public SampleDialogData(string message) => Message = message;
}
```

---

### ScreenStackBase 라이프사이클

각 다이얼로그 Prefab에 부여하는 MonoBehaviour의 기반 클래스입니다.

| 메서드 | 타이밍 |
|---|---|
| `OnInitialize()` | Prefab 인스턴스화 직후, 표시 전 |
| `OnEnter(isResume)` | 스택의 맨 앞이 되었을 때. `isResume=true`는 다른 스크린이 닫혀서 돌아온 때 |
| `PlayInAnimation()` | 진입 애니메이션. `ResetInAnimation()`으로 초기화 |
| `OnLeave()` | 위에 다른 스크린이 열릴 때 또는 스택에서 제거되기 직전. `OnEnter` 한 번마다 한 번 |
| `PlayOutAnimation()` | 이탈 애니메이션. `ResetOutAnimation()`으로 초기화 |
| `Dispose()` | 닫힌 후 GameObject 파괴 |

---

### Suspend / Resume

`ScreenStackModuleSceneBase`를 상속한 씬을 사용하면 씬 전환을 넘어서 스택의 상태가 유지됩니다.

- **Forward 전환(전진)**: 현재 스택을 `Suspend`(저장)하고 이탈
- **Back 전환(뒤로)**: 현재 스택을 저장하지 않고 닫은 뒤, 진입 시 저장된 스택을 `Resume`(복원)
- **재시작**: 열려 있는 스크린의 `OnLeave`를 호출하고, 애니메이션 없이 모두 닫음. 저장된 스택도 버림

이를 통해 「다이얼로그를 열고 다른 씬으로 이동한 뒤 돌아오면 다이얼로그가 복원되는」 동작을 구현할 수 있습니다. 큐에 남아 있는 데이터도 함께 저장되며, 돌아왔을 때는 열린 상태가 됩니다.

다음 메인 씬이 `OnEnter`에서 연 스크린은 다음 씬의 것이 됩니다. Back 전환에서는 복원된 스크린 위에 열립니다.

저장은 씬 히스토리 엔트리(`SceneHistoryEntryId`)마다 하나입니다. 같은 씬을 두 번 방문해도 각 방문의 저장이 따로 남고, 돌아간 방문의 저장이 복원됩니다. 저장은 해당 엔트리가 히스토리에서 사라졌다고 `ISceneHistory`가 통지할 때 버려지므로, 히스토리보다 오래 남지 않습니다. 히스토리의 규칙(쌓기・뒤로・잘라내기)은 `SceneManager`만 가집니다.

저장은 엔트리보다 먼저 사라질 수 있습니다. 예를 들어 ScreenStack 모듈을 포함하지 않는 씬을 사이에 두면, `ScreenStackManager`의 스코프와 함께 저장이 버려집니다. 그 방문으로 돌아가면 Warning을 출력하고 스택을 복원하지 않습니다.

---

### ScreenStackModuleProxy

DI 스코프를 넘어 스택 API에 접근하기 위한 프록시 클래스입니다.

- `ScreenStackModuleProxy`(씬 스코프)가 `ScreenStackModule`(모듈 스코프)에 대한 참조를 보유
- 씬 스코프에서 `IScreenStackModule`로 주입받은 쪽은 스코프 차이를 의식하지 않고 사용 가능
- 모듈 씬이 로드되어 있지 않은 동안에는 호출해도 아무 일도 일어나지 않습니다. `Enqueue`와 `Open`은 Warning을 출력합니다

---

### 코드 생성

에디터 메뉴에서 다이얼로그의 보일러플레이트 코드를 자동 생성할 수 있습니다.

- **ScreenStackDialogScriptGeneratorWindow**: 템플릿에서 다이얼로그의 View / Data 클래스 생성
- **ScreenStackEntityFactoryGenerator**: `IScreenStackEntityFactory`의 switch 분기를 자동 생성

#### 타입 삭제·이름 변경·네임스페이스 이동

`IScreenStackData` 구현이나 다이얼로그 클래스를 삭제·이름 변경하거나 다른 네임스페이스로 옮기면, 생성된 팩토리(`ScreenStackEntityFactory.g.cs`)가 이전 타입을 계속 참조하여 컴파일 오류가 발생합니다.

에디터에서 작업 중이라면 별도의 절차는 필요 없습니다. 제너레이터가 이 오류를 감지하면 생성 파일을 빈 팩토리(클래스 이름과 생성자는 동일)로 되돌립니다. 컴파일이 통과하면 현재 타입으로 팩토리를 다시 생성합니다. 다이얼로그를 모두 삭제한 경우에는 빈 팩토리가 그대로 남습니다.

자동으로 복구되지 않는 경우(에디터를 열었을 때 이미 오류가 있는 경우 등)에는 **Lighthouse > Generate > Auto > Reset "ScreenStackEntityFactory" to empty** 를 실행하세요. 메뉴를 사용할 수 없을 때는 생성 파일에서 존재하지 않는 타입을 참조하는 줄(switch 분기)을 지우면, 컴파일 후 다시 생성됩니다.

생성되는 코드는 타입 이름을 `global::` 부터 완전한 이름으로 쓰므로, 중첩 타입이나 같은 이름의 타입이 다른 네임스페이스에 있어도 컴파일됩니다. 제네릭 타입과 public 이 아닌 타입 안에 선언된 타입은 참조할 수 없으므로 Warning 을 출력하고 생성에서 제외합니다.

되돌린 뒤 다시 생성한 내용이 지난번 컴파일에 실패한 내용과 같으면, 다시 쓰지 않고 Error 를 출력한 뒤 멈춥니다(되돌리기와 재생성을 반복하지 않기 위해). Error 앞에 출력된 컴파일 오류의 타입을 고치면, 생성되는 내용이 바뀌는 시점에 다시 생성됩니다.

---

## Addressable

**패키지:** `com.lisearcheleeds.lighthouse-extends.addressable`  
**의존 패키지:** UniTask · Unity Addressables

참조 카운트 방식의 Addressables 래퍼입니다. 스코프 단위의 에셋 수명 관리와 병렬 로드를 지원합니다. 주소와 타입별로 참조 카운트를 관리하며, 같은 에셋을 여러 스코프가 공유할 경우 같은 `AsyncOperationHandle`을 재사용합니다. 마지막 핸들이 해제될 때 비로소 `Addressables.Release`가 호출됩니다.

### IAssetManager

DI에 `AssetManager`를 등록하고 `IAssetManager`로 주입받습니다. `CreateScope()`를 호출하면 에셋 로드용 `IAssetScope`를 얻을 수 있습니다.

```csharp
// VContainer 예시
builder.Register<AssetManager>(Lifetime.Singleton).As<IAssetManager>();
```

### IAssetScope

씬마다(또는 논리적 로드 컨텍스트마다) 스코프를 하나씩 생성합니다. 스코프를 Dispose하면 취득한 모든 핸들이 일괄 해제됩니다.

```csharp
IAssetScope scope = assetManager.CreateScope();

// 주소로 단일 에셋 로드
IAssetHandle<Sprite> handle = await scope.LoadAsync<Sprite>("ui/icon_home", ct);
icon.sprite = handle.Asset;

// 주소 리스트로 복수 에셋 로드 (순차)
IReadOnlyList<IAssetHandle<Sprite>> handles =
    await scope.LoadAsync<Sprite>(new[] { "ui/icon_a", "ui/icon_b" }, ct);

// 라벨에 일치하는 모든 에셋 로드
IReadOnlyList<AudioClip> clips = await scope.LoadByLabelAsync<AudioClip>("bgm", ct);

// 등록되어 있으면 로드하고, 없으면 null (에러 로그를 출력하지 않음)
IAssetHandle<Sprite> overrideIcon =
    await scope.LoadIfExistsAsync<Sprite>("ui/icon_home_override", ct);

// 등록 여부만 확인 (로드하지 않음)
bool hasOverride = await scope.ExistsAsync<Sprite>("ui/icon_home_override", ct);

// 스코프가 보유한 모든 핸들 해제
scope.Dispose();
```

| 메서드 | 설명 |
|---|---|
| `LoadAsync<T>(string address, ct)` | 주소로 단일 에셋 로드. `IAssetHandle<T>` 반환 |
| `LoadAsync<T>(IReadOnlyList<string> addresses, ct)` | 주소 리스트로 순차 로드. `IReadOnlyList<IAssetHandle<T>>` 반환 |
| `LoadByLabelAsync<T>(string label, ct)` | 라벨에 일치하는 모든 에셋 로드. `IReadOnlyList<T>` 반환 |
| `ExistsAsync<T>(string address, ct)` | 타입 `T`의 에셋이 주소에 등록되어 있는지 반환. 에셋은 로드하지 않음 |
| `LoadIfExistsAsync<T>(string address, ct)` | 등록되어 있으면 로드하여 `IAssetHandle<T>` 반환. 없으면 `null` 반환. 등록되지 않은 주소를 `LoadAsync`하면 Addressables가 에러 로그를 출력하므로, 선택적인 에셋에는 이 메서드를 사용 |
| `TryLoadAsync(ParallelLoadData data, ct)` | 다양한 타입의 에셋을 병렬 로드. 부분 실패 허용. `ParallelLoadResult` 반환 |
| `Dispose()` | 스코프가 취득한 모든 핸들 해제 |

`ExistsAsync` / `LoadIfExistsAsync`는 **사양상 없어도 되는 에셋**(예: ID별로 선택적으로 두는 대체 에셋)에만 사용하세요. 반드시 있어야 하는 에셋은 `LoadAsync`로 로드하여, 없으면 에러로 멈추게 합니다. 반드시 있어야 하는 에셋에 사용하면 주소의 오타나 그룹 누락이 에러가 되지 않고 조용히 기본값으로 계속 동작합니다.

### IAssetHandle\<T\>

| 멤버 | 설명 |
|---|---|
| `Asset` | 로드된 `UnityEngine.Object` |
| `IsDisposed` | `Dispose()` 호출 후 `true` |
| `Dispose()` | 참조 카운트 감소. 카운트가 0이 되면 `Addressables.Release` 호출 |

스코프 Dispose 이전에 개별 핸들을 먼저 Dispose하면 더 빨리 메모리를 해제할 수 있습니다.

### 병렬 로드

`TryLoadAsync`는 모든 로드를 동시에 시작하고 결과를 모아서 반환합니다. 하나의 요청이 실패해도 다른 요청은 취소되지 않습니다.

```csharp
var data = new ParallelLoadData();
var iconReq  = data.Add<Sprite>("ui/icon_home");
var bgReq    = data.Add<Texture2D>("ui/background");
var audioReq = data.Add<AudioClip>("audio/bgm_home");

ParallelLoadResult result = await scope.TryLoadAsync(data, ct);

if (result.IsSuccess(iconReq))
    icon.sprite = result.Get(iconReq).Asset;

if (result.IsSuccess(bgReq))
    background.texture = result.Get(bgReq).Asset;

if (!result.IsSuccess(audioReq))
    Debug.LogWarning("BGM 로드 실패");
```

| 멤버 | 설명 |
|---|---|
| `ParallelLoadData.Add<T>(string address)` | 로드 요청 등록. `AssetRequest<T>` 토큰 반환 |
| `ParallelLoadResult.IsSuccess<T>(request)` | 요청 성공 여부 |
| `ParallelLoadResult.Get<T>(request)` | 성공 시 `IAssetHandle<T>`, 실패 시 `null` 반환 |

### 취소 동작

`CancellationToken`을 전달하면 **await**가 취소되지만, 해당 핸들을 다른 호출자가 공유하고 있을 수 있으므로 Addressables 내부 로드는 취소되지 않습니다. 토큰이 발동되면 `OperationCanceledException`이 발생하고 해당 주소의 참조 카운트가 감소합니다. 핸들은 스코프에 추가되지 않습니다.

`TryLoadAsync`에서도 예외가 발생합니다. 취소는 요청 실패로 취급하지 않습니다. 그때까지 로드한 에셋은 해제됩니다.

---

## Animation

**패키지:** `com.lisearcheleeds.lighthouse-extends.animation`  
**의존 패키지:** 없음 (코어 패키지 없이 단독 사용 가능)

`PlayableGraph`를 통해 `AnimationClip`을 재생하는 In/Out 애니메이션 컴포넌트 군입니다.

### LHTransitionAnimator

씬이나 다이얼로그의 `ResetInAnimation` / `InAnimation` / `OutAnimation` 훅에 연결하여 사용하는 컴포넌트입니다.

```csharp
// 예시: 씬의 훅에서 호출. ResetInAnimation은 진입 애니메이션이 시작될 때까지 첫 프레임을 표시
public override void ResetInAnimation(ISceneTransitionContext context)
    => transitionAnimator.ResetInAnimation();

protected override UniTask InAnimation(ISceneTransitionContext context)
    => transitionAnimator.InAnimation();

protected override UniTask OutAnimation(ISceneTransitionContext context)
    => transitionAnimator.OutAnimation();
```

| 인스펙터 설정 | 설명 |
|---|---|
| `animator` | 클립을 재생하는 `Animator`. 비어 있으면 같은 GameObject의 것을 사용 |
| `inAnimationClips` | 진입 시 재생할 AnimationClip 배열. 모두 동시에 재생되며 가장 긴 클립과 함께 끝남 |
| `inDelayMilliSec` | 진입 애니메이션 시작 전 대기 시간 (밀리초) |
| `outAnimationClips` | 이탈 시 재생할 AnimationClip 배열. 역시 모두 동시에 재생 |
| `outDelayMilliSec` | 이탈 애니메이션 시작 전 대기 시간 (밀리초) |

- 대기 시간과 클립은 실제 시간으로 진행됩니다. `Time.timeScale`이 `0`이어도 멈추지 않습니다.
- 마지막 호출이 우선합니다. 재생 중인 애니메이션도, 시작을 기다리는 애니메이션도 다음 호출로 정지됩니다.
- 다른 호출로 정지된 `InAnimation()`과 `OutAnimation()`은 예외 없이 끝납니다.
- Animation 창에서 만든 클립은 **Loop Time** 이 켜져 있으니 끄세요. 켜 두면 마지막 프레임에 둔 키(오브젝트를 숨기는 키 등)가 적용되지 않습니다. **Assets > Create > Animation > Animation Clip** 으로 만든 클립은 처음부터 꺼져 있습니다.

### LHSceneTransitionAnimator / LHSceneTransitionAnimatorManager

`LHSceneTransitionAnimatorManager`는 한 씬에 있는 여러 `LHSceneTransitionAnimator`를 함께 재생합니다. 씬의 `ResetInAnimation`, `InAnimation`, `OutAnimation`에서 호출하세요([세팅 가이드 Step 8](./setup/step8.md)). **Is Auto Collect** 가 켜져 있으면 에디터가 활성화된 자식 오브젝트의 컴포넌트를 수집합니다. **Collect Animators** 를 누르면 바로 수집합니다.

`LHSceneTransitionAnimator`는 다음 설정이 있는 `LHTransitionAnimator`입니다. 처음에는 모두 켜져 있습니다.

| 인스펙터 설정 | 끄면 |
|---|---|
| `invokeResetInAnimation` | 매니저의 `ResetInAnimation` 대상에서 제외됨 |
| `invokeInAnimation` | 매니저의 `InAnimation` 대상에서 제외됨 |
| `invokeOutAnimation` | 매니저의 `OutAnimation` 대상에서 제외됨 |

`invokeInAnimation`만 끄면, 컴포넌트의 `InAnimation()`을 직접 호출할 때까지 진입 애니메이션의 첫 프레임에 머무릅니다.

---

## Language

**패키지:** `com.lisearcheleeds.lighthouse-extends.language`  
**의존 패키지:** R3

앱의 언어를 전환하는 서비스입니다.

### 사용 방법

```csharp
// 언어 전환 (등록된 핸들러가 병렬 실행된 후 CurrentLanguage 업데이트)
await languageService.SetLanguage("ja", cancellationToken);

// 현재 언어를 R3의 ReactiveProperty로 구독
languageService.CurrentLanguage.Subscribe(lang => Debug.Log(lang));

// 언어 변경 전에 호출될 핸들러 등록 (폰트나 텍스트의 사전 로드에 사용)
languageService.RegisterChangeHandler(async (lang, ct) =>
{
    await LoadResourcesForLanguage(lang, ct);
});
```

`SetLanguage`는 등록된 모든 핸들러가 완료된 후에 `CurrentLanguage`를 업데이트합니다. 이를 통해 폰트와 텍스트 리소스의 로드가 완료된 후 UI에 반영되는 것이 보장됩니다.

### SupportedLanguageSettings

인스펙터에서 관리하는 ScriptableObject입니다. 지원 언어 코드 목록과 기본 언어를 설정합니다.

```
Create > Lighthouse > Language > Supported Language Settings
```

| 설정 | 설명 |
|---|---|
| `supportedLanguages` | 유효한 언어 코드 목록 (예: `["ja", "en", "ko", "zh"]`) |
| `defaultLanguage` | 초기 실행 시 사용할 언어 코드 (예: `"en"`) |

### ISupportedLanguageService

`SupportedLanguageSettings`를 래핑하여 DI를 통해 사용할 수 있는 서비스 인터페이스입니다.

---

## Font

**패키지:** `com.lisearcheleeds.lighthouse-extends.font`  
**의존 패키지:** `com.lisearcheleeds.lighthouse-extends.language` · R3 · TextMesh Pro (Unity UI에 포함)

언어에 따라 `TMP_FontAsset`을 자동으로 전환하는 서비스입니다.

### 사용 방법

```csharp
// 현재 폰트 구독
fontService.CurrentFont.Subscribe(font => myText.font = font);

// 특정 언어의 폰트를 직접 가져오기
TMP_FontAsset font = fontService.GetFont("ja");
```

`FontService`는 `ILanguageService`에 변경 핸들러를 등록하므로 `SetLanguage`가 호출되면 자동으로 `CurrentFont`가 업데이트됩니다.

### LanguageFontSettings

언어 코드와 `TMP_FontAsset`의 매핑을 관리하는 ScriptableObject입니다.

```
Create > Lighthouse > Font > Language Font Settings
```

| 설정 | 설명 |
|---|---|
| `entries` | 언어 코드와 FontAsset 쌍의 목록 |
| `defaultFont` | 해당 항목이 없는 언어 코드에서 사용되는 폰트 |

---

## TextTable

**패키지:** `com.lisearcheleeds.lighthouse-extends.texttable`  
**의존 패키지:** `com.lisearcheleeds.lighthouse-extends.language`

언어별 TSV 파일을 로드하고 키로 텍스트를 해결하는 로컬라이제이션 서비스입니다.

### 사용 방법

```csharp
// ITextData를 전달하여 텍스트 취득 ({param} 플레이스홀더도 해결됨)
string text = textTableService.GetText(new TextData("HomeTitle"));

// 파라미터 포함 예시 (TSV: "남은 횟수 {count}회" → 런타임: "남은 횟수 3회")
var data = new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 });
string text = textTableService.GetText(data);
```

### ITextTableLoader

TSV의 실제 로드 처리를 추상화하는 인터페이스입니다. 프로젝트 쪽에서 구현하여 DI에 등록합니다.

```csharp
public class MyTextTableLoader : ITextTableLoader
{
    public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(
        string languageCode, CancellationToken ct)
    {
        // 이 언어의 텍스트를 로드하여 키와 텍스트의 쌍으로 반환
    }
}
```

전체 구현은 [세팅 가이드의 Step 3](./setup/step3.md#3-3-itexttableloader-구현)에 있습니다.

### TextData.CreateTextData (에디터 전용)

에디터에서 키를 새로 추가하면서 구현할 때의 보조 메서드입니다.

```csharp
// 에디터 전용: 키는 category와 textKey를 이어 붙인 것. 여기서는 "HomeTitle"
var data = TextData.CreateTextData("Home", "Title", "환영합니다");
```

**Lighthouse > TextTable > Generate TextTable raw from scripts** 를 실행하면 category의 테이블(`Home.en.tsv`와 다른 언어의 파일)에 텍스트가 추가되고, 코드는 `new TextData("HomeTitle")`로 재작성됩니다.

- category, textKey, text는 각각 하나의 문자열 리터럴로 작성하세요. `"가격: " + price` 같은 식을 전달한 호출은 재작성되지 않고, 그 위치가 Console에 표시됩니다. 실행 시에 정해지는 값은 텍스트에 `{price}`라고 쓰고 네 번째 인수로 전달합니다.
- 키에 이미 같은 텍스트가 있으면(어느 테이블이든, 한 언어에만 있어도) 테이블과 번역은 그대로이고, 아직 텍스트가 없는 언어에만 추가됩니다. 다른 텍스트만 있으면 호출은 재작성되지 않습니다.
- 스크립트는 TSV 파일을 저장한 후에 재작성됩니다. 언어가 하나도 없으면 실행할 수 없으므로, 먼저 에디터 윈도우의 **Add Language** 로 추가하세요.

### 에디터 윈도우

**Lighthouse > TextTable > Open Editor** 에서 윈도우를 열면:

- 씬이나 Prefab을 넘어서 모든 키와 번역 텍스트를 일람·편집 가능
- **Check Duplicates** 로 여러 테이블에 있는 키를 검출
- **Check Missing** 으로 텍스트가 없는 키를 언어별로 검출 (열려 있는 씬은 그대로 유지)

테이블은 `Global.en.tsv`와 `Global.ja.tsv`처럼 언어마다 하나의 TSV 파일을 가집니다. `Global` 외에 씬, Prefab, category마다 테이블이 있습니다. 게임은 `ITextTableLoader`가 읽는 테이블만 사용하므로, 새 테이블은 거기에도 추가하세요. **Add Language** 는 모든 테이블에 새 언어의 파일을 만듭니다.

편집한 내용은 **Save** 를 누르기 전에는 기록되지 않습니다. 저장하지 않은 변경 사항에서 벗어나기 전에 확인 창이 표시되고, Unity가 스크립트를 다시 로드해도 변경 사항은 유지됩니다. 그 사이에 다른 사람이 파일에서 변경한 텍스트를 바꾸기 전에도 확인 창이 표시됩니다. 읽을 수 없는 TSV 파일(다른 애플리케이션이 사용 중이거나 UTF-8이 아닌 경우 등)이 있는 동안에는 아무것도 저장되지 않습니다.

> **참고:** 비워 둔 텍스트는 TSV 파일에 기록되지 않습니다. 게임에는 대신 키가 표시되므로 번역이 빠졌다는 것을 알 수 있습니다.

---

## TextMeshPro

**패키지:** `com.lisearcheleeds.lighthouse-extends.textmeshpro`  
**의존 패키지:** `com.lisearcheleeds.lighthouse-extends.texttable` · `com.lisearcheleeds.lighthouse-extends.font`

`TextMeshProUGUI`를 상속한 확장 컴포넌트로 언어 전환에 따라 텍스트와 폰트를 자동 업데이트합니다.

### 사용 방법

**인스펙터에서 설정하는 경우:**

`LHTextMeshPro` 컴포넌트의 **Text Key** 필드에 키 문자열을 입력하면 됩니다. 언어가 바뀌면 `TextTableService`에서 텍스트를 가져와 자동 업데이트됩니다.

**코드에서 설정하는 경우:**

```csharp
// ITextData를 전달하여 텍스트 설정
lhText.SetTextData(new TextData("HomeTitle"));

// 파라미터 포함
lhText.SetTextData(new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 }));
```

`TextTableService`가 등록되지 않은 경우 키 문자열을 그대로 표시합니다. `FontService`가 등록되지 않은 경우 폰트 자동 업데이트는 건너뜁니다(수동으로 설정한 폰트가 유지됨).

---

## InputLayer

**패키지:** `com.lisearcheleeds.lighthouse-extends.inputlayer`  
**의존 패키지:** Input System

`InputActionAsset` 위에서 스택 기반의 입력 디스패치를 제공합니다. 이벤트는 가장 위의 레이어부터 순서대로 전달되며 소비 또는 차단되면 아래 레이어에는 전달되지 않습니다.

### 등록

```csharp
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
}, Lifetime.Singleton);
```

씬 전환 중이나 다이얼로그가 열리고 닫히는 동안처럼 `IInputBlocker`가 입력을 차단하는 동안에는 레이어에 새 입력이 전달되지 않습니다. 입력 차단기보다 앞에 표시되는 시스템 다이얼로그의 레이어에도 전달되지 않습니다. 그보다 먼저 누른 조작을 받은 레이어에 그 조작의 `canceled`만 전달됩니다. 그동안 누른 버튼은 다시 누를 때까지 무시됩니다. 스틱 등의 값은 차단이 끝난 뒤의 첫 변화부터 다시 전달됩니다.

두 번째 인수를 전달하지 않으면 입력이 차단된 동안에도 레이어에 전달됩니다. `builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces()`도 같은 동작이며, `InputActionAsset`을 컨테이너에서 가져옵니다.

### 사용 방법

```csharp
// 레이어를 푸시하고 ActionMap을 활성화. 다른 맵의 액션까지 포함하여 활성화된 모든 액션이 전달됨
inputLayerController.PushLayer(myLayer, myActionMap);

// 레이어를 푸시하고 지정한 액션만 활성화. 다른 액션은 전달되지 않음
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back });

// 우선순위를 지정 (기본값: 0). 우선순위가 높은 레이어는 나중에 무엇을 푸시해도 위에 남음
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back }, 1);

// 마지막으로 푸시한 레이어 팝
inputLayerController.PopLayer();

// 특정 레이어를 지정하여 팝
inputLayerController.PopLayer(myLayer);
```

### IInputLayer 구현

```csharp
public class HomeInputLayer : IInputLayer
{
    // true로 하면 하위 레이어로의 이벤트 전파를 모두 차단
    public bool BlocksAllInput => false;

    public bool OnActionStarted(InputAction.CallbackContext ctx)
    {
        // true를 반환하면 해당 이벤트를 소비 (하위 레이어에 전달되지 않음)
        return false;
    }

    public bool OnActionPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.action.name == "Back")
        {
            // 뒤로 가기 버튼 처리
            return true; // 소비
        }
        return false;
    }

    public bool OnActionCanceled(InputAction.CallbackContext ctx) => false;
}
```

| 동작 | 설명 |
|---|---|
| `return true` | 이벤트 소비. 하위 레이어에 전달되지 않음 |
| `return false` | 이벤트 통과. 하위 레이어에 전달됨 |
| `BlocksAllInput = true` | 반환값에 관계없이 하위 레이어로의 전파를 모두 차단 |

`canceled`만은 예외입니다. 액션의 `started` 또는 `performed`를 받은 레이어에는, 스택에 남아 있는 동안 상위 레이어가 이벤트를 소비하거나 차단하더라도 그 액션의 `canceled`가 반드시 전달됩니다. 놓을 때 무언가를 시작하는 레이어는, 상위 레이어가 모든 입력을 차단하는 동안에도 호출된다는 점을 전제로 작성하세요.

단, **Tap**, **Slow Tap**, **Multi Tap** 의 `performed` 뒤와 **Pass Through** 액션에서는 Input System이 `canceled`를 보내지 않습니다. 이 `performed`를 받지 못한 레이어에는 그 액션의 다음 `canceled`가 있으면 그것이 전달됩니다.

팝한 레이어의 액션은 비활성화됩니다. 단, 스택에 남아 있는 다른 레이어가 사용하는 액션은 활성 상태로 남습니다.

다음 두 가지에 주의하세요.

- 차단되는 것은 이벤트뿐입니다. `action.ReadValue`나 `Keyboard.current`로 값을 직접 읽는 코드에는 다이얼로그 뒤에서도, 입력이 차단된 동안에도 값이 전달됩니다.
- 활성화된 두 맵에 같은 키를 할당하면 액션이 두 개 발생합니다. 한쪽을 소비해도 다른 한쪽은 하위 레이어에 전달됩니다.

---

## UIComponent

**패키지:** `com.lisearcheleeds.lighthouse-extends.uicomponent`  
**의존 패키지:** `com.lisearcheleeds.lighthouse` (코어)

UI에 관한 범용 컴포넌트 군입니다. `LHCanvasSceneObject`와 `LHInputBlocker`는 [씬 시스템에 필요한](#등록) 구성 요소입니다.

### LHButton

`UnityEngine.UI.Button`을 상속한 버튼 컴포넌트입니다. `ExclusiveInputService`와 연동하여 멀티터치 환경에서의 동시 탭을 방지합니다.

- 여러 `LHButton`이 동시에 탭된 경우 첫 번째 탭만 유효
- 앱이 백그라운드로 전환되면 누름 상태를 자동 리셋
- `ExclusiveInputService`가 미등록인 경우 일반 `Button`처럼 여러 버튼을 동시에 누를 수 있음
- 키나 게임패드의 결정 조작은 앞에 무엇이 있든 선택된 버튼을 누름. `LHButton`은 씬 전환 중이나 다이얼로그 뒤에서처럼 보이는 부분의 중심과 네 모서리가 `LHInputBlocker` 또는 `LHRaycastTargetObject`로 덮여 있는 동안 이 조작을 무시. 위에 겹친 작은 버튼의 히트 영역만으로는 무시하지 않음. 보이지 않는 버튼이나 레이캐스트를 받는 Graphic이 없는 버튼에는 화면 전체를 덮는 것만 해당

### LHButtonHitChecker

보이는 부분의 중심이나 피벗 위치를 탭했을 때와 같이 코드에서 `LHButton`을 누릅니다. 버튼이 조작할 수 없는 상태이거나 무언가에 덮여 있으면 아무 일도 일어나지 않습니다. 화면의 버튼과 같은 조작을 키로도 할 수 있게 할 때 사용합니다:

```csharp
void OnBack()
{
    LHButtonHitChecker.TryClick(closeButton);
}
```

`TryClick`은 버튼을 눌렀는지를 반환합니다. `IsHittable`은 지금 누를 수 있는지만 확인합니다.

### ExclusiveInputService

포인터 ID를 배타적으로 관리하는 서비스입니다. `LHButton`이 자동으로 사용하므로 직접 조작은 거의 필요 없습니다.

`RegisterExclusiveInput()`으로 등록합니다. 등록 방법은 이것뿐입니다(`ExclusiveInputService` 타입은 internal입니다). 스코프 빌드 시에 생성되므로, 어디에서도 Resolve하지 않아도 `LHButton`의 배타 처리가 동작합니다. 버튼 이외에서 사용할 때는 `IExclusiveInputService`를 Resolve합니다.

```csharp
builder.RegisterExclusiveInput();
```

### LHRaycastTargetObject

렌더링 없이 레이캐스트만 받는 투명한 `Graphic` 컴포넌트입니다. 이미지 없이 버튼 등의 히트 영역을 정의할 때 사용합니다.

`CanvasRenderer` 컴포넌트가 필요합니다(자동으로 어태치됨).

### LHCanvasSceneObject

`ICanvasSceneObject`의 구현입니다. 모든 씬이 공유하는 UI 카메라와 EventSystem을 가집니다. 씬 시스템은 이 카메라로 씬의 Canvas를 표시하고, 이 카메라를 카메라 스택에 추가합니다.

### LHInputBlocker

`IInputBlocker`의 구현입니다. 차단 요청이 하나라도 남아 있는 동안 화면을 덮어 입력을 막습니다. 씬 시스템은 이것으로 전환 중의 입력을 막습니다. 직접 작성한 처리에서도 사용할 수 있습니다:

```csharp
using (inputBlocker.Block<HomePresenter>())
{
    await LoadAsync();
}
```

`IsBlocked`는 차단이 남아 있는 동안 `true`입니다. [InputLayer](#inputlayer)는 이것을 사용하여 키 조작도 막습니다. `IInputBlocker`를 직접 구현하는 경우 `IsBlocked`도 구현하세요. 기본값은 `false`이므로 그대로 두면 키 조작이 차단되지 않습니다.

### DefaultCanvasSceneEditorOnlyObject

`IEditorOnlyObjectCanvasScene`의 구현입니다. 편집 중에 열려 있는 씬의 Canvas를 UI 카메라로 표시합니다. 에디터는 `SceneEditSettings`에 설정한 Prefab을 열려 있는 씬에 배치합니다. 이 오브젝트는 씬에 저장되지 않으며 Play Mode에는 존재하지 않습니다. 실행 시와 같은 카메라와 Canvas 설정으로 미리 볼 수 있습니다. 이 Prefab은 [세팅 가이드의 Step 1](./setup/step1.md#1-4-canvassceneobject-및-canvassceneeditoronlyobject-prefab-생성)에서 만듭니다.
