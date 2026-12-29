# Step 6: シーンファイルの作成と Build Settings への登録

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

### 6-1. シーンファイルの作成

**Empty** テンプレートからシーンを 3 つ作成し、`Assets/YourProduct/Runtime/Scene` に保存します。

```
Scene/
├── Launcher.unity                       （Step 5）
├── MainScene/
│   ├── Title/Title.unity
│   └── Home/Home.unity
└── ModuleScene/
    └── Background/Background.unity
```

メインシーンは画面の内容です。モジュールシーンは、背景やヘッダーのように、複数の画面で共有する部品です。

> 必ず **Empty** テンプレートを使ってください。ほかのテンプレートは、Lighthouse のカメラスタックに入らないカメラと、2 つ目の Audio Listener を追加します。3D や 2D の世界を映すシーンのカメラの追加方法は、[SceneCameraManager](../readme.md#scenecameramanager) を見てください。

Lighthouse の `SceneIdGenerator` は、シーンのパスに含まれるキーワードで種別を判別します。

| 種別 | パスに含まれるキーワード | 例 |
|---|---|---|
| メインシーン | `MainScene` | `Assets/.../Scene/MainScene/Home/Home.unity` |
| モジュールシーン | `ModuleScene` | `Assets/.../Scene/ModuleScene/Background/Background.unity` |

キーワードはパスのどこにあってもかまいません。両方のキーワードがパスにあるシーンは、両方の種類の ID を持ちます。使わないほうの ID があっても害はありません。

### 6-2. シーンの登録

1. Unity メニューから **File > Build Profiles** を開き、**Scene List** を選択します。このガイドでは、この一覧を Build Settings と呼びます。
2. シーンファイルを一覧にドラッグ＆ドロップします。
3. `Launcher` シーンを **index 0** に配置します。

```
Scene List:
  0: Assets/.../Scene/Launcher.unity          ← 必ず先頭に置く
  1: Assets/.../Scene/MainScene/Title/Title.unity
  2: Assets/.../Scene/MainScene/Home/Home.unity
  3: Assets/.../Scene/ModuleScene/Background/Background.unity
```

> この一覧を変更すると、`SceneIdGenerator` が `LighthouseGenerated` フォルダの `YourProductMainSceneId` / `YourProductModuleSceneId` クラスを自動的に再生成します。ID の名前は、シーンファイルの名前と同じです。番号は一覧の順番で決まり、並べ替えると変わります。ID を保存するときは、番号ではなく `Name` を使ってください。

### 6-3. 手動生成

自動生成が走らない場合は、以下のメニューから手動で実行できます。

- **Lighthouse > Generate > Auto > Generate "MainSceneId" manually**
- **Lighthouse > Generate > Auto > Generate "ModuleSceneId" manually**
