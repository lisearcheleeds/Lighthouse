# Step 1: 設定ファイルの生成と初期設定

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

### 1-1. フォルダとアセンブリ定義の作成

次のフォルダを作成します。

```
Assets/
└── YourProduct/
    └── Runtime/
        ├── Scene/
        ├── Scripts/
        │   ├── LighthouseGenerated/   ← 生成されるシーン ID とダイアログのファクトリ
        │   └── View/
        │       ├── Dialog/            ← 生成されるダイアログのスクリプト
        │       └── Scene/             ← 生成されるシーンのスクリプト
        └── StaticResources/
```

`Assets/YourProduct/Runtime/Scripts` に、`YourProduct.Runtime` という名前のアセンブリ定義を作成し、内容を次のようにします。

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

> アセンブリ定義は必須です。Unity は Lighthouse のアセンブリを自動では参照しないので、アセンブリ定義の外にあるスクリプトからは使えません（`CS0246`）。生成されるスクリプトも、同じ理由でこのフォルダの中に置く必要があります。  
> 入れていないパッケージへの参照が残っていても問題ありません。

### 1-2. GenerateSettings の生成

Unity メニューから **Lighthouse > Settings > GenerateSettings** を選択します。

`Assets/Settings/Lighthouse/GenerateSettings.asset` が生成されます。

Inspector で以下の項目を設定します。

| フィールド | 説明 | このガイドでの値 |
|---|---|---|
| Product Name Space | 生成されるクラスのルート名前空間 | `YourProduct` |
| Generated File Directory Asset | シーン ID の出力先フォルダ。空の間は、シーン ID は生成されません | `Scripts/LighthouseGenerated` |
| Main Scene Id Prefix | MainSceneId クラスのプレフィックス | `YourProduct` |
| Module Scene Id Prefix | ModuleSceneId クラスのプレフィックス | `YourProduct` |
| Scene Script Output Directory Asset | シーンスクリプトの出力先フォルダ | `Scripts/View/Scene` |
| Scene Script Templates | シーンスクリプトの生成に使うテンプレートアセット | デフォルトのまま |

フォルダを指定する 2 つの欄には、フォルダをドラッグ＆ドロップします。

### 1-3. SceneEditSettings の生成

Unity メニューから **Lighthouse > Settings > SceneEditSettings** を選択します。

`Assets/Settings/Lighthouse/SceneEditSettings.asset` が生成されます。

> **補足:** `SceneEditSettings` はエディター起動時に自動生成されることもあります。  
> 既にファイルが存在する場合は上書きされません。

Inspector で以下の項目を確認・設定します。

| フィールド | 説明 | デフォルト |
|---|---|---|
| Enable Scene Edit Process | シーン編集時の自動更新の有効/無効 | `true` |
| Canvas Scene Editor Only Object | Canvas シーン編集時のエディター専用オブジェクトの Prefab（後述） | なし |
| Editor Only Object Name | シーンに配置されるオブジェクト名 | `__EditorOnly__` |

### 1-4. CanvasSceneObject と CanvasSceneEditorOnlyObject の Prefab の作成

UI カメラと EventSystem はアプリに 1 つずつあり、すべてのシーンで共有します。これを Prefab にしておくと、エディターでシーンを編集する時にも同じカメラを使えます。

**1. `CanvasSceneObject.prefab` を作成します。** 場所は `Assets/YourProduct/Runtime/StaticResources/LighthouseImplement` です。

```
CanvasSceneObject        LHCanvasSceneObject
├── SceneCamera          Camera, SceneCamera, UICameraFallback
└── EventSystem          EventSystem, InputSystemUIInputModule
```

| コンポーネント | フィールド | 値 |
|---|---|---|
| Camera | Projection | Orthographic |
| Camera | Background Type | Solid Color |
| Camera | Culling Mask | `UI`。ほかのレイヤーを含めると、3D オブジェクトが二重に描画されます |
| SceneCamera | Scene Camera Type | `CameraUI` |
| SceneCamera | Bind Camera | 同じ GameObject の Camera |
| UICameraFallback | Background Color | 黒。シーンの切り替え中、どちらかのシーンが専用のカメラを持っていると、UI はこの色の上に描画されます |
| LHCanvasSceneObject | Ui Camera | `SceneCamera` |
| LHCanvasSceneObject | Ui Event System | `EventSystem` |

> EventSystem は **GameObject > UI (Canvas) > Event System** から作成すると、正しい入力モジュールが付きます。Audio Listener は、アプリ全体でちょうど 1 つ必要です。シーンのカメラに Audio Listener を付けない場合は、Unity が新しいカメラに付けるものを残してください。

**2. `CanvasSceneEditorOnlyObject.prefab` を同じフォルダに作成します。** 1 つ目の Prefab を中に入れます。

```
CanvasSceneEditorOnlyObject      DefaultCanvasSceneEditorOnlyObject
└── CanvasSceneObject            （CanvasSceneObject.prefab のインスタンス）
```

`DefaultCanvasSceneEditorOnlyObject` の **Lh Canvas Scene Object** に、この子オブジェクトを設定します。

**3. `CanvasSceneEditorOnlyObject.prefab` を登録します。** `SceneEditSettings` の **Canvas Scene Editor Only Object** に設定してください。

> `CanvasMainSceneBase` や `CanvasModuleSceneBase` を持つシーン（[Step 8](./step8.md)）を開くと、エディターがこの Prefab をシーンに置きます。そのため、編集中もシーンの UI を UI カメラで確認できます。このオブジェクトはシーンに保存されず、Play Mode には存在しません。`CanvasSceneObject.prefab` は [Step 4](./step4.md) で実行時にも使います。
