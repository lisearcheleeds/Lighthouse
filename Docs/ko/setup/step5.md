# Step 5: Launcher 씬 및 시작 처리

## 세팅 가이드 — 목차

- [Step 1: 설정 에셋 생성](./step1.md)
- [Step 2: ScreenStack 설정](./step2.md)
- [Step 3: TextTable 설정](./step3.md)
- [Step 4: VContainer LifetimeScope 구현](./step4.md)
- [Step 5: Launcher 씬 및 시작 처리](./step5.md)
- [Step 6: 씬 파일 생성 및 Build Settings 등록](./step6.md)
- [Step 7: 씬 스크립트 생성](./step7.md)
- [Step 8: 씬 연결 및 앱 실행](./step8.md)
- [Step 9: 다이얼로그 (ScreenStack)](./step9.md)

---

### 5-1. Launcher 씬 생성

Launcher 씬은 애플리케이션의 **엔트리 포인트가 되는 씬**입니다.  
Unity 시작 시 가장 먼저 로드되며, VContainer가 `RootLifetimeScope`를 생성하는 기점이 됩니다.  
씬 자체에는 게임 로직을 두지 않고 최대한 비어 있는 상태로 유지합니다.

**File > New Scene** 에서 **Empty** 템플릿으로 씬을 만들고 `Assets/YourProduct/Runtime/Scene/Launcher.unity`로 저장합니다.

Lighthouse는 **Build Settings의 index 0 씬을 Launcher 씬으로 취급합니다** ([Step 6](./step6.md) 참조). 씬 이름을 설정할 필요는 없습니다.

### 5-2. 실행과 재시작의 흐름

실행·재시작 절차는 Lighthouse의 `IApplicationLauncher`(구현은 `ApplicationLauncher`)가 담당합니다.  
프로덕트는 `IApplicationLaunchProcess`를 구현하고, 각 타이밍에 수행할 처리만 작성합니다.

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  * 최초 1회만          ├── 실행 중인 씬 전환이 끝나기를 기다린다
  ├── OnLaunch()                             ├── 화면에 있는 씬의 SaveSceneState()
  ├── 첫 번째 씬으로 전환                    ├── OnPreReboot()
  │     (GetEntryTransitionData)             ├── 씬의 OnLeave()와 OnUnload()
  └── Launcher 씬을 언로드                   ├── Launcher 씬을 Single로 로드
                                             ├── OnFirstLaunch()  * 아직 성공한 적이 없는 경우에만
                                             ├── OnLaunch()
                                             ├── 첫 번째 씬으로 전환
                                             └── Launcher 씬을 언로드
```

- `Launch()` / `Reboot()`는 첫 번째 씬으로의 전환과 Launcher 씬 언로드가 **끝난 후에** 완료됩니다.
- `IApplicationLaunchProcess`의 각 처리와 첫 번째 전환의 예외는 그대로 호출자에게 전달됩니다. 자동 재시도는 하지 않습니다.
- `Launch()`는 한 번만 호출할 수 있습니다. 네트워크가 끊긴 경우처럼 실패하면 앱은 빈 Launcher 씬에 머무릅니다. `Reboot()`로 다시 시작하세요.
- `Reboot()`에서는 Root / Product의 LifetimeScope를 다시 만들지 않습니다(`DontDestroyOnLoad` 상태로 남습니다).

`IApplicationLaunchProcess`는 프로덕트의 첫 씬을 지정하므로 [Step 8](./step8.md)에서 구현합니다.

> `IApplicationLaunchProcess` 구현에 `IApplicationLauncher`를 주입하지 마세요. 순환 참조가 됩니다.

### 5-3. 재시작하기

타이틀로 돌아갈 때나 전환 중에 예외가 발생했을 때 등에 `IApplicationLauncher.Reboot()`를 호출합니다.

```csharp
try
{
    await sceneManager.TransitionScene(new HomeScene.HomeTransitionData());
}
catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))
{
    // 전환 중 예외가 발생한 후에는 씬과 데이터의 정합성이 보장되지 않으므로 재시작합니다
    await applicationLauncher.Reboot();
}
```

- 전환 도중에 앱(에디터에서는 Play Mode)이 끝나면 전환은 `OperationCanceledException`을 던집니다. 이는 실패가 아니므로 위의 예처럼 재시작 대상에서 제외하세요.
- 다른 전환이나 재시작이 실행 중일 때처럼 시작할 수 없는 요청은 `LHSceneTransitionRefusedException`으로 거부됩니다([목록](../readme.md#거부된-요청)). 아무것도 바뀌지 않았으므로 이것도 제외하세요.
- 씬 전환 중에 호출된 경우에는 전환이 끝나기를 기다린 후 재시작합니다. 따라서 `OnEnter` 등 씬 전환 처리 안에서 `Reboot()`를 **await하지 마세요** (전환이 끝나지 않아 계속 기다리게 됩니다). 그곳에서 호출할 때는 `Reboot().Forget()`으로 호출합니다.

모든 규칙은 [실행과 재시작](../readme.md#실행과-재시작)에 있습니다.

### 5-4. 전체 시작 흐름

```
Unity 시작
  └── Launcher 씬 로드 (index 0)
        └── VContainerSettings가 RootLifetimeScope Prefab을 자동으로 인스턴스화
              └── RootEntryPoint.Start()
                    └── ProductLifetimeScope Prefab을 자식 스코프로 인스턴스화
                          └── ProductEntryPoint.StartAsync()
                                ├── 씬 매니저에 부모 스코프 등록
                                ├── 언어 초기화
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── 첫 번째 씬으로 전환 → Launcher 씬을 언로드
```

### 1.0.x에서 마이그레이션

1.0.x 세팅 가이드에서는 프로덕트 측에 `ILauncher` / `Launcher`를 구현하고 Unity의 `SceneManager`를 직접 호출했습니다. 1.1.0부터는 Lighthouse가 이 일을 합니다. 다음과 같이 대체하세요.

1. 프로덕트의 `ILauncher` / `Launcher`를 삭제하고 그 처리를 `IApplicationLaunchProcess` 구현으로 옮깁니다.
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - `TransitionNextScene()`의 전환 대상 → `GetEntryTransitionData()`
   - `Reboot()` 안에서 `PreReboot()` 전에 수행하던 정리 → `OnPreReboot()`
2. `ProductLifetimeScope`에 `ApplicationLauncher`를 등록합니다.
3. `ProductEntryPoint`와 재시작을 호출하던 부분을 `IApplicationLauncher`로 대체합니다.
4. Launcher 씬이 Build Settings의 index 0에 있는지 확인합니다.
