# Step 2: ScreenStack の設定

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

> ScreenStack を使用しない場合はこの Step をスキップしてください。

Unity メニューから **Lighthouse > Settings > ScreenStackGenerateSettings** を選択します。

`Assets/Settings/Lighthouse/ScreenStackGenerateSettings.asset` が生成されます。

Inspector で以下の項目を設定します。

| フィールド | 説明 | このガイドでの値 |
|---|---|---|
| Screen Stack Entity Factory Directory Asset | ダイアログのファクトリの出力先フォルダ | `Scripts/LighthouseGenerated` |
| Screen Stack Entity Factory Class Name | 生成されるファクトリのクラス名 | デフォルトのまま（`ScreenStackEntityFactory`） |
| Screen Stack Entity Factory Namespace | 生成されるファクトリの名前空間 | `YourProduct.LighthouseGenerated` |
| Screen Stack Entity Factory Template | ファクトリの生成に使うテンプレートアセット | デフォルトのまま |
| Screen Stack Dialog Script Output Directory Asset | ダイアログスクリプトの出力先フォルダ | `Scripts/View/Dialog` |
| Screen Stack Dialog Script Namespace | ダイアログスクリプトの名前空間 | `YourProduct.View.Dialog` |
| Screen Stack Script Templates | ダイアログスクリプトの生成に使うテンプレートアセット | デフォルトのまま |

最初のダイアログは [Step 9](./step9.md) で作ります。ファクトリもその時に生成されます。
