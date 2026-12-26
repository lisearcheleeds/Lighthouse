# Step 1: 설정 에셋 생성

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

### 1-1. 폴더와 어셈블리 정의 생성

다음 폴더를 생성합니다:

```
Assets/
└── YourProduct/
    └── Runtime/
        ├── Scene/
        ├── Scripts/
        │   ├── LighthouseGenerated/   ← 생성되는 씬 ID와 다이얼로그 팩토리
        │   └── View/
        │       ├── Dialog/            ← 생성되는 다이얼로그 스크립트
        │       └── Scene/             ← 생성되는 씬 스크립트
        └── StaticResources/
```

`Assets/YourProduct/Runtime/Scripts`에 `YourProduct.Runtime`이라는 이름의 어셈블리 정의를 만들고, 내용을 다음과 같이 작성합니다:

```json
{
    "name": "YourProduct.Runtime",
    "references": [
        "Lighthouse.Runtime",
        "LighthouseExtends.Addressable.Runtime",
        "LighthouseExtends.Animation.Runtime",
        "LighthouseExtends.Font.Runtime",
        "LighthouseExtends.InputLayer.Runtime",
        "LighthouseExtends.Language.Runtime",
        "LighthouseExtends.ScreenStack.Runtime",
        "LighthouseExtends.TextMeshPro.Runtime",
        "LighthouseExtends.TextTable.Runtime",
        "LighthouseExtends.UIComponent.Runtime",
        "UniTask",
        "VContainer",
        "Unity.InputSystem",
        "Unity.TextMeshPro",
        "UnityEngine.UI"
    ]
}
```

> 어셈블리 정의는 필수입니다. Unity는 Lighthouse의 어셈블리를 자동으로 참조하지 않으므로, 어셈블리 정의 밖에 있는 스크립트에서는 사용할 수 없습니다 (`CS0246`). 같은 이유로 생성되는 스크립트도 이 폴더 안에 있어야 합니다.  
> 설치하지 않은 패키지에 대한 참조가 남아 있어도 문제없습니다.

### 1-2. GenerateSettings 생성

Unity 메뉴에서 **Lighthouse > Settings > GenerateSettings** 를 선택합니다.

`Assets/Settings/Lighthouse/GenerateSettings.asset`이 생성됩니다.

Inspector에서 다음 항목을 설정합니다:

| 필드 | 설명 | 이 가이드에서의 값 |
|---|---|---|
| Product Name Space | 생성되는 클래스의 루트 네임스페이스 | `YourProduct` |
| Generated File Directory Asset | 생성되는 씬 ID의 출력 폴더. 이 필드가 비어 있으면 씬 ID가 생성되지 않습니다 | `Scripts/LighthouseGenerated` |
| Main Scene Id Prefix | MainSceneId 클래스 이름의 접두사 | `YourProduct` |
| Module Scene Id Prefix | ModuleSceneId 클래스 이름의 접두사 | `YourProduct` |
| Scene Script Output Directory Asset | 씬 스크립트 출력 폴더 | `Scripts/View/Scene` |
| Scene Script Templates | 씬 스크립트 생성에 사용할 템플릿 에셋 | 기본값 그대로 |

폴더를 지정하는 두 필드에는 폴더를 드래그 앤 드롭합니다.

### 1-3. SceneEditSettings 생성

Unity 메뉴에서 **Lighthouse > Settings > SceneEditSettings** 를 선택합니다.

`Assets/Settings/Lighthouse/SceneEditSettings.asset`이 생성됩니다.

> **참고:** `SceneEditSettings`는 에디터 시작 시 자동 생성될 수 있습니다.  
> 이미 파일이 존재하는 경우 덮어쓰지 않습니다.

Inspector에서 다음 항목을 확인·설정합니다:

| 필드 | 설명 | 기본값 |
|---|---|---|
| Enable Scene Edit Process | 씬 편집 중 자동 업데이트 활성화/비활성화 | `true` |
| Canvas Scene Editor Only Object | Canvas 씬 편집용 에디터 전용 오브젝트 Prefab (아래 참고) | 없음 |
| Editor Only Object Name | 씬에 배치되는 오브젝트 이름 | `__EditorOnly__` |

### 1-4. CanvasSceneObject 및 CanvasSceneEditorOnlyObject Prefab 생성

UI 카메라와 EventSystem은 앱에 하나씩 있으며 모든 씬이 공유합니다. 이것을 Prefab으로 만들어 두면 에디터에서 씬을 편집할 때도 같은 카메라를 사용할 수 있습니다.

**1. `CanvasSceneObject.prefab`을 만듭니다.** 위치는 `Assets/YourProduct/Runtime/StaticResources/LighthouseImplement`입니다:

```
CanvasSceneObject        LHCanvasSceneObject
├── SceneCamera          Camera, SceneCamera, UICameraFallback
└── EventSystem          EventSystem, InputSystemUIInputModule
```

| 컴포넌트 | 필드 | 값 |
|---|---|---|
| Camera | Projection | Orthographic |
| Camera | Background Type | Solid Color |
| Camera | Culling Mask | `UI`. 다른 레이어를 포함하면 3D 오브젝트가 두 번 그려집니다 |
| SceneCamera | Scene Camera Type | `CameraUI` |
| SceneCamera | Bind Camera | 같은 GameObject의 Camera |
| UICameraFallback | Background Color | 검은색. 두 씬 중 하나에 전용 카메라가 있으면, 씬이 바뀌는 동안 UI는 이 색 위에 그려집니다 |
| LHCanvasSceneObject | Ui Camera | `SceneCamera` |
| LHCanvasSceneObject | Ui Event System | `EventSystem` |

> EventSystem은 **GameObject > UI (Canvas) > Event System** 으로 만들면 올바른 입력 모듈이 붙습니다. Audio Listener는 앱 전체에 정확히 하나가 필요합니다. 씬의 카메라에 Audio Listener를 붙이지 않는다면, Unity가 새 카메라에 붙여 주는 것을 그대로 두세요.

**2. `CanvasSceneEditorOnlyObject.prefab`을 같은 폴더에 만듭니다.** 안에 첫 번째 Prefab을 넣습니다:

```
CanvasSceneEditorOnlyObject      DefaultCanvasSceneEditorOnlyObject
└── CanvasSceneObject            (CanvasSceneObject.prefab의 인스턴스)
```

이 자식 오브젝트를 `DefaultCanvasSceneEditorOnlyObject`의 **Lh Canvas Scene Object** 에 설정합니다.

**3. `CanvasSceneEditorOnlyObject.prefab`을 등록합니다.** `SceneEditSettings`의 **Canvas Scene Editor Only Object** 에 설정하세요.

> `CanvasMainSceneBase`나 `CanvasModuleSceneBase`가 있는 씬([Step 8](./step8.md))을 열면 에디터가 이 Prefab을 씬에 배치합니다. 그래서 편집 중에도 씬의 UI를 UI 카메라로 확인할 수 있습니다. 이 오브젝트는 씬에 저장되지 않으며 Play Mode에는 존재하지 않습니다. `CanvasSceneObject.prefab`은 [Step 4](./step4.md)에서 런타임에도 사용합니다.
