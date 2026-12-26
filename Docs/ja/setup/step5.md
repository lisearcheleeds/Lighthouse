# Step 5: Launcher シーンと起動処理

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

### 5-1. Launcher シーンの作成

Launcher シーンはアプリケーションの**エントリーポイントとなるシーン**です。  
Unity 起動時に最初にロードされ、VContainer が `RootLifetimeScope` を生成する起点となります。  
シーン自体にゲームロジックは持たせず、極力空に保ちます。

**File > New Scene** で **Empty** テンプレートからシーンを作成し、`Assets/YourProduct/Runtime/Scene/Launcher.unity` として保存します。

Lighthouse は **Build Settings の index 0 のシーンを Launcher シーンとして扱います**（[Step 6](./step6.md) 参照）。シーン名の設定は不要です。

### 5-2. 起動と再起動の流れ

起動・再起動の手順は Lighthouse の `IApplicationLauncher`（実装は `ApplicationLauncher`）が持ちます。  
プロダクトは `IApplicationLaunchProcess` を実装し、各タイミングで行う処理だけを書きます。

```
Launch()                                   Reboot()
  ├── OnFirstLaunch()  ※初回だけ            ├── 実行中のシーン遷移の完了を待つ
  ├── OnLaunch()                             ├── 表示中のシーンの SaveSceneState()
  ├── 最初のシーンへ遷移                     ├── OnPreReboot()
  │     (GetEntryTransitionData)             ├── シーンの OnLeave() と OnUnload()
  └── Launcher シーンをアンロード            ├── Launcher シーンを Single でロード
                                             ├── OnFirstLaunch()  ※まだ成功していない場合だけ
                                             ├── OnLaunch()
                                             ├── 最初のシーンへ遷移
                                             └── Launcher シーンをアンロード
```

- `Launch()` / `Reboot()` は、最初のシーンへの遷移と Launcher シーンのアンロードが**終わってから**完了します。
- `IApplicationLaunchProcess` の各処理と最初の遷移の例外は、そのまま呼び出し元に伝わります。自動リトライはしません。
- `Reboot()` では Root / Product の LifetimeScope は作り直しません（`DontDestroyOnLoad` のまま残ります）。

`IApplicationLaunchProcess` には次のメソッドがあります。

```csharp
public interface IApplicationLaunchProcess
{
    UniTask OnFirstLaunch(CancellationToken cancellationToken);  // アプリ起動中に一度だけ必要な処理
    UniTask OnLaunch(CancellationToken cancellationToken);       // 起動・再起動のたびに行う処理
    UniTask OnPreReboot(CancellationToken cancellationToken);    // 再起動前のプロダクト側の後片付け
    TransitionDataBase GetEntryTransitionData();                 // 最初に遷移するシーン
}
```

実装には最初のシーンの名前が必要なので、[Step 8](./step8.md) で作ります。

> `IApplicationLaunchProcess` の実装に `IApplicationLauncher` を注入しないでください。循環参照になります。

### 5-3. 最初の起動に失敗した時

`OnFirstLaunch`、`OnLaunch`、最初の遷移のどれかが例外を投げると（通信ができない場合など）、`Launch()` はその例外を投げ、アプリは空の Launcher シーンに残ります。`Launch()` は一度しか呼べません。失敗したあとは `Reboot()` でやり直します。

起動が失敗することがある場合は、[Step 8](./step8.md) が終わってから次のように変えます。`ProductEntryPoint` の `await applicationLauncher.Launch(cancellation);` を `await LaunchWithRetry(cancellation);` に変え、次のメソッドを加えます。`using System;` と `using UnityEngine;` が必要です。`launchErrorView` は、自分で作るクラスを表しています。

```csharp
async UniTask LaunchWithRetry(CancellationToken cancellation)
{
    var isFirst = true;
    while (true)
    {
        try
        {
            await (isFirst ? applicationLauncher.Launch(cancellation) : applicationLauncher.Reboot(cancellation));
            return;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Debug.LogException(e);
        }

        isFirst = false;

        // 再試行ボタンのある画面を表示します。Reboot は Launcher シーンを読み込み直すので、この画面は Launcher シーンの外に置いてください。
        await launchErrorView.WaitForRetryClick(cancellation);
    }
}
```

### 5-4. 再起動する

タイトルへ戻る、遷移中に例外が起きた、などの場面で `IApplicationLauncher.Reboot()` を呼びます。

```csharp
try
{
    await sceneManager.TransitionScene(new HomeScene.HomeTransitionData());
}
catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))
{
    // 遷移中の例外のあとはシーンとデータの整合性が保証されないため、再起動する
    await applicationLauncher.Reboot();
}
```

- 遷移の途中でアプリ（エディターでは Play Mode）が終わると、遷移は `OperationCanceledException` を投げます。これは失敗ではないので、上の例のように再起動の対象から除いてください。
- 別の遷移や再起動の実行中に呼んだ場合など、始められない要求は `LHSceneTransitionRefusedException` で断られます（[一覧](../readme.md#断られた要求)）。何も変わっていないので、これも除いてください。
- シーン遷移中に呼ばれた場合は、遷移が終わるのを待ってから再起動します。そのため、`OnEnter` などシーン遷移の処理の中から `Reboot()` を **await しないでください**（遷移が終わらず待ち続けます）。そこから呼ぶ場合は `Reboot().Forget()` とします。
- 再起動中にもう一度 `Reboot()` を呼ぶと、実行中の再起動の完了を一緒に待ちます。再起動が二重に走ることはありません。
- `Reboot()` を呼んでから Launcher シーンを読み込むまでの間は、入力が止まり、新しい遷移は断られます。
- シーンの後片付けは `OnLeave` と `OnUnload` に書きます。再起動の前にも、遷移の時と同じように呼ばれます。通信の切断は、シーンの保存が終わった後に呼ばれる `OnPreReboot` で行います。
- 保存や離脱の途中でシーンが例外を投げても、ログに出して再起動を続けます。`OnLeave` と `OnUnload` を待つのは、合わせて 5 秒までです。
- `Reboot()` に渡した `CancellationToken` は、`OnPreReboot` が終わるまで有効です。その後は無視されるので、シーンの `destroyCancellationToken` を渡しても、再起動は途中で止まりません。
- `Launch()` の実行中に `Reboot()` を呼ぶと `InvalidOperationException` になります。`Launch()` が例外で終わったあとなら `Reboot()` を呼べます。
- `Launch()` を二度呼ぶと `InvalidOperationException` になります。
- `ISceneManager.PreReboot()` を直接呼ぶ必要はありません。シーン遷移中に呼ぶと `InvalidOperationException` になります。

### 5-5. 起動フローの全体像

```
Unity 起動
  └── Launcher シーンのロード（index 0）
        └── VContainerSettings が RootLifetimeScope Prefab を自動でインスタンス化
              └── RootEntryPoint.Start()
                    └── ProductLifetimeScope Prefab を子スコープとしてインスタンス化
                          └── ProductEntryPoint.StartAsync()
                                ├── シーンマネージャーに親スコープを登録
                                ├── 言語の初期化
                                └── IApplicationLauncher.Launch()
                                      ├── OnFirstLaunch / OnLaunch
                                      └── 最初のシーンへ遷移 → Launcher シーンをアンロード
```

### 1.0.x からの移行

1.0.x のセットアップガイドでは、プロダクト側に `ILauncher` / `Launcher` を実装し、Unity の `SceneManager` を直接呼んでいました。1.1.0 からは Lighthouse がこれを行います。次のように置き換えてください。

1. プロダクトの `ILauncher` / `Launcher` を削除し、`IApplicationLaunchProcess` の実装に移します。
   - `FirstLaunchProcess()` → `OnFirstLaunch()`
   - `LaunchProcess()` → `OnLaunch()`
   - `TransitionNextScene()` の遷移先 → `GetEntryTransitionData()`
   - `Reboot()` 内で `PreReboot()` の前に行っていた後片付け → `OnPreReboot()`
2. `ProductLifetimeScope` に `ApplicationLauncher` を登録します。
3. `ProductEntryPoint` と再起動を呼んでいた箇所を `IApplicationLauncher` に置き換えます。
4. Launcher シーンが Build Settings の index 0 にあることを確認します。
