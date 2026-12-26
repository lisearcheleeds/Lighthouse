# Step 5: Launcher 씬 및 Launcher 구현

## 세팅 가이드 — 목차

- [Step 1: 설정 에셋 생성](./step1.md)
- [Step 2: ScreenStack 설정](./step2.md)
- [Step 3: TextTable 설정](./step3.md)
- [Step 4: VContainer LifetimeScope 구현](./step4.md)
- [Step 5: Launcher 씬 및 Launcher 구현](./step5.md)
- [Step 6: 씬 파일 생성 및 Build Settings 등록](./step6.md)
- [Step 7: 씬 스크립트 생성](./step7.md)
- [Step 8: 씬 LifetimeScope 및 기반 클래스 구현](./step8.md)

---

### Launcher 씬의 역할

Launcher 씬은 애플리케이션의 **엔트리 포인트가 되는 씬**입니다.  
Unity 시작 시 가장 먼저 로드되며, VContainer가 `RootLifetimeScope`를 생성하는 기점이 됩니다.  
씬 자체에는 게임 로직을 두지 않고 최대한 비어 있는 상태로 유지합니다.

Lighthouse는 **Build Settings의 index 0 씬을 Launcher 씬으로 취급합니다**([Step 6](./step6.md) 참조). 씬 이름을 설정할 필요는 없습니다.

```
Build Settings:
  0: Launcher      ← 시작 시 가장 먼저 로드되는 씬
  1: (각 게임 씬)
```

### 실행과 재시작의 흐름

실행·재시작 절차는 Lighthouse의 `IApplicationLauncher`(구현은 `ApplicationLauncher`)가 담당합니다.  
프로덕트는 `IApplicationLaunchProcess`를 구현하고, 각 타이밍에 수행할 처리만 작성합니다.

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  ※최초 1회만           ├── 실행 중인 씬 전환의 완료를 기다림
  ├── OnLaunch()                             ├── OnPreReboot()
  ├── 첫 번째 씬으로 전환                    ├── ISceneManager.PreReboot()
  │     (GetEntryTransitionData)             ├── Launcher 씬을 Single로 로드
  └── Launcher 씬 언로드                     ├── OnFirstLaunch()  ※한 번도 성공하지 않은 경우에만
                                             ├── OnLaunch()
                                             ├── 첫 번째 씬으로 전환
                                             └── Launcher 씬 언로드
```

- `Launch()` / `Reboot()`는 첫 번째 씬으로의 전환과 Launcher 씬 언로드가 **끝난 후에** 완료됩니다.
- 각 처리의 예외는 그대로 호출자에게 전달됩니다. 자동 재시도는 하지 않습니다.
- `Reboot()`에서는 Root / Product의 LifetimeScope를 다시 만들지 않습니다(`DontDestroyOnLoad` 상태로 남습니다).

### IApplicationLaunchProcess 구현하기

```csharp
public interface IApplicationLaunchProcess
{
    UniTask OnFirstLaunch(CancellationToken cancellationToken);  // 앱 실행 중 한 번만 필요한 처리
    UniTask OnLaunch(CancellationToken cancellationToken);       // 실행·재시작 때마다 수행하는 처리
    UniTask OnPreReboot(CancellationToken cancellationToken);    // 재시작 전 프로덕트 측 정리
    TransitionDataBase GetEntryTransitionData();                 // 처음 전환할 씬
}
```

구현 예시:

```csharp
public sealed class LaunchProcess : IApplicationLaunchProcess
{
    UniTask IApplicationLaunchProcess.OnFirstLaunch(CancellationToken cancellationToken)
    {
        // 최초 실행 시에만 필요한 처리 (캐시 구축 등)
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnLaunch(CancellationToken cancellationToken)
    {
        // 매 실행마다 필요한 처리 (마스터 데이터 로드 등)
        return UniTask.CompletedTask;
    }

    UniTask IApplicationLaunchProcess.OnPreReboot(CancellationToken cancellationToken)
    {
        // 재시작 전 정리 (통신 연결 해제, 게임 상태 폐기 등)
        return UniTask.CompletedTask;
    }

    TransitionDataBase IApplicationLaunchProcess.GetEntryTransitionData()
    {
        return new SplashTransitionData();
    }
}
```

> `IApplicationLaunchProcess` 구현에 `IApplicationLauncher`를 주입하지 마세요. 순환 참조가 됩니다.

### DI 등록과 실행

`ProductLifetimeScope`에 `ApplicationLauncher`와 프로덕트의 `IApplicationLaunchProcess` 구현을 등록합니다([Step 4](./step4.md) 참조).

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();
```

`ProductEntryPoint`에서 `Launch()`를 호출합니다.

```csharp
await applicationLauncher.Launch(cancellation);
```

### 재시작하기

타이틀로 돌아가거나, 전환 중에 예외가 발생한 경우 등에 `IApplicationLauncher.Reboot()`를 호출합니다.

```csharp
try
{
    await sceneManager.TransitionScene(new HomeTransitionData());
}
catch (Exception e) when (e is not OperationCanceledException)
{
    // 전환 중 예외가 발생한 후에는 씬과 데이터의 정합성이 보장되지 않으므로 재시작한다
    await applicationLauncher.Reboot();
}
```

- 전환 도중에 앱(에디터에서는 Play Mode)이 끝나면 전환은 `OperationCanceledException`을 던집니다. 이는 실패가 아니므로 위의 예처럼 재시작 대상에서 제외하세요.
- 씬 전환 중에 호출된 경우에는 전환이 끝나기를 기다린 후 재시작합니다. 따라서 `OnEnter` 등 씬 전환 처리 안에서 `Reboot()`를 **await하지 마세요**(전환이 끝나지 않아 계속 기다리게 됩니다). 그곳에서 호출할 때는 `Reboot().Forget()`으로 호출합니다.
- 재시작 중에 `Reboot()`를 다시 호출하면 실행 중인 재시작의 완료를 함께 기다립니다. 재시작이 중복으로 실행되지 않습니다.
- `Launch()` 실행 중에 `Reboot()`를 호출하면 `InvalidOperationException`이 발생합니다. `Launch()`가 예외로 끝난 후라면 `Reboot()`를 호출할 수 있습니다.
- `Launch()`를 두 번 호출하면 `InvalidOperationException`이 발생합니다.
- `ISceneManager.PreReboot()`를 직접 호출할 필요는 없습니다. 씬 전환 중에 호출하면 `InvalidOperationException`이 발생합니다.

### 전체 시작 플로우

```
Unity 시작
  └── Launcher 씬(index 0) 로드
        └── VContainerSettings가 RootLifetimeScope Prefab을 자동 생성
              └── RootEntryPoint.Start()
                    └── ProductLifetimeScope Prefab을 자식 스코프로 생성
                          └── ProductEntryPoint.StartAsync()
                                ├── 씬 매니저에 부모 스코프 등록
                                ├── 언어 초기화
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── 첫 번째 씬으로 전환 → Launcher 씬 언로드
```

### 1.0.x에서 마이그레이션

1.0.x 세팅 가이드에서는 프로덕트 측에 `ILauncher` / `Launcher`를 구현하고 Unity의 `SceneManager`를 직접 호출했습니다. 1.1.0에서는 다음과 같이 대체합니다.

1. 프로덕트의 `ILauncher` / `Launcher`를 삭제하고 `IApplicationLaunchProcess` 구현으로 옮깁니다.
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - `TransitionNextScene()`의 전환 대상 → `GetEntryTransitionData()`
   - `Reboot()` 안에서 `PreReboot()` 전에 수행하던 정리 → `OnPreReboot()`
2. `ProductLifetimeScope`에 `ApplicationLauncher`를 등록합니다.
3. `ProductEntryPoint`와 재시작을 호출하던 부분을 `IApplicationLauncher`로 대체합니다.
4. Launcher 씬이 Build Settings의 index 0에 있는지 확인합니다.
