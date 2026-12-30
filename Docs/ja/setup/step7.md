# Step 7: シーンスクリプトの生成

## セットアップガイド — 目次

- [Step 1: 設定ファイルの生成と初期設定](./step1.md)
- [Step 2: ScreenStack の設定](./step2.md)
- [Step 3: TextTable の設定](./step3.md)
- [Step 4: VContainer LifetimeScope の実装](./step4.md)
- [Step 5: Launcher シーンと起動処理](./step5.md)
- [Step 6: シーンファイルの作成と Build Settings への登録](./step6.md)
- [Step 7: シーンスクリプトの生成](./step7.md)
- [Step 8: シーンの接続とアプリの起動](./step8.md)
- [Step 9: ダイアログ（ScreenStack）](./step9.md)

---

### 7-1. スクリプトの生成

Lighthouse にはシーンのボイラープレートを生成するエディターウィンドウが付属しています。

**Lighthouse > Generate > Open Scene scripts generator** を開き、次のシーンごとに **Generate** を押します。

| Scene Type | Template Preset | Base Class | Scene Name |
|---|---|---|---|
| `MainScene` | メインシーン用のデフォルト | `CanvasMainSceneBase` | `Title` |
| `MainScene` | メインシーン用のデフォルト | `CanvasMainSceneBase` | `Home` |
| `ModuleScene` | モジュールシーン用のデフォルト | `CanvasModuleSceneBase` | `Background` |

シーン名は、[Step 6](./step6.md) のシーンファイルの名前と同じにしてください。生成されるスクリプトが、その名前の ID を使うためです。

UI のあるシーンには `CanvasMainSceneBase` / `CanvasModuleSceneBase` を、Canvas を使わないシーンには `MainSceneBase` / `ModuleSceneBase` を使います。

> コンパイルエラーがある間は、このウィンドウは使えません。基底クラスを、コンパイル済みのスクリプトから読み取るためです。

### 7-2. 生成されるファイル

スクリプトは、**Scene Script Output Directory Asset** に指定したフォルダに生成されます。シーン `Home` の場合は次のとおりです。

| `MainScene/Home/` のファイル | 役割 |
|---|---|
| `HomeScene.cs` | シーンクラス。ID と遷移データ（`HomeScene.HomeTransitionData`）を持ち、シーンの準備時と入場時にプレゼンターを呼ぶ |
| `HomeLifetimeScope.cs` | シーンの DI スコープ。ほかの 3 つのクラスを登録する |
| `HomePresenter.cs`、`IHomePresenter.cs` | シーンのロジック。`Setup()` は一度だけ、`OnEnter()` はシーンに入るたびに呼ばれる |
| `HomeView.cs`、`IHomeView.cs` | シーンの UI への参照 |

モジュールシーンのファイルも同じ構成です。シーンクラスは `BackgroundModuleScene` で、遷移データはありません。モジュールシーンは、メインシーンの遷移に追随します。

これらのファイルはプロダクトのものなので、自由に変更してください。変更したシーンについて、もう一度 **Generate** を押すと、上書きされるファイルの一覧がダイアログに表示されます。**Cancel** を押すと、どのファイルも変わりません。

> 自分で作った抽象基底クラスは、そのまま **Base Class** の選択肢に出ます。  
> 別の構成のスクリプトを生成したいときは、**Assets > Create > Lighthouse > Scene Script Template** でテンプレートを作り、`GenerateSettings` の **Scene Script Templates** に追加します。使えるプレースホルダーは、テンプレートの Inspector に表示されます。
