# Step 3: TextTable 설정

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

> TextTable을 사용하지 않는 경우 이 단계를 건너뛰세요.

### 3-1. TextTableEditorSettings 생성

Unity 메뉴에서 **Lighthouse > TextTable > Open Editor** 를 선택합니다.  
`Assets/Settings/Lighthouse/TextTableEditorSettings.asset`이 자동으로 생성됩니다.

Inspector에서 다음 항목을 확인·변경합니다:

| 필드 | 설명 | 기본값 |
|---|---|---|
| Text Table Folder Path | TSV 파일 저장 경로 | `Assets/StreamingAssets/TextTables` |

### 3-2. 첫 번째 텍스트 파일 생성

텍스트는 언어별로 `{테이블 이름}.{언어 코드}.tsv`라는 이름의 파일에 적습니다. 첫 줄은 헤더입니다. 둘째 줄부터는 키, 탭, 텍스트 순서로 적습니다. 공백이 아니라 실제 탭 문자를 사용하세요. 탭이 없는 줄은 건너뛰며, 앱에는 텍스트 대신 키가 표시됩니다.

`Assets/StreamingAssets/TextTables/Global.en.tsv`

```tsv
key	text
TitleStart	Start
HomeOpenDialog	Open a dialog
DialogClose	Close
```

`Assets/StreamingAssets/TextTables/Global.ja.tsv`

```tsv
key	text
TitleStart	スタート
HomeOpenDialog	ダイアログを開く
DialogClose	閉じる
```

이후에는 TextTable 창에서 편집할 수 있습니다.

### 3-3. ITextTableLoader 구현

텍스트를 어디에서 읽어 올지는 패키지가 정하지 않습니다. 프로덕트가 `ITextTableLoader`를 구현하여 읽습니다. 다음 구현은 위의 파일을 모든 플랫폼에서 읽을 수 있습니다:

```csharp
// Assets/YourProduct/Runtime/Scripts/Infrastructure/TextTableLoader.cs
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using LighthouseExtends.TextTable;
using UnityEngine;
using UnityEngine.Networking;

namespace YourProduct.Infrastructure
{
    public sealed class TextTableLoader : ITextTableLoader
    {
        // 새 테이블을 만들면 여기에 이름을 추가합니다. Android와 WebGL에서는 StreamingAssets 안의 파일 목록을 얻을 수 없습니다.
        static readonly string[] TableNames = { "Global" };

        public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(string languageCode, CancellationToken cancellationToken)
        {
            var texts = new Dictionary<string, string>();
            foreach (var tableName in TableNames)
            {
                var path = $"{Application.streamingAssetsPath}/TextTables/{tableName}.{languageCode}.tsv";
                AddTexts(await ReadFile(path, cancellationToken), texts);
            }

            return texts;
        }

        static async UniTask<string> ReadFile(string path, CancellationToken cancellationToken)
        {
            // Android와 WebGL에서는 경로가 URL이므로 UnityWebRequest로만 읽을 수 있습니다.
            if (!path.Contains("://"))
            {
                return File.ReadAllText(path);
            }

            using var request = UnityWebRequest.Get(path);
            await request.SendWebRequest().ToUniTask(cancellationToken: cancellationToken);
            return request.downloadHandler.text;
        }

        static void AddTexts(string tsv, Dictionary<string, string> texts)
        {
            var lines = tsv.Split('\n');

            // 첫 줄은 헤더입니다.
            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i].TrimEnd('\r');
                var tab = line.IndexOf('\t');
                if (tab > 0)
                {
                    texts[line.Substring(0, tab)] = line.Substring(tab + 1);
                }
            }
        }
    }
}
```

> `SupportedLanguageSettings`([Step 4](./step4.md))에 적은 언어의 파일은 모두 있어야 합니다. 파일이 없으면 알아차릴 수 있도록 예외가 발생합니다.
