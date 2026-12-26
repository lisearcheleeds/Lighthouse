# Lighthouse — セットアップガイド

このガイドでは、新しいプロジェクトが動くアプリになるまでを説明します。タイトルシーン、背景のモジュールが付いたホームシーン、ダイアログを作ります。  
上から順に進めてください。どの Step も、終わった時点でプロジェクトがコンパイルできます。スクリプトを生成するウィンドウは、コンパイルできる状態でないと使えません。

## 始める前に

- Unity 6000.0 以降で、URP のプロジェクトを作成します（**Universal 3D** テンプレートなど）。
- [README](../../README.ja.md#インストール) のとおりに、バージョン 1.2.0 以降のパッケージを入れます。このガイドではすべてのパッケージを使います。最小の構成は **Lighthouse** と **UIComponent** です。UIComponent には、Lighthouse に必要な UI カメラのオブジェクトと入力ブロッカーが入っています。
- Unity 6 の古いバージョンでは、メニューの **GameObject > UI (Canvas)** は **GameObject > UI** という名前です。
- コードでは `YourProduct` という名前を使います。自分のプロダクトの名前に置き換えてください。

### 使わないパッケージを省く

このガイドのコードでは、パッケージ名の付いた印が、そのパッケージのための部分を示します。

- 行の終わりにあるコメントは、その行を示します（例: `using LighthouseExtends.Language; // Language`）。
- コメントだけの行は、その下のひとまとまりのコードを示します。
- `#region` は、`#endregion` までのすべてを示します。

使わないパッケージの部分は書かないでください。Step 2 と Step 9 は ScreenStack のため、Step 3 は TextTable のための Step です。

## スタータープロジェクト

[LighthouseQuickPackage](https://github.com/lisearcheleeds/LighthouseQuickPackage) は、設定済みの空のプロジェクトです。Step 1〜5 が済んでいて、最初のシーンと、ダイアログ用のモジュールシーンが入っています。クローンして `YourProduct` を置き換え、Step 6 から自分のシーンを追加してください。

---

## 目次

- [Step 1: 設定ファイルの生成と初期設定](./setup/step1.md)
- [Step 2: ScreenStack の設定](./setup/step2.md)
- [Step 3: TextTable の設定](./setup/step3.md)
- [Step 4: VContainer LifetimeScope の実装](./setup/step4.md)
- [Step 5: Launcher シーンと起動処理](./setup/step5.md)
- [Step 6: シーンファイルの作成と Build Settings への登録](./setup/step6.md)
- [Step 7: シーンスクリプトの生成](./setup/step7.md)
- [Step 8: シーンの LifetimeScope と基底クラスの実装](./setup/step8.md)
- [Step 9: ダイアログ（ScreenStack）](./setup/step9.md)
