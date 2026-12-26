# Step 3: TextTable 设置

## 设置指南 — 目录

- [Step 1: 生成设置资源](./step1.md)
- [Step 2: ScreenStack 设置](./step2.md)
- [Step 3: TextTable 设置](./step3.md)
- [Step 4: VContainer LifetimeScope 实现](./step4.md)
- [Step 5: Launcher 场景及启动流程](./step5.md)
- [Step 6: 创建场景文件并注册到 Build Settings](./step6.md)
- [Step 7: 生成场景脚本](./step7.md)
- [Step 8: 场景 LifetimeScope 及基类实现](./step8.md)
- [Step 9: 对话框（ScreenStack）](./step9.md)

---

> 不使用 TextTable 时，可跳过此步骤。

### 3-1. 生成 TextTableEditorSettings

从 Unity 菜单选择 **Lighthouse > TextTable > Open Editor**。  
`Assets/Settings/Lighthouse/TextTableEditorSettings.asset` 将自动生成。

在 Inspector 中确认以下字段，必要时进行修改：

| 字段 | 说明 | 默认值 |
|---|---|---|
| Text Table Folder Path | TSV 文件的存放路径 | `Assets/StreamingAssets/TextTables` |

### 3-2. 创建最初的文本文件

每种语言的文本写在名为 `{表名}.{语言代码}.tsv` 的文件中。第一行是标题行。从第二行开始，每行依次为键、制表符和文本。请使用真正的制表符，而不是空格：没有制表符的行会被跳过，应用中会显示键而不是文本。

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

之后可以在 TextTable 窗口中编辑这些文件。

### 3-3. 实现 ITextTableLoader

从哪里读取文本不由包决定，产品需要通过实现 `ITextTableLoader` 来读取文本。以下实现可以在所有平台上读取上面的文件：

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
        // 创建新表时，请在这里添加它的名称。在 Android 和 WebGL 上无法列出 StreamingAssets 中的文件。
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
            // 在 Android 和 WebGL 上路径是 URL，只能通过 UnityWebRequest 读取。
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

            // 第一行是标题行。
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

> `SupportedLanguageSettings`（[Step 4](./step4.md)）中列出的每种语言的文件都必须存在。缺少文件时会抛出异常，以便及时发现。
