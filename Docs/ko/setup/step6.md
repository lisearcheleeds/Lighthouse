# Step 6: 씬 파일 생성 및 Build Settings 등록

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

### 6-1. 씬 파일 생성

**Empty** 템플릿으로 씬을 3개 만들어 `Assets/YourProduct/Runtime/Scene`에 저장합니다:

```
Scene/
├── Launcher.unity                       (Step 5)
├── MainScene/
│   ├── Title/Title.unity
│   └── Home/Home.unity
└── ModuleScene/
    └── Background/Background.unity
```

메인 씬은 화면의 내용입니다. 모듈 씬은 배경이나 헤더처럼 여러 화면이 공유하는 구성 요소입니다.

> 반드시 **Empty** 템플릿을 사용하세요. 다른 템플릿은 Lighthouse의 카메라 스택에 들어가지 않는 카메라와 두 번째 Audio Listener를 추가합니다. 3D나 2D 월드가 있는 씬에 카메라를 추가하는 방법은 [SceneCameraManager](../readme.md#scenecameramanager)를 참조하세요.

Lighthouse의 `SceneIdGenerator`는 씬 경로에 포함된 키워드로 종류를 판별합니다:

| 종류 | 경로에 포함되어야 할 키워드 | 예시 |
|---|---|---|
| 메인 씬 | `MainScene` | `Assets/.../Scene/MainScene/Home/Home.unity` |
| 모듈 씬 | `ModuleScene` | `Assets/.../Scene/ModuleScene/Background/Background.unity` |

키워드는 경로의 어디에 있어도 됩니다. 경로에 두 키워드가 모두 있는 씬은 두 종류의 ID를 모두 가집니다. 사용하지 않는 쪽의 ID가 있어도 문제는 없습니다.

### 6-2. 씬 등록

1. Unity 메뉴에서 **File > Build Profiles** 를 열고 **Scene List** 를 선택합니다. 이 가이드에서는 이 목록을 Build Settings라고 부릅니다.
2. 씬 파일을 목록에 드래그 앤 드롭합니다.
3. `Launcher` 씬을 **index 0** 에 배치합니다.

```
Scene List:
  0: Assets/.../Scene/Launcher.unity          ← 반드시 맨 앞에 배치
  1: Assets/.../Scene/MainScene/Title/Title.unity
  2: Assets/.../Scene/MainScene/Home/Home.unity
  3: Assets/.../Scene/ModuleScene/Background/Background.unity
```

> 이 목록이 변경되면 `SceneIdGenerator`가 `LighthouseGenerated` 폴더의 `YourProductMainSceneId` / `YourProductModuleSceneId` 클래스를 자동으로 재생성합니다. ID의 이름은 씬 파일의 이름과 같습니다. 번호는 목록의 순서로 정해지며, 순서를 바꾸면 달라집니다. ID를 저장할 때는 번호가 아니라 `Name`을 사용하세요.

### 6-3. 수동 생성

자동 생성이 동작하지 않는 경우, 다음 메뉴에서 수동으로 실행할 수 있습니다:

- **Lighthouse > Generate > Auto > Generate "MainSceneId" manually**
- **Lighthouse > Generate > Auto > Generate "ModuleSceneId" manually**
