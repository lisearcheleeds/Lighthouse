# Lighthouse — 機能リファレンス

## 目次

- [シーンシステム](#シーンシステム)
  - [登録](#登録)
  - [SceneGroup](#scenegroup)
  - [TransitionDataBase](#transitiondatabase)
  - [シーン基底クラス](#シーン基底クラス)
  - [SceneBase ライフサイクル](#scenebase-ライフサイクル)
  - [遷移タイプ](#遷移タイプ)
  - [遷移フェーズパイプライン](#遷移フェーズパイプライン)
  - [シーンのインターセプト](#シーンのインターセプト)
  - [戻るナビゲーション](#戻るナビゲーション)
  - [現在のメインシーン](#現在のメインシーン)
  - [断られた要求](#断られた要求)
  - [取り消された遷移](#取り消された遷移)
  - [起動と再起動](#起動と再起動)
  - [SceneCameraManager](#scenecameramanager)
  - [Play Mode の開始シーン（エディター専用）](#play-mode-の開始シーンエディター専用)
  - [Play Mode 開始時のコンパイルの見張り（エディター専用）](#play-mode-開始時のコンパイルの見張りエディター専用)
- [ScreenStack](#screenstack)
  - [IScreenStackModule API](#iscreenstackmodule-api)
  - [呼び出しが失敗したとき](#呼び出しが失敗したとき)
  - [IScreenStackData](#iscreenstackdata)
  - [ScreenStackBase ライフサイクル](#screenstackbase-ライフサイクル)
  - [Suspend / Resume](#suspend--resume)
  - [ScreenStackModuleProxy](#screenstackmoduleproxy)
  - [コード生成](#コード生成)
- [Addressable](#addressable)
- [Animation](#animation)
- [Language](#language)
- [Font](#font)
- [TextTable](#texttable)
- [TextMeshPro](#textmeshpro)
- [InputLayer](#inputlayer)
- [UIComponent](#uicomponent)

---

## シーンシステム

**パッケージ:** `com.lisearcheleeds.lighthouse`  
**追加の依存パッケージ:** VContainer · UniTask

シーンシステムはフレームワークのコアです。シーンをスタックで管理し、遷移を非同期フェーズパイプラインで実行します。

### 登録

シーンの親になるスコープに、次のものをすべて登録します。足りないものがあると、起動時に VContainer が例外で知らせます。

```csharp
// Lighthouse のクラス
builder.Register<SceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneTransitionController>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionContextFactory>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<DefaultSceneTransitionSequenceProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<MainSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ModuleSceneManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<SceneCameraManager>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();

// プロダクトのクラス: ISceneGroupProvider と IApplicationLaunchProcess
builder.Register<SceneGroupProvider>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();

// ICanvasSceneObject（UI カメラ）と IInputBlocker。この 2 つは UIComponent パッケージの LHCanvasSceneObject と LHInputBlocker です
builder.RegisterComponentInNewPrefab(canvasSceneObjectPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
builder.RegisterComponentInNewPrefab(inputBlockerPrefab, Lifetime.Singleton).DontDestroyOnLoad().AsImplementedInterfaces();
```

これらのクラスと Prefab は [セットアップガイド](./setup.md) で作成します。

---

### SceneGroup

`SceneGroup` は、同時にロード・アンロードされるシーンのまとまりを表すクラスです。1 つ以上の **メインシーン** と、それぞれに対応する **モジュールシーン** の組み合わせで構成されます。

```csharp
// 例: SceneGroup の定義 (ISceneGroupProvider を実装してDIに登録)
new SceneGroup(new Dictionary<MainSceneId, ModuleSceneId[]>
{
    { YourProductMainSceneId.Home,    new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Setting, new[] { YourProductModuleSceneId.Header, YourProductModuleSceneId.Footer } },
    { YourProductMainSceneId.Detail,  new[] { YourProductModuleSceneId.Header } },
});
```

`SceneGroup` のメインシーンは、グループに入るときにすべてロードされ、グループを出るまで残ります。そのため、グループの粒度によってパフォーマンスとメモリのバランスを調整できます。

モジュールシーンは、表示中のメインシーンに合わせてロードされます。次のメインシーンが使わないモジュールは、同じグループの中でもアンロードされ、必要になるともう一度ロードされます。上の例では、`Detail` から `Home` への遷移のたびに `Footer` をロードします。グループ内の遷移で何もロードしたくないときは、メインシーンのモジュールの組み合わせをそろえてください。

表示していないメインシーンは無効になっているので、`Update` は呼ばれません。一方、VContainer のエントリポイント（`ITickable` など）はゲームオブジェクトに属さないので、シーンがロードされている間は動き続けます。`OnEnter` の前と `OnLeave` の後は、何もしないようにしてください。

---

### TransitionDataBase

遷移先を指定するデータクラスの基底クラスです。遷移ごとに派生クラスを作成します。

```csharp
public class HomeTransitionData : TransitionDataBase
{
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    // CanTransition = false にすると、このデータへの遷移も戻る遷移も行わない（例外にはならずスキップ）
    // CanBackTransition = false にすると戻る遷移のスタック対象から除外される

    // 遷移前に非同期処理が必要な場合はオーバーライドする
    // LHSceneInterceptException をスローすると別シーンへリダイレクトできる
    public override async UniTask LoadSceneState(
        TransitionDirectionType direction, CancellationToken ct)
    {
        // 例: 認証チェックしてログイン画面へリダイレクト
        if (!await authService.IsLoggedIn(ct))
            throw new LHSceneInterceptException(new LoginTransitionData());
    }
}
```

| プロパティ / メソッド | 説明 |
|---|---|
| `MainSceneId` | 遷移先のメインシーンID |
| `CanTransition` | `false` にすると、このデータへは行かない。`TransitionScene` は何もせずに戻り（例外にはならない）、`BackScene` では戻り先候補から除外 |
| `CanBackTransition` | `false` にすると BackScene で戻り先候補から除外 |
| `LoadSceneState(direction, ct)` | 遷移直前の非同期処理。インターセプトもここで行う |

---

### シーン基底クラス

#### MainSceneBase\<TTransitionData\>

メインシーンに付与する MonoBehaviour の基底クラスです。

```csharp
public class HomeScene : MainSceneBase<HomeTransitionData>
{
    // このコンポーネントを置いたシーンの ID にする
    public override MainSceneId MainSceneId => YourProductMainSceneId.Home;

    protected override async UniTask OnEnter(
        HomeTransitionData data, ISceneTransitionContext context, CancellationToken ct)
    {
        // 遷移データを使った初期化
    }

    // 離脱前に状態を保存したい場合はオーバーライド
    // ここでは別シーンへリダイレクトできない（できるのは TransitionDataBase.LoadSceneState だけ）
    public override UniTask SaveSceneState(CancellationToken ct) => UniTask.CompletedTask;
}
```

`OnEnter` は、このコンポーネントを置いたゲームオブジェクトを有効にし、`OnLeave` は無効にします。シーンに表示するものは、すべてその子にしてください。シーンファイルにある他のルートオブジェクトは、同じグループの別のシーンを表示している間も有効なままです。

#### CanvasMainSceneBase\<TTransitionData\>

UI Canvas を持つメインシーン向けの基底クラスです。`CanvasGroup` のアルファ値を自動制御します（ロード時=0、入場時=1、離脱時=0）。`CanvasGroup` と `SceneCanvasInitializer` コンポーネントが必要です。

`SceneCanvasInitializer` は、一覧にある Canvas に UI 用カメラを割り当てます。**Plane Distance** は、このカメラから Canvas までの距離です。一覧のすべての Canvas に使います。`0` のときは、それぞれの Canvas の値を変えません。

#### ModuleSceneBase

複数のメインシーンで共有されるモジュールシーン（ヘッダー・フッター等）の基底クラスです。`SceneTransitionDiff` に基づいてゲームオブジェクトの Active を自動で切り替えます。

フックは、どの遷移でも呼ばれます。表示されたままのモジュールでも同じです。

- `Cross`: `OnEnter`、`InAnimation` と `OutAnimation`、`OnLeave` の順。同じ `SceneGroup` の中では、出入りするモジュールでもすべて呼ばれる
- `Exclusive`: `OutAnimation`、`OnLeave`、`OnEnter`、`InAnimation` の順

そのため、`OnEnter` で有効にして `OnLeave` で無効にするものは、`Cross` の遷移の後、モジュールが表示されていても無効になります。`OnEnter` で始める購読は、`OnLeave` で解除する前にもう一度始まります。このように対になる処理は、`OnSetup` と `OnDestroy` で行ってください。モジュールが本当に出入りするかどうかは、`SceneTransitionDiff` で分かります。アニメーションの例です。

```csharp
// 表示されたままのヘッダーは、アニメーションしない
public override void ResetInAnimation(ISceneTransitionContext context)
{
    if (IsNew(context))
    {
        animator.ResetInAnimation();
    }
}

protected override UniTask InAnimation(ISceneTransitionContext context)
{
    return IsNew(context) ? animator.InAnimation() : UniTask.CompletedTask;
}

protected override UniTask OutAnimation(ISceneTransitionContext context)
{
    var isLeaving = context.SceneTransitionDiff.DeactivateSceneModuleIds.Contains(ModuleSceneId);
    return isLeaving ? animator.OutAnimation() : UniTask.CompletedTask;
}

bool IsNew(ISceneTransitionContext context)
{
    return context.SceneTransitionDiff.ActivateSceneModuleIds.Contains(ModuleSceneId);
}
```

#### CanvasModuleSceneBase

`CanvasGroup` アルファ制御付きのモジュールシーン基底クラスです。

---

### SceneBase ライフサイクル

全シーン基底クラスが持つライフサイクルフックです。

| メソッド | タイミング | 備考 |
|---|---|---|
| `OnSetup()` | 初回入場時のみ | 一度きりの初期化。注入されたオブジェクトを使える |
| `OnLoad()` | Unity がシーンをロードした直後。描画される前 | デフォルトで `gameObject.SetActive(false)` |
| `OnEnter(context, ct)` | 入場時 | 毎回呼ばれる。TransitionData はここで受け取る |
| `InAnimation(context)` | 入場アニメーション再生時 | `OnBeginInAnimation` / `OnCompleteInAnimation` もあり |
| `OutAnimation(context)` | 離脱アニメーション再生時 | `OnBeginOutAnimation` / `OnCompleteOutAnimation` もあり |
| `OnLeave(context, ct)` | 離脱時 | 再起動の前にも呼ばれる。その時の `context.SceneTransitionDiff.NextMainSceneId` は `null` |
| `OnUnload()` | シーングループのアンロード時 | 再起動の前にも呼ばれる |
| `OnSceneTransitionFinished(diff)` | 遷移の最後。アニメーションの後 | `IsTransition` はまだ `true`。ここから次の遷移を始めるときは、`false` になるまで待つ |
| `ResetInAnimation(context)` | ロードのフェーズの後と `OnEnter` の後 | InAnimation の初期状態にする。どの遷移でも呼ばれる |

`context` (`ISceneTransitionContext`) からは `TransitionData`・`SceneTransitionDiff`・`TransitionDirectionType`・`TransitionType`・`CurrentHistoryEntryId`・`NextHistoryEntryId` などが参照できます。

#### データをロードする場所

| 場所 | タイミング | 次のシーンの状態 |
|---|---|---|
| 遷移データの `LoadSceneState` | 遷移のたび。今のシーンを離れる前 | 同じグループでなければ、まだロードされていない。遷移データには何も注入されない |
| `OnSetup()` | 最初の `OnEnter` の前 | 見えていない |
| `OnEnter(context, ct)` のオーバーライドで、基底メソッドを呼ぶ前 | 入場のたび | 見えていない |
| `OnEnter(data, context, ct)` | その後 | もう見えている |

シーンを有効にするのは、`OnEnter(context, ct)` の基底メソッドです。シーンに必要なものは、それを呼ぶ前にロードしてください。

```csharp
protected override async UniTask OnEnter(ISceneTransitionContext context, CancellationToken ct)
{
    var data = (ShopTransitionData)context.TransitionData;
    items = await itemRepository.LoadItems(data.ShopId, ct);

    // ここでシーンが見えるようになる
    await base.OnEnter(context, ct);
}
```

前のシーンか次のシーンが専用のカメラを持つ場合、その間に UI 用カメラでローディング画面を表示するには `UICameraFallback` が必要です（[SceneCameraManager](#scenecameramanager) を参照）。

---

### 遷移タイプ

`ISceneManager.TransitionScene` の `transitionType` 引数で指定します。

| 値 | 動作 |
|---|---|
| `Auto` (デフォルト) | 同一 SceneGroup 内なら `Cross`、グループをまたぐなら `Exclusive` を自動選択 |
| `Exclusive` | OutAnimation → 旧シーン離脱 → シーンのロード/アンロード → 新シーン入場 → InAnimation の順番で実行 |
| `Cross` | 旧シーンと新シーンを並行して入れ替え。アニメーションをクロスフェードさせる場合に使う |

現在のメインシーンと同じ `MainSceneId` への遷移は `LHSceneTransitionRefusedException` で断られ、始まりません。同じグループ内の遷移として扱われてシーンが作り直されず、シーンが無効になったまま終わるためです。インターセプトのリダイレクト先が現在のシーンの場合は、`InvalidOperationException` になります。`BackScene` は現在のシーンを戻り先に選びません。

---

### 遷移フェーズパイプライン

シーン遷移は **フェーズ** と **ステップ** の 2 層構造になっています。

**Exclusive シーケンス（デフォルト）**

```
SaveCurrentSceneStatePhase  → 現シーンの SaveSceneState を呼ぶ
LoadNextSceneStatePhase     → 次シーンの LoadSceneState を呼ぶ（インターセプト可）
OutAnimationPhase           → 現シーンの OutAnimation を並列実行
LeaveScenePhase             → 現シーンの OnLeave を呼ぶ
LoadSceneGroupPhase         → 次シーングループをアディティブロード
UnloadSceneGroupPhase       → 不要なシーングループをアンロード
EnterScenePhase             → 次シーンの OnEnter を呼び、カメラスタックを再構築
InAnimationPhase            → 次シーンの InAnimation を並列実行
FinishTransitionPhase       → OnSceneTransitionFinished を通知
CleanupPhase                → 使われていないアセットの解放と GC
```

**Cross シーケンス（デフォルト）**

```
SaveCurrentSceneStatePhase
LoadNextSceneStatePhase
LoadSceneGroupPhase
EnterScenePhase
CrossAnimationPhase   → 旧シーンの Out と新シーンの In を並列実行
LeaveScenePhase
UnloadSceneGroupPhase
FinishTransitionPhase
```

`ISceneTransitionSequenceProvider` を独自実装して DI に登録することで、フェーズの順序・内容を自由にカスタマイズできます。

---

### シーンのインターセプト

`LHSceneInterceptException` を使うと、遷移中に別のシーンへリダイレクトできます。

```csharp
// TransitionDataBase.LoadSceneState 内でスロー
public override async UniTask LoadSceneState(TransitionDirectionType dir, CancellationToken ct)
{
    if (!isLoggedIn)
        throw new LHSceneInterceptException(new LoginTransitionData());
}
```

インターセプトは `LoadNextSceneStatePhase` の実行中のみ有効です。他のフェーズでスローした場合は `InvalidOperationException` になります。

リダイレクト先のシーンも、さらにリダイレクトできます。10 回を超えて続くと、遷移は `InvalidOperationException` で失敗します。互いにリダイレクトし合うシーンがあると、いつまでも終わらないためです。

---

### 戻るナビゲーション

`ISceneManager.BackScene()` を呼ぶと、遷移履歴スタックを遡って戻り先を解決します。

- `CanTransition = false` または `CanBackTransition = false` のエントリはスキップされます
- 現在のシーンと同じ `MainSceneId` のエントリも戻り先にしません
- 戻り先が見つからない場合は何もしません。スタックも変わりません（例: A → B（`CanBackTransition = false`）→ A と進んだ後の Back）
- 遷移中（`IsTransition` が `true`）に呼ぶと例外になります（[断られた要求](#断られた要求)）。呼ぶ前に `IsTransition` を確認してください

```csharp
// 前のシーンに戻る
await sceneManager.BackScene();

// 遷移タイプを指定して戻る
await sceneManager.BackScene(TransitionType.Cross);
```

また `TransitionScene` の `backMainSceneId` 引数を指定すると、遷移後にスタックを指定シーンまで切り詰め、遷移先からの `BackScene` で指定シーンに戻るようにできます（特定シーンへのショートカット遷移に便利）。たとえばスタックが A → B → C のときに `backMainSceneId: A` で D へ遷移すると、スタックは A → D になります。指定シーンがスタックにない場合は、遷移を始める前に `LHSceneTransitionRefusedException` を投げます（遷移もスタックの変更も起きません）。遷移先自身のシーンを指定すると、スタック内のそのシーンのエントリとそれより上の履歴を新しいエントリで置き換えます。

#### 履歴エントリと ISceneHistory

戻る履歴の持ち主は `SceneManager` だけです。履歴の各エントリ（1回の訪問）には `SceneHistoryEntryId` が付きます。同じ `MainSceneId` でも、訪問ごとに別の ID です。

- 遷移の `context` には、離れるエントリの `CurrentHistoryEntryId`（最初の遷移では `null`）と、入るエントリの `NextHistoryEntryId` が入ります。Forward では新しい ID、Back では戻り先の訪問の ID です
- 履歴を追いたい拡張は、`ISceneHistory.AddObserver` で `ISceneHistoryObserver` を登録します。履歴から消えたエントリの ID が、エントリごとに1回だけ通知されます。同じ observer の二重登録と、未登録の observer の解除は例外になります
- 通知されるのは、Back で離れたエントリ・戻り先を探す途中で飛ばしたエントリ・インターセプトされた Back の戻り先・`backMainSceneId` で切り詰めたエントリです。遷移が完了した時にまとめて通知します
- `PreReboot()` は、残っている全エントリを通知します。例外で終わった遷移の分は、この時に通知されます
- observer が例外を投げても、遷移は失敗しません。例外をログに出して、残りの observer にも通知します

`ISceneTransitionContextFactory` と `ISceneTransitionController` を独自に実装している場合は、`currentHistoryEntryId` と `nextHistoryEntryId` の引数を追加してください。

---

### 現在のメインシーン

`ISceneManager.CurrentMainSceneId` で、現在のメインシーンの ID を取得できます。

- 遷移が完了したときに更新されます。遷移中は遷移前のシーンの ID のままです
- インターセプトでリダイレクトされた場合は、リダイレクト先の ID になります
- 最初の遷移の前と `PreReboot()` の後は `null` です

---

### 断られた要求

`TransitionScene` / `BackScene` は、次の要求を黙って捨てずに、`LHSceneTransitionRefusedException` で断ります。遷移は始まらず、シーンも履歴も変わりません。

- 別の遷移の実行中（`IsTransition` が `true`）の呼び出し
- 再起動中の呼び出し（`Reboot()` を呼んでから Launcher シーンを読み込むまで）
- 現在のメインシーンへの `TransitionScene`
- 履歴にないシーンを `backMainSceneId` に指定した `TransitionScene`

`LHSceneTransitionRefusedException` は `InvalidOperationException` の派生クラスです。断られた要求は何も壊していないので、`Reboot()` は要りません。

---

### 取り消された遷移

`TransitionScene` / `BackScene` は、遷移が取り消されると `OperationCanceledException` を投げます。取り消されるのは、アプリ（エディターでは Play Mode）が終わったとき、`SceneManager` を持つスコープが破棄されたとき、遷移の中の処理が取り消されたときです。

- `LoadSceneState`・`OnEnter`・`OnLeave` などに渡される `CancellationToken` は、アプリの終了、スコープの破棄、同じ遷移の別の処理の失敗で取り消されます。その中で await する処理に渡してください。シーンを離れても取り消されないので、遷移の後も続く処理には `destroyCancellationToken` を使ってください
- 取り消しは失敗として扱いません。エラーログは出ず、`IsTransition` は `false` に戻り、`CurrentMainSceneId` は遷移前のシーンの ID のままです
- 取り消された `BackScene` では、離れようとしたエントリと戻り先は、すでに履歴から外れています。observer には、次の遷移が完了した時か `PreReboot()` の時に通知されます
- 例外を捕まえて `Reboot()` を呼ぶときは、取り消しと[断られた要求](#断られた要求)を除いてください: `catch (Exception e) when (e is not (OperationCanceledException or LHSceneTransitionRefusedException))`
- アプリが動いている間に自分の処理が取り消された場合（`TaskCanceledException` で知らされるタイムアウトなど）は、シーンの切り替えが途中で止まっていることがあります。呼び出し側が失敗として扱えるように、そこで別の例外を投げてください
- `ISceneTransitionController` を独自に実装している場合は、`OperationCanceledException` を握りつぶさないでください。正常に戻ると、遷移が完了したものとして扱われます

---

### 起動と再起動

`IApplicationLauncher`（実装は `ApplicationLauncher`）がアプリの起動と再起動の手順を持ちます。プロダクトは `IApplicationLaunchProcess` を実装し、各タイミングの処理だけを書きます。Launcher シーンは Build Settings の index 0 のシーンです。

| メソッド | 処理の順番 |
|---|---|
| `Launch()` | `OnFirstLaunch` → `OnLaunch` → `GetEntryTransitionData` のシーンへ遷移 → Launcher シーンをアンロード |
| `Reboot()` | 遷移の完了を待つ → 表示中のシーンの `SaveSceneState` → `OnPreReboot` → 読み込まれているシーンの `OnLeave` と `OnUnload` → Launcher シーンを Single でロード → `OnLaunch` → 遷移 → Launcher シーンをアンロード |

```csharp
builder.Register<ApplicationLauncher>(Lifetime.Singleton).AsImplementedInterfaces();
builder.Register<LaunchProcess>(Lifetime.Singleton).AsImplementedInterfaces();  // IApplicationLaunchProcess の実装

await applicationLauncher.Launch(cancellation);  // ProductEntryPoint から
await applicationLauncher.Reboot();               // タイトルへ戻る、遷移中の例外のあとなど
```

- どちらも遷移と Launcher のアンロードが終わってから完了し、例外は呼び出し元に伝わります。
- `OnFirstLaunch` は一度成功するまで、`Reboot` のたびに再実行されます。
- 再起動中の `Reboot()` は実行中の再起動に合流します。`Launch()` 実行中の `Reboot()` と、二度目の `Launch()` は `InvalidOperationException` です。
- `Reboot()` はシーン遷移の完了を待つため、`OnEnter` などシーン遷移の処理の中から await しないでください（`Forget()` で呼びます）。
- `Reboot()` を呼んでから Launcher シーンを読み込むまでの間は、入力が止まり、新しい遷移は断られます。`OnPreReboot` の中でも遷移はできません。そこで操作を待つダイアログは、`IsSystem` を `true` にしてください。
- 入場が終わっていないシーンは保存しません。`OnEnter` が呼ばれたシーンには、`OnEnter` が失敗していても `OnLeave` を呼びます。
- 保存や離脱の途中でシーンが例外を投げても、ログに出して再起動を続けます。`OnLeave` と `OnUnload` を待つのは、合わせて 5 秒までです。`SaveSceneState` には上限がないので、通信をするときは自分で時間の上限を付けてください。
- `OnPreReboot` が例外を投げると、再起動はそこで終わり、表示中のシーンはそのまま残ります。`Reboot()` に渡した `CancellationToken` で止められるのも、`OnPreReboot` が終わるまでです。その後は無視します。
- `ISceneManager.PreReboot()` はシーン遷移中に呼ぶと `InvalidOperationException` になります。
- `ISceneManager`・`IMainSceneManager`・`IModuleSceneManager`・`ISceneTransitionController` を独自に実装している場合は、`BeginReboot`・`GetLoadedScenes`・`BlockInput`・`UnblockInput` も実装してください。既定の実装のままでは、再起動で `OnLeave` と `OnUnload` が呼ばれず、入力も新しい遷移も止まりません。

詳しくは [セットアップガイド Step 5](./setup/step5.md) を参照してください。

---

### SceneCameraManager

URP のカメラスタックを遷移のたびに自動で再構築します。

- メインシーンが `GetSceneCameraList()` で返したカメラを `SceneCameraType` と `CameraDefaultDepth` でソート
- 先頭のカメラを **Base**、残りを **Overlay** として設定
- UI 用カメラ（Canvas が使う）は常に末尾の Overlay として追加

3D や 2D の世界を映すシーンには、専用のカメラが必要です。Camera のある GameObject に `SceneCamera` を追加し、**Scene Camera Type** と **Bind Camera** を設定して、メインシーンから返します。UI はその上に描画されます。モジュールシーンのカメラは収集されません。

```csharp
public class BattleScene : CanvasMainSceneBase<BattleScene.BattleTransitionData>
{
    [SerializeField] SceneCamera battleCamera;

    public override ISceneCamera[] GetSceneCameraList()
    {
        return new ISceneCamera[] { battleCamera };
    }
}
```

`SceneCamera` は、デフォルトの深度を Camera から取ります。順序を変えたい場合は `ISceneCamera` を実装し、`SceneCameraType` と `CameraDefaultDepth` を返すようにします。

こうしたシーンのカメラが有効なのは、シーンが見えている間だけです。一方、URP は Overlay カメラを、Base カメラと一緒のときしか描画しません。そのため、こうしたシーンを離れてから次のシーンが見えるまでは、何も描画されません。こうしたシーンが、見える前に何かをロードしている間も同じです。**Screen Space - Overlay** の Canvas も描画されず、画面には直前の絵が残ります。再起動の間と、遷移が失敗した後も同じです。

その間にローディング画面やエラーダイアログを出したい場合は、UI 用カメラの GameObject に `UICameraFallback` を追加してください。UI 用カメラをスタックに持つ Base カメラが 1 つも有効でない間、このコンポーネントが UI 用カメラを描画します。プロダクトに深度 0 以下の Base カメラがほかにあれば、UI はその上に重ねて描画されます。なければ、**Background Color** の色の上に単独で描画され、直前の絵は残りません。**Viewport Rect** やレンダラーの種類が違っていて URP が重ねられない場合も、単独で描画されます。UI より手前に出しておきたい Base カメラがプロダクトにある場合は、深度を UI 用カメラより大きい値（100 など）にしてください。

再構築のたびに、スタックは現在のカメラ一覧だけから組み直します。新しい Base カメラは Base として設定した直後にスタックを空にし、その後 Overlay カメラを順に積みます。Inspector でカメラに組んだスタックは使われません。前回の Base カメラは、まだ生きていて新しい Base カメラと別のときだけ空にします（`Exclusive` の遷移で既に破棄されていることがあります）。Overlay カメラは空にしません。

---

### Play Mode の開始シーン（エディター専用）

任意の開いているシーン（たとえばモジュールシーン）から Play Mode に入ると、プロダクトが起動する前にそのシーンの LifetimeScope が構築され、起動が壊れます。`PlayModeStartSceneSettings` を使うと、エディターは常に決まった開始シーンから Play Mode に入ります。

- 設定アセット: `Assets/Settings/Lighthouse/PlayModeStartSceneSettings.asset`（メニュー `Lighthouse/Settings/PlayModeStartSceneSettings`）。`SceneEditSettings` と同じく、エディターがスクリプトを読み込んだときに機能の有効・無効に関係なく自動で作られます（batch mode とプレイヤーのビルド中を除く）。メニューを開いたときにも作られます。既定で無効なので、Play Mode は変わりません。
- `enablePlayModeStartScene`: 既定で無効。パッケージを取り込んでも Play Mode の開始のしかたは変わりません。無効の間は、プロジェクトやほかのツールが `EditorSceneManager.playModeStartScene` で設定した開始シーンに触りません。
- `startScene`: Play Mode を開始するシーン。有効なのに開始シーンが未設定の場合はエラーとしてログに出し、開いているシーンから Play Mode を開始します。
- `excludedScenes`: 単体で再生するためのシーン（ベンチマーク、サンドボックスなど）。いずれかがアクティブシーンのときは、そのシーンから Play Mode を開始します。
- Unity Test Framework のテスト実行中は開始シーンを切り替えません。Test Framework は任意の参照（`versionDefines`）で、無い場合は PlayMode テスト用のシーン（`Assets/InitTestScene*`）だけで検出します。

---

### Play Mode 開始時のコンパイルの見張り（エディター専用）

Play Mode に入るときのドメインリロードを無効にしていると（Enter Play Mode Options）、開始の途中にスクリプトのコンパイルが割り込んだときにドメインが途中で作り直され、最初のシーンが注入の前に動いてしまいます。たとえば、ブランチを切り替えた直後に Play を押すと起きます。`PlayModeCompileGuard` は、このとき Play Mode に入るのを取り消し、エラーをログに出します。

- コンパイルが終わるのを待ってから、もう一度 Play Mode に入ってください
- 設定はありません。ドメインリロードが有効なときは何もしません

---

## ScreenStack

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.screenstack`  
**依存パッケージ:** `com.lisearcheleeds.lighthouse` (コア)

ダイアログやオーバーレイをスタックで管理するモジュールです。Open / Close 操作はキューに積まれ、前の操作が完了してから次が実行されます。

### IScreenStackModule API

```csharp
// データをキューに積むだけ（即座には開かない）
await screenStackModule.Enqueue(new SampleDialogData());

// キューの先頭を開く（直前に Enqueue が必要）
await screenStackModule.Open();

// このスクリーンをすぐに開く。キューで待っているものがあっても先に開く（通常はこちらを使う）
await screenStackModule.Open(new SampleDialogData());

// 最前面のスクリーンを閉じる
await screenStackModule.Close();

// 特定のデータに対応するスクリーンを閉じる
await screenStackModule.Close(myDialogData);

// 現在シーンのスタックをすべて閉じる
await screenStackModule.ClearCurrentAll();

// シーンをまたいだスタック全体をクリア
await screenStackModule.ClearAll();
```

---

### 呼び出しが失敗したとき

どの呼び出しにも、それぞれの結果が返ります。失敗した呼び出しの後ろに並んだ呼び出しも、続けて実行されます。

- **使い方の誤り:** キューが空のときの `Open()` と、すでに最前面にあるスクリーンの `Open(data)` は、`InvalidOperationException` を投げます。スタックは変わりません。
- **生成の失敗:** アセットを読み込めなかった場合など、ファクトリーが例外を投げると、新しいスクリーンは開きません。開いているスクリーンはそのまま残り、例外は呼び出し元に届きます。
- **スクリーンの中の例外:** スクリーンのメソッドが例外を投げると、状態が分からなくなるため、すべてのスクリーンを取り除きます。他のシーンの保存も捨てられます。例外は呼び出し元に届きます。
- **取り消し:** 開き終わる前のスクリーンが `OperationCanceledException` を投げると、そのスクリーンだけを取り除き、下のスクリーンは開いたまま残ります。この例外は `Open` の呼び出し元に届きます。閉じる途中の取り消しでは何も止まらず、スクリーンは閉じます。
- **スコープの終わり:** アプリ（エディターでは Play Mode）が終わるか、モジュールのシーンがアンロードされると、`CreateScreenStackInstance` に渡された `CancellationToken` が取り消されます。終わっていない呼び出しは、すべて `OperationCanceledException` を投げます。再起動のときも同じです。

`OnEnter` や `OnLeave` など、スクリーンのメソッドの中で呼び出しを `await` しないでください。呼び出しは今の操作が終わるのを待ち、今の操作は呼び出しが終わるのを待つため、どちらも終わりません。そこでは `Forget()` を使います。`TransitionScene` と `BackScene` も途中でスクリーンを閉じるため、同じように `await` しないでください。ボタンが押されたときの処理は操作の途中ではないので、どれも `await` できます。

---

### IScreenStackData

各スクリーンのデータクラスに実装するインターフェースです。

| プロパティ | 型 | 説明 |
|---|---|---|
| `IsSystem` | `bool` | `true` にするとシステム Canvas レイヤーに配置（通常 UI の上に重なる） |
| `IsOverlayOpen` | `bool` | `true` にすると直前のスクリーンを OutAnimation せず残したまま開く（オーバーレイ表示） |

```csharp
public class SampleDialogData : IScreenStackData
{
    public bool IsSystem => false;
    public bool IsOverlayOpen => false;

    public string Message { get; }
    public SampleDialogData(string message) => Message = message;
}
```

---

### ScreenStackBase ライフサイクル

各ダイアログ Prefab に付与する MonoBehaviour の基底クラスです。

| メソッド | タイミング |
|---|---|
| `OnInitialize()` | Prefab のインスタンス化直後、表示前 |
| `OnEnter(isResume)` | スタックの先頭になった時。`isResume=true` は別スクリーンが閉じて戻ってきた時 |
| `PlayInAnimation()` | 入場アニメーション。`ResetInAnimation()` で初期化 |
| `OnLeave()` | 上に別のスクリーンが開いた時、またはスタックから外れる直前。`OnEnter` 1回につき1回 |
| `PlayOutAnimation()` | 離脱アニメーション。`ResetOutAnimation()` で初期化 |
| `Dispose()` | クローズ後の GameObject 破棄 |

---

### Suspend / Resume

`ScreenStackModuleSceneBase` を継承したシーンを使うと、シーン遷移をまたいでスタックの状態が保持されます。

- **Forward 遷移（前進）**: 現在のスタックを `Suspend`（保存）してから離脱
- **Back 遷移（戻る）**: 現在のスタックを保存せずに閉じ、入場時に保存されたスタックを `Resume`（復元）
- **再起動**: 開いているスクリーンの `OnLeave` を呼び、アニメーションなしですべて閉じる。保存されたスタックも捨てる

これにより「ダイアログを開いたまま別シーンへ遷移し、戻ってきたらダイアログが復元されている」という動作を実現できます。キューに残っているデータも一緒に保存され、戻った時には開いた状態になります。

次のメインシーンが `OnEnter` で開いたスクリーンは、次のシーンのものになります。Back 遷移では、復元されたスクリーンの上に開きます。

保存は、シーンの履歴エントリ（`SceneHistoryEntryId`）ごとに1つです。同じシーンを2回訪れても、それぞれの訪問の保存は別に残り、戻った訪問の保存が復元されます。保存は、そのエントリが履歴から消えたと `ISceneHistory` が通知した時に捨てられます。そのため、保存が履歴より長く残ることはありません。履歴のルール（積む・戻る・切り詰める）は `SceneManager` だけが持ちます。

保存は履歴より早く消えることがあります。例えば、ScreenStack モジュールを含まないシーンを挟むと、`ScreenStackManager` のスコープごと保存が捨てられます。その訪問に戻った時は、Warning を出してスタックを復元しません。

---

### ScreenStackModuleProxy

DI スコープをまたいでスタック API にアクセスするためのプロキシクラスです。

- `ScreenStackModuleProxy`（シーンスコープ）が `ScreenStackModule`（モジュールスコープ）への参照を保持
- シーンスコープから `IScreenStackModule` として注入を受けた側は、スコープの違いを意識せず利用できます
- モジュールシーンが読み込まれていない間は、呼び出しても何も起きません。`Enqueue` と `Open` は Warning を出します

---

### コード生成

エディターメニューからダイアログのボイラープレートコードを自動生成できます。

- **ScreenStackDialogScriptGeneratorWindow**: ダイアログの View / Data クラスをテンプレートから生成
- **ScreenStackEntityFactoryGenerator**: `IScreenStackEntityFactory` の switch 分岐を自動生成

#### 型の削除・改名・名前空間の移動

`IScreenStackData` の実装やダイアログのクラスを削除・改名したり、別の名前空間へ移したりすると、生成済みのファクトリ（`ScreenStackEntityFactory.g.cs`）が古い型を参照したままになり、コンパイルエラーになります。

エディターで作業している場合、手順は不要です。ジェネレーターがこのエラーを検知すると、生成ファイルを空のファクトリ（クラス名とコンストラクタは同じ）に書き戻します。コンパイルが通ったあと、今の型からファクトリを作り直します。ダイアログを全部削除した場合は空のファクトリのまま残ります。

自動で戻らない場合（エディターを開いた時点ですでにエラーになっている場合など）は、**Lighthouse > Generate > Auto > Reset "ScreenStackEntityFactory" to empty** を実行してください。メニューが使えないときは、生成ファイルから存在しない型を参照している行（switch の分岐）を消すと、コンパイル後に作り直されます。

生成するコードは型名を `global::` からの完全修飾で書くので、入れ子の型や、同じ名前の型が別の名前空間にある場合もコンパイルできます。generic の型と、public でない型の中に宣言された型は参照できないため、Warning を出して生成から外します。

書き戻したあとに作り直した内容が、前回コンパイルに失敗した内容と同じ場合は、もう書き込まずに Error を出して止まります（書き戻しと再生成を繰り返さないため）。Error の前に出ているコンパイルエラーの型を直すと、生成される内容が変わった時点で作り直されます。

---

## Addressable

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.addressable`  
**依存パッケージ:** UniTask · Unity Addressables

参照カウント方式の Addressables ラッパーです。スコープ単位のアセットライフタイム管理と並列ロードをサポートします。アドレスと型ごとに参照カウントを管理し、同じアセットを複数のスコープが共有する場合は同じ `AsyncOperationHandle` を再利用します。最後のハンドルが解放されたときに初めて `Addressables.Release` が呼ばれます。

### IAssetManager

DI に `AssetManager` を登録し、`IAssetManager` として注入します。`CreateScope()` を呼ぶとアセットロード用の `IAssetScope` が得られます。

```csharp
// VContainer の例
builder.Register<AssetManager>(Lifetime.Singleton).As<IAssetManager>();
```

### IAssetScope

シーンごと（または論理的なロードコンテキストごと）にスコープを1つ作成します。スコープを Dispose すると、取得済みのすべてのハンドルが一括解放されます。

```csharp
IAssetScope scope = assetManager.CreateScope();

// アドレスを指定して単体ロード
IAssetHandle<Sprite> handle = await scope.LoadAsync<Sprite>("ui/icon_home", ct);
icon.sprite = handle.Asset;

// アドレスリストを指定して複数ロード（順次）
IReadOnlyList<IAssetHandle<Sprite>> handles =
    await scope.LoadAsync<Sprite>(new[] { "ui/icon_a", "ui/icon_b" }, ct);

// ラベルに一致する全アセットをロード
IReadOnlyList<AudioClip> clips = await scope.LoadByLabelAsync<AudioClip>("bgm", ct);

// 登録されていれば読み込み、無ければ null（エラーログを出さない）
IAssetHandle<Sprite> overrideIcon =
    await scope.LoadIfExistsAsync<Sprite>("ui/icon_home_override", ct);

// 登録されているかだけを調べる（読み込まない）
bool hasOverride = await scope.ExistsAsync<Sprite>("ui/icon_home_override", ct);

// スコープが保持する全ハンドルを解放
scope.Dispose();
```

| メソッド | 説明 |
|---|---|
| `LoadAsync<T>(string address, ct)` | アドレスを指定して単体ロード。`IAssetHandle<T>` を返す |
| `LoadAsync<T>(IReadOnlyList<string> addresses, ct)` | アドレスリストを指定して順次ロード。`IReadOnlyList<IAssetHandle<T>>` を返す |
| `LoadByLabelAsync<T>(string label, ct)` | ラベルに一致する全アセットをロード。`IReadOnlyList<T>` を返す |
| `ExistsAsync<T>(string address, ct)` | 型 `T` のアセットがアドレスに登録されているかを返す。アセットは読み込まない |
| `LoadIfExistsAsync<T>(string address, ct)` | 登録されていれば読み込んで `IAssetHandle<T>` を返す。無ければ `null` を返す。未登録のアドレスを `LoadAsync` すると Addressables がエラーログを出すため、任意のアセットにはこちらを使う |
| `TryLoadAsync(ParallelLoadData data, ct)` | 異なる型のアセットを並列ロード。一部失敗を許容。`ParallelLoadResult` を返す |
| `Dispose()` | スコープが取得した全ハンドルを解放 |

`ExistsAsync` / `LoadIfExistsAsync` は、**無いことが仕様として正しいアセット**（例: ID ごとに任意で置く差し替え）にだけ使ってください。必ずあるはずのアセットは `LoadAsync` で読み、無ければエラーで止めます。必ずあるはずのアセットに使うと、アドレスの綴り間違いやグループの入れ忘れがエラーにならず、黙って既定値で動き続けます。

### IAssetHandle\<T\>

| メンバー | 説明 |
|---|---|
| `Asset` | ロード済みの `UnityEngine.Object` |
| `IsDisposed` | `Dispose()` 後は `true` |
| `Dispose()` | 参照カウントをデクリメント。カウントが 0 になると `Addressables.Release` が呼ばれる |

スコープを Dispose する前に個別ハンドルを先に Dispose することで、早期にメモリを解放できます。

### 並列ロード

`TryLoadAsync` はすべてのロードを同時に開始し、結果をまとめて返します。一つのリクエストが失敗しても他のリクエストはキャンセルされません。

```csharp
var data = new ParallelLoadData();
var iconReq  = data.Add<Sprite>("ui/icon_home");
var bgReq    = data.Add<Texture2D>("ui/background");
var audioReq = data.Add<AudioClip>("audio/bgm_home");

ParallelLoadResult result = await scope.TryLoadAsync(data, ct);

if (result.IsSuccess(iconReq))
    icon.sprite = result.Get(iconReq).Asset;

if (result.IsSuccess(bgReq))
    background.texture = result.Get(bgReq).Asset;

if (!result.IsSuccess(audioReq))
    Debug.LogWarning("BGM のロードに失敗しました");
```

| メンバー | 説明 |
|---|---|
| `ParallelLoadData.Add<T>(string address)` | ロードリクエストを登録。`AssetRequest<T>` トークンを返す |
| `ParallelLoadResult.IsSuccess<T>(request)` | リクエストが成功したかどうか |
| `ParallelLoadResult.Get<T>(request)` | 成功した場合は `IAssetHandle<T>` を、失敗した場合は `null` を返す |

### キャンセルの挙動

`CancellationToken` を渡すと **await** がキャンセルされますが、同一ハンドルを他の呼び出し元が共有している可能性があるため、Addressables の内部ロードはキャンセルされません。トークンが発火すると `OperationCanceledException` がスローされ、そのアドレスの参照カウントがデクリメントされます。ハンドルはスコープに追加されません。

`TryLoadAsync` も例外をスローします。キャンセルは、リクエストの失敗としては扱いません。それまでにロードしたアセットは解放されます。

---

## Animation

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.animation`  
**依存パッケージ:** なし（コアパッケージ不要で単体利用可）

`PlayableGraph` 経由で `AnimationClip` を再生する In/Out アニメーションコンポーネント群です。

### LHTransitionAnimator

シーンやダイアログの `ResetInAnimation` / `InAnimation` / `OutAnimation` フックに接続して使うコンポーネントです。

```csharp
// シーンのフックから呼び出す例。ResetInAnimation は、入場アニメーションが始まるまで最初のフレームを表示する
public override void ResetInAnimation(ISceneTransitionContext context)
    => transitionAnimator.ResetInAnimation();

protected override UniTask InAnimation(ISceneTransitionContext context)
    => transitionAnimator.InAnimation();

protected override UniTask OutAnimation(ISceneTransitionContext context)
    => transitionAnimator.OutAnimation();
```

| インスペクター設定 | 説明 |
|---|---|
| `animator` | クリップを再生する `Animator`。空の場合は、同じ GameObject のものを使う |
| `inAnimationClips` | 入場時に再生する AnimationClip 配列。すべて同時に再生し、いちばん長いクリップで終わる |
| `inDelayMilliSec` | 入場アニメーション開始前の待機時間（ミリ秒） |
| `outAnimationClips` | 離脱時に再生する AnimationClip 配列。こちらもすべて同時に再生する |
| `outDelayMilliSec` | 離脱アニメーション開始前の待機時間（ミリ秒） |

- 待機時間もクリップも、実時間で進みます。`Time.timeScale` が `0` の間も止まりません。
- 最後の呼び出しが優先されます。再生中のアニメーションも、開始を待っているアニメーションも、次の呼び出しで止まります。
- 別の呼び出しで止められた `InAnimation()` と `OutAnimation()` は、例外を投げずに終わります。
- Animation ウィンドウで作ったクリップは、**Loop Time** がオンになっています。オフにしてください。オンのままだと、最後のフレームに置いたキー（オブジェクトを隠すキーなど）が効きません。**Assets > Create > Animation > Animation Clip** で作ったクリップは、最初からオフです。

### LHSceneTransitionAnimator / LHSceneTransitionAnimatorManager

`LHSceneTransitionAnimatorManager` は、1 つのシーンにある複数の `LHSceneTransitionAnimator` をまとめて再生します。シーンの `ResetInAnimation`・`InAnimation`・`OutAnimation` から呼び出してください（[セットアップガイド Step 8](./setup/step8.md)）。**Is Auto Collect** がオンなら、有効な子オブジェクトのコンポーネントをエディターが集めます。**Collect Animators** を押すと、その場で集めます。

`LHSceneTransitionAnimator` は、次の設定を持つ `LHTransitionAnimator` です。最初はすべてオンです。

| インスペクター設定 | オフにすると |
|---|---|
| `invokeResetInAnimation` | マネージャーの `ResetInAnimation` の対象から外れる |
| `invokeInAnimation` | マネージャーの `InAnimation` の対象から外れる |
| `invokeOutAnimation` | マネージャーの `OutAnimation` の対象から外れる |

`invokeInAnimation` だけをオフにすると、コンポーネントの `InAnimation()` を自分で呼ぶまで、入場アニメーションの最初のフレームのままになります。

---

## Language

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.language`  
**依存パッケージ:** R3

アプリの言語を切り替えるサービスです。

### 使い方

```csharp
// 言語を切り替える（登録済みのハンドラーが並列実行されてから CurrentLanguage が更新される）
await languageService.SetLanguage("ja", cancellationToken);

// 現在の言語を R3 の ReactiveProperty として購読する
languageService.CurrentLanguage.Subscribe(lang => Debug.Log(lang));

// 言語変更前に呼ばれるハンドラーを登録する（フォントやテキストの事前ロードに使う）
languageService.RegisterChangeHandler(async (lang, ct) =>
{
    await LoadResourcesForLanguage(lang, ct);
});
```

`SetLanguage` は、登録されたすべてのハンドラーが完了してから `CurrentLanguage` を更新します。これにより、フォントやテキストリソースのロードが完了してから UI に反映されることが保証されます。

### SupportedLanguageSettings

インスペクターで管理する ScriptableObject です。対応言語コードの一覧とデフォルト言語を設定します。

```
Create > Lighthouse > Language > Supported Language Settings
```

| 設定 | 説明 |
|---|---|
| `supportedLanguages` | 有効な言語コード一覧（例: `["ja", "en", "ko", "zh"]`） |
| `defaultLanguage` | 初期起動時に使用する言語コード（例: `"en"`） |

### ISupportedLanguageService

`SupportedLanguageSettings` をラップし、DI 経由で利用できるサービスインターフェースです。

---

## Font

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.font`  
**依存パッケージ:** `com.lisearcheleeds.lighthouse-extends.language` · R3 · TextMesh Pro（Unity UI に含まれる）

言語に応じた `TMP_FontAsset` を自動で切り替えるサービスです。

### 使い方

```csharp
// 現在のフォントを購読する
fontService.CurrentFont.Subscribe(font => myText.font = font);

// 特定言語のフォントを直接取得する
TMP_FontAsset font = fontService.GetFont("ja");
```

`FontService` は `ILanguageService` に変更ハンドラーを登録しており、`SetLanguage` が呼ばれると自動で `CurrentFont` が更新されます。

### LanguageFontSettings

言語コードと `TMP_FontAsset` のマッピングを管理する ScriptableObject です。

```
Create > Lighthouse > Font > Language Font Settings
```

| 設定 | 説明 |
|---|---|
| `entries` | 言語コードと FontAsset のペアのリスト |
| `defaultFont` | 対応エントリがない言語コードで使われるフォント |

---

## TextTable

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.texttable`  
**依存パッケージ:** `com.lisearcheleeds.lighthouse-extends.language`

言語ごとの TSV ファイルをロードし、キーからテキストを解決するローカライズサービスです。

### 使い方

```csharp
// ITextData を渡してテキストを取得（{param} プレースホルダーも解決される）
string text = textTableService.GetText(new TextData("HomeTitle"));

// パラメーター付きの例（TSV 側: "残り{count}回" → 実行時: "残り3回"）
var data = new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 });
string text = textTableService.GetText(data);
```

### ITextTableLoader

TSV の実際のロード処理を抽象化するインターフェースです。プロジェクト側で実装して DI に登録します。

```csharp
public class MyTextTableLoader : ITextTableLoader
{
    public async UniTask<IReadOnlyDictionary<string, string>> LoadAsync(
        string languageCode, CancellationToken ct)
    {
        // この言語のテキストをロードし、キーとテキストの組にして返す
    }
}
```

完全な実装は [セットアップガイドの Step 3](./setup/step3.md#3-3-itexttableloader-の実装) にあります。

### TextData.CreateTextData（エディター専用）

エディター上でキーを新規追加しながら実装する際の補助メソッドです。

```csharp
// エディター専用: キーは category と textKey をつないだもの。ここでは "HomeTitle"
var data = TextData.CreateTextData("Home", "Title", "ようこそ");
```

**Lighthouse > TextTable > Generate TextTable raw from scripts** を実行すると、category のテーブル（`Home.en.tsv` と、他の言語のファイル）にテキストが追記され、コードは `new TextData("HomeTitle")` に書き換えられます。

- category、textKey、text は、それぞれ1つの文字列リテラルで書いてください。`"価格: " + price` のような式を渡した呼び出しは書き換えられず、その場所が Console に表示されます。実行時に決まる値は、テキストに `{price}` と書き、4番目の引数で渡します。
- キーに同じテキストがすでにある場合（どのテーブルでも、1つの言語だけでも）は、テーブルと翻訳はそのままで、まだテキストのない言語にだけ追記されます。別のテキストしかない場合は、呼び出しは書き換えられません。
- スクリプトが書き換えられるのは、TSV ファイルを保存した後です。言語が1つもないと実行できないので、先にエディターウィンドウの **Add Language** で追加してください。

### エディターウィンドウ

**Lighthouse > TextTable > Open Editor** からウィンドウを開くと：

- シーンや Prefab をまたいで全キーと翻訳テキストを一覧・編集できる
- **Check Duplicates** で、複数のテーブルにあるキーを見つけられる
- **Check Missing** で、テキストのないキーを言語ごとに見つけられる（開いているシーンはそのまま）

テーブルは、`Global.en.tsv` と `Global.ja.tsv` のように、言語ごとに1つの TSV ファイルを持ちます。`Global` のほかに、シーン、Prefab、category ごとのテーブルがあります。ゲームが使うのは、`ITextTableLoader` が読み込むテーブルだけです。新しいテーブルは、そこにも追加してください。**Add Language** は、すべてのテーブルに新しい言語のファイルを作ります。

編集した内容は、**Save** を押すまで書き込まれません。未保存の変更から離れる前には確認が表示され、Unity がスクリプトを再読み込みしても変更は残ります。他の人がその間にファイルで変えたテキストを置き換える前にも、確認が表示されます。読めない TSV ファイル（他のアプリが使っている、UTF-8 ではない、など）がある間は、何も保存されません。

> **補足:** 空のままのテキストは、TSV ファイルに書き込まれません。ゲームには代わりにキーが表示されるので、翻訳が足りないことに気づけます。

---

## TextMeshPro

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.textmeshpro`  
**依存パッケージ:** `com.lisearcheleeds.lighthouse-extends.texttable` · `com.lisearcheleeds.lighthouse-extends.font`

`TextMeshProUGUI` を継承した拡張コンポーネントで、言語切り替えに応じてテキストとフォントを自動更新します。

### 使い方

**インスペクターで設定する場合:**

`LHTextMeshPro` コンポーネントの **Text Key** フィールドにキー文字列を入力するだけです。言語が変わると `TextTableService` からテキストを取得して自動更新されます。

**コードで設定する場合:**

```csharp
// ITextData を渡してテキストを設定する
lhText.SetTextData(new TextData("HomeTitle"));

// パラメーター付き
lhText.SetTextData(new TextData("RetryCount", new Dictionary<string, object> { ["count"] = 3 }));
```

`TextTableService` が登録されていない場合はキー文字列をそのまま表示します。`FontService` が登録されていない場合はフォントの自動更新が行われません（個別に設定したフォントが維持されます）。

---

## InputLayer

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.inputlayer`  
**依存パッケージ:** Input System

`InputActionAsset` 上でスタック型の入力ディスパッチを提供します。最前面のレイヤーから順にイベントを渡し、消費またはブロックされたら下のレイヤーには届きません。

### 登録

```csharp
builder.Register<IInputLayerController>(container =>
{
    var inputBlocker = container.Resolve<IInputBlocker>();
    return new InputLayerController(inputActions.asset, () => inputBlocker.IsBlocked);
}, Lifetime.Singleton);
```

シーン遷移中や、ダイアログを開閉している間など、`IInputBlocker` が入力を止めている間は、レイヤーに新しい入力が届きません。入力ブロッカーより手前に出るシステムダイアログのレイヤーにも届きません。届くのは、それより前に押した操作を受け取ったレイヤーへの、その操作の `canceled` だけです。その間に押したボタンは、押し直すまで無視されます。スティックなどの値は、止めるのが終わった後の最初の変化から、また届きます。

2 番目の引数を渡さなければ、入力を止めている間もレイヤーに届きます。`builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces()` も同じ動作で、`InputActionAsset` をコンテナから受け取ります。

### 使い方

```csharp
// レイヤーをプッシュし、ActionMap を有効にする。他のマップのものも含め、有効なアクションがすべて届く
inputLayerController.PushLayer(myLayer, myActionMap);

// レイヤーをプッシュし、指定したアクションだけを有効にする。他のアクションは届かない
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back });

// 優先度を指定する（既定は 0）。優先度の高いレイヤーは、後から何をプッシュしても上に残る
inputLayerController.PushLayer(myLayer, new[] { inputActions.Scene.Back }, 1);

// 最後にプッシュしたレイヤーをポップ
inputLayerController.PopLayer();

// 特定のレイヤーを指定してポップ
inputLayerController.PopLayer(myLayer);
```

### IInputLayer の実装

```csharp
public class HomeInputLayer : IInputLayer
{
    // true にすると下位レイヤーへのイベント伝播をすべて遮断する
    public bool BlocksAllInput => false;

    public bool OnActionStarted(InputAction.CallbackContext ctx)
    {
        // true を返すとそのイベントを消費（下位レイヤーには渡らない）
        return false;
    }

    public bool OnActionPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.action.name == "Back")
        {
            // 戻るボタン処理
            return true; // 消費
        }
        return false;
    }

    public bool OnActionCanceled(InputAction.CallbackContext ctx) => false;
}
```

| 動作 | 説明 |
|---|---|
| `return true` | イベントを消費。下位レイヤーには届かない |
| `return false` | イベントを通過させる。下位レイヤーに渡る |
| `BlocksAllInput = true` | 消費/非消費に関わらず、下位レイヤーへの伝播をすべて遮断 |

`canceled` だけは例外です。アクションの `started` か `performed` を受け取ったレイヤーには、スタックに残っている間、上位レイヤーが消費・遮断していても、そのアクションの `canceled` が必ず届きます。放した時に何かを始めるレイヤーは、上位レイヤーが遮断している間にも呼ばれることを前提に書いてください。

なお、**Tap**・**Slow Tap**・**Multi Tap** の `performed` の後と、**Pass Through** のアクションでは、Input System が `canceled` を送りません。この `performed` が届かなかったレイヤーには、そのアクションの次の `canceled` があれば、それが届きます。

ポップしたレイヤーのアクションは無効になります。ただし、スタックに残っている他のレイヤーが使っているアクションは、有効なままです。

次の 2 つに注意してください。

- 止まるのはイベントだけです。`action.ReadValue` や `Keyboard.current` で値を直接読むコードには、ダイアログの後ろでも、入力を止めている間でも、値が届きます。
- 有効な 2 つのマップに同じキーを割り当てると、アクションが 2 つ発生します。片方を消費しても、もう片方は下位レイヤーに届きます。

---

## UIComponent

**パッケージ:** `com.lisearcheleeds.lighthouse-extends.uicomponent`  
**依存パッケージ:** `com.lisearcheleeds.lighthouse`（コア）

UI に関する汎用コンポーネント群です。`LHCanvasSceneObject` と `LHInputBlocker` は、[シーンシステムに必要な](#登録)部品です。

### LHButton

`UnityEngine.UI.Button` を継承したボタンコンポーネントです。`ExclusiveInputService` と連携し、マルチタッチ環境での同時タップを防ぎます。

- 同時に複数の `LHButton` が押された場合、最初のタップのみ有効になります
- アプリがバックグラウンドになった場合、押下状態を自動でリセットします
- `ExclusiveInputService` が未登録の場合は、通常の `Button` と同じように、複数のボタンを同時に押せます
- キーやゲームパッドの決定操作は、手前に何があっても、選択中のボタンを押します。`LHButton` は、シーン遷移中やダイアログの後ろのように、見えている部分の中心と四隅が `LHInputBlocker` か `LHRaycastTargetObject` に覆われている間、この操作を無視します。上に重なった小さいボタンのヒット領域だけでは、無視しません。見えていないボタンや、レイキャストを受ける Graphic がないボタンでは、画面全体を覆うものだけが対象です

### LHButtonHitChecker

見えている部分の中心か、ピボットの位置をタップした時と同じように、コードから `LHButton` を押します。ボタンが操作できない状態の時や、何かに覆われている時は、何も起きません。画面のボタンと同じ操作を、キーでもできるようにする時に使います。

```csharp
void OnBack()
{
    LHButtonHitChecker.TryClick(closeButton);
}
```

`TryClick` は、ボタンを押したかどうかを返します。`IsHittable` は、今押せるかどうかを調べるだけです。

### ExclusiveInputService

ポインター ID を排他管理するサービスです。`LHButton` が自動で利用するため、通常は直接操作不要です。
ボタン以外にも入力の排他制御を行いたい場合はこちらを利用します。

`RegisterExclusiveInput()` で登録します。登録の方法はこれだけです（`ExclusiveInputService` 型は internal です）。スコープの構築時に生成されるので、どこからも Resolve しなくても `LHButton` の排他が有効になります。ボタン以外で使う場合は `IExclusiveInputService` を Resolve します。

```csharp
builder.RegisterExclusiveInput();
```

### LHRaycastTargetObject

描画を行わずレイキャストのみを受け付ける透明な `Graphic` コンポーネントです。ボタンなどのヒット領域を画像なしで定義したい場合に使います。

`CanvasRenderer` コンポーネントが必要です（自動でアタッチされます）。

### LHCanvasSceneObject

`ICanvasSceneObject` の実装です。すべてのシーンで共有する UI カメラと EventSystem を持ちます。シーンシステムは、このカメラでシーンの Canvas を表示し、このカメラをカメラスタックに加えます。

### LHInputBlocker

`IInputBlocker` の実装です。ブロックが 1 つでも残っている間、画面を覆って入力を止めます。シーンシステムは、これで遷移中の入力を止めます。自分の処理でも使えます。

```csharp
using (inputBlocker.Block<HomePresenter>())
{
    await LoadAsync();
}
```

`IsBlocked` は、ブロックが残っている間 `true` です。[InputLayer](#inputlayer) は、これを使ってキー操作も止めます。`IInputBlocker` を自分で実装する場合は、`IsBlocked` も実装してください。デフォルトは `false` なので、そのままではキー操作が止まりません。

### DefaultCanvasSceneEditorOnlyObject

`IEditorOnlyObjectCanvasScene` の実装です。編集中に、開いているシーンの Canvas を UI カメラで表示します。エディターは、`SceneEditSettings` に設定した Prefab を、開いているシーンに置きます。このオブジェクトはシーンに保存されず、Play Mode には存在しません。実行時と同じカメラと Canvas の設定でプレビューできます。この Prefab は [セットアップガイドの Step 1](./setup/step1.md#1-4-canvassceneobject-と-canvassceneeditoronlyobject-の-prefab-の作成) で作成します。
