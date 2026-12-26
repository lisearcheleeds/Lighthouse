# Lighthouse — 세팅 가이드

이 가이드는 새 프로젝트가 동작하는 앱이 되기까지의 과정을 설명합니다. 타이틀 씬, 배경 모듈이 있는 홈 씬, 다이얼로그를 만듭니다.  
위에서부터 순서대로 진행하세요. 각 단계가 끝나면 프로젝트가 컴파일되는 상태가 됩니다. 스크립트를 생성하는 창은 컴파일되는 상태가 아니면 사용할 수 없습니다.

## 시작하기 전에

- Unity 6000.0 이상에서 URP 프로젝트를 만듭니다. 예를 들어 **Universal 3D** 템플릿을 사용합니다.
- [README](../../README.ko.md#설치)의 설명대로 버전 1.2.0 이상의 패키지를 설치합니다. 이 가이드에서는 모든 패키지를 사용합니다. 최소 구성은 **Lighthouse** 와 **UIComponent** 입니다. UIComponent에는 Lighthouse에 필요한 UI 카메라 오브젝트와 입력 차단기가 들어 있습니다.
- Unity 6의 이전 버전에서는 **GameObject > UI (Canvas)** 메뉴의 이름이 **GameObject > UI** 입니다.
- 코드에서는 `YourProduct`라는 이름을 사용합니다. 자신의 프로덕트 이름으로 바꾸세요.

### 사용하지 않는 패키지 생략하기

이 가이드의 코드에서는 패키지 이름이 붙은 표시가 그 패키지를 위한 부분을 나타냅니다:

- 줄 끝에 있는 주석은 그 줄을 나타냅니다. 예: `using LighthouseExtends.Language; // Language`
- 주석만 있는 줄은 그 아래에 있는 한 묶음의 코드를 나타냅니다.
- `#region`은 `#endregion`까지의 모든 코드를 나타냅니다.

사용하지 않는 패키지의 부분은 적지 마세요. Step 2와 Step 9는 ScreenStack을 위한 단계이고, Step 3은 TextTable을 위한 단계입니다.

## 스타터 프로젝트

[LighthouseQuickPackage](https://github.com/lisearcheleeds/LighthouseQuickPackage)는 이미 설정된 빈 프로젝트입니다. Step 1~5가 끝나 있고, 첫 번째 씬과 다이얼로그용 모듈 씬이 들어 있습니다. 클론한 다음 `YourProduct`를 바꾸고, Step 6부터 자신의 씬을 추가하세요.

---

## 목차

- [Step 1: 설정 에셋 생성](./setup/step1.md)
- [Step 2: ScreenStack 설정](./setup/step2.md)
- [Step 3: TextTable 설정](./setup/step3.md)
- [Step 4: VContainer LifetimeScope 구현](./setup/step4.md)
- [Step 5: Launcher 씬 및 시작 처리](./setup/step5.md)
- [Step 6: 씬 파일 생성 및 Build Settings 등록](./setup/step6.md)
- [Step 7: 씬 스크립트 생성](./setup/step7.md)
- [Step 8: 씬 LifetimeScope 및 기반 클래스 구현](./setup/step8.md)
- [Step 9: 다이얼로그 (ScreenStack)](./setup/step9.md)
