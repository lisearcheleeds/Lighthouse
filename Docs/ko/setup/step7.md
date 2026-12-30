# Step 7: 씬 스크립트 생성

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

### 7-1. 스크립트 생성

Lighthouse에는 씬 보일러플레이트를 생성하는 에디터 창이 포함되어 있습니다.

**Lighthouse > Generate > Open Scene scripts generator** 를 열고, 다음 씬마다 **Generate** 를 누릅니다:

| Scene Type | Template Preset | Base Class | Scene Name |
|---|---|---|---|
| `MainScene` | 메인 씬용 기본값 | `CanvasMainSceneBase` | `Title` |
| `MainScene` | 메인 씬용 기본값 | `CanvasMainSceneBase` | `Home` |
| `ModuleScene` | 모듈 씬용 기본값 | `CanvasModuleSceneBase` | `Background` |

씬 이름은 [Step 6](./step6.md)의 씬 파일 이름과 같아야 합니다. 생성되는 스크립트가 그 이름의 ID를 사용하기 때문입니다.

UI가 있는 씬에는 `CanvasMainSceneBase` / `CanvasModuleSceneBase`를, Canvas를 사용하지 않는 씬에는 `MainSceneBase` / `ModuleSceneBase`를 사용합니다.

> 컴파일 에러가 있는 동안에는 이 창을 사용할 수 없습니다. 기반 클래스를 컴파일된 스크립트에서 읽기 때문입니다.

### 7-2. 생성되는 파일

스크립트는 **Scene Script Output Directory Asset** 에 지정한 폴더에 생성됩니다. 씬 `Home`의 경우는 다음과 같습니다:

| `MainScene/Home/`의 파일 | 역할 |
|---|---|
| `HomeScene.cs` | 씬 클래스. ID와 전환 데이터(`HomeScene.HomeTransitionData`)를 가지며, 씬의 준비 시와 진입 시에 프레젠터를 호출한다 |
| `HomeLifetimeScope.cs` | 씬의 DI 스코프. 나머지 세 클래스를 등록한다 |
| `HomePresenter.cs`, `IHomePresenter.cs` | 씬의 로직. `Setup()`은 한 번만, `OnEnter()`는 씬에 진입할 때마다 호출된다 |
| `HomeView.cs`, `IHomeView.cs` | 씬 UI에 대한 참조 |

모듈 씬의 파일도 같은 구성입니다. 씬 클래스는 `BackgroundModuleScene`이며 전환 데이터는 없습니다. 모듈 씬은 메인 씬의 전환을 따라갑니다.

이 파일들은 프로덕트의 것이므로 자유롭게 수정하세요. 수정한 씬에 대해 **Generate** 를 다시 누르면, 덮어쓰게 될 파일의 목록이 대화 상자에 표시됩니다. **Cancel** 을 누르면 모든 파일이 그대로 유지됩니다.

> 직접 만든 추상 기반 클래스는 **Base Class** 목록에 자동으로 표시됩니다.  
> 다른 구성의 스크립트를 생성하려면 **Assets > Create > Lighthouse > Scene Script Template** 으로 템플릿을 만들고 `GenerateSettings`의 **Scene Script Templates** 에 추가합니다. 사용할 수 있는 플레이스홀더는 템플릿의 Inspector에 표시됩니다.
