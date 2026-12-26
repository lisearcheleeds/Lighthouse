# Step 3: TextTable の設定

## セットアップガイド — 目次

- [Step 1: 設定ファイルの生成と初期設定](./step1.md)
- [Step 2: ScreenStack の設定](./step2.md)
- [Step 3: TextTable の設定](./step3.md)
- [Step 4: VContainer LifetimeScope の実装](./step4.md)
- [Step 5: Launcher シーンと起動処理](./step5.md)
- [Step 6: シーンファイルの作成と Build Settings への登録](./step6.md)
- [Step 7: シーンスクリプトの生成](./step7.md)
- [Step 8: シーンの LifetimeScope と基底クラスの実装](./step8.md)
- [Step 9: ダイアログ（ScreenStack）](./step9.md)

---

> TextTable を使用しない場合はこの Step をスキップしてください。

### 3-1. TextTableEditorSettings の生成

Unity メニューから **Lighthouse > TextTable > Open Editor** を選択します。  
`Assets/Settings/Lighthouse/TextTableEditorSettings.asset` が自動的に生成されます。

Inspector で以下の項目を確認・変更します。

| フィールド | 説明 | デフォルト |
|---|---|---|
| Text Table Folder Path | TSV ファイルの配置先パス | `Assets/StreamingAssets/TextTables` |

### 3-2. 最初のテキストファイルの作成

テキストは、言語ごとに `{テーブル名}.{言語コード}.tsv` という名前のファイルに書きます。1 行目は見出しです。2 行目からは、キー、タブ、テキストの順に書きます。区切りには、スペースではなくタブ文字を使ってください。タブのない行は読み飛ばされ、アプリにはテキストの代わりにキーが表示されます。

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

以降は TextTable のウィンドウで編集できます。

### 3-3. ITextTableLoader の実装

テキストをどこから読み込むかは、パッケージでは決めていません。プロダクトが `ITextTableLoader` を実装して読み込みます。次の実装は、上のファイルをどのプラットフォームでも読み込めます。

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
        // 新しいテーブルを作ったら、ここに名前を加えます。Android と WebGL では、StreamingAssets の中のファイルを一覧できないためです。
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
            // Android と WebGL ではパスが URL になるので、UnityWebRequest でしか読めません。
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

            // 1 行目は見出しです。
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

> `SupportedLanguageSettings`（[Step 4](./step4.md)）に書いた言語のファイルは、すべて必要です。足りない時は、気付けるように例外になります。
