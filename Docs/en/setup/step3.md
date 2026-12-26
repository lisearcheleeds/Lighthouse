# Step 3: TextTable Settings

## Setup Guide — Table of Contents

- [Step 1: Generate settings assets](./step1.md)
- [Step 2: ScreenStack settings](./step2.md)
- [Step 3: TextTable settings](./step3.md)
- [Step 4: VContainer LifetimeScope implementation](./step4.md)
- [Step 5: Launcher scene and launch process](./step5.md)
- [Step 6: Create scene files and register them in Build Settings](./step6.md)
- [Step 7: Generate scene scripts](./step7.md)
- [Step 8: Scene LifetimeScope and base class implementation](./step8.md)
- [Step 9: Dialogs (ScreenStack)](./step9.md)

---

> Skip this step if you are not using TextTable.

### 3-1. Generate TextTableEditorSettings

Open **Lighthouse > TextTable > Open Editor** from the Unity menu.  
`Assets/Settings/Lighthouse/TextTableEditorSettings.asset` will be created automatically.

Confirm or update the following field in the Inspector:

| Field | Description | Default |
|---|---|---|
| Text Table Folder Path | Path where TSV files are stored | `Assets/StreamingAssets/TextTables` |

### 3-2. Create the First Text Files

The texts of one language are in files named `{table}.{language}.tsv`. The first line is a header. Every other line has a key, a tab and the text. Use a real tab, not spaces: a line without a tab is skipped, and the app shows the key instead of the text.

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

You can edit them in the TextTable window from now on.

### 3-3. Implement ITextTableLoader

The package does not decide where the texts come from. Your product reads them in an `ITextTableLoader`. This one reads the files above on every platform:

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
        // Add the name of every new table here: a folder in StreamingAssets cannot be listed on Android and WebGL.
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
            // On Android and WebGL the path is a URL, which only UnityWebRequest can read.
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

            // The first line is the header.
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

> The files of every language in `SupportedLanguageSettings` ([step 4](./step4.md)) must exist. A missing file is an exception, so that you notice it.
