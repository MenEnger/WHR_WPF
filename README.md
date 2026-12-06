# 世界鉄道網(WPFリメイク版)

## 概要

世界鉄道網をC#とWPF(Windows Presentation Foundation)でリメイクしたものです。  
世界鉄道網とは、ポンコツ戦艦山本氏が2000年代にHSP2で開発していた鉄道経営シミュレーションゲームです。  
オリジナル版の世界鉄道網についてはこちら→ <http://hp.vector.co.jp/authors/VA037302/world/index.html>

## 現在のバージョン

0.1.1.0 (α版)  

## Web版

[ブラウザで遊ぶ](https://menenger.github.io/WHR_WPF/)

タイトルで「潮凪地方」または41駅・56区間の「列島幹線」を選び、路線の建設・設備改良、車両と編成の管理、ダイヤ設定、週送り、収支確認を行えます。初めて遊ぶ場合は、潮凪地方の「練習を始める」から敷設と運行開始を体験できます。[列島幹線の地図出典・再生成手順](assets/scenarios/japan/README.md) · [Web版の機能対応表](docs/design/web-feature-parity.md)

タイトルで旧形式のシナリオを使うには、「シナリオフォルダーを選ぶ」で `index.mod` が入ったフォルダーを選びます。複数ファイルを手動で選ぶこともできます。選んだファイルはブラウザ内で読み込みます。

プレイ中に「セーブ」を押すと、`.whrsave` のダウンロードが始まります。タイトルの「セーブから再開」でファイルを選ぶと、日時と資金、表示していた地図と駅名設定が戻ります。

タイトルのドロップ領域と、フォルダー・ファイル一式・セーブそれぞれの選択欄でドラッグ＆ドロップできます。シナリオがZIPの場合は解凍してから使います。プレイ中に地図の「ワイド表示」を押すと、地図を横に広げ、駅・路線一覧を下に移します。

ローカルでビルド・起動するには .NET 10 SDK を使います。

```sh
dotnet run --project whr_web --urls http://localhost:5070
dotnet publish whr_web -c Release -o artifacts/web-publish
dotnet test whr_webTests
```

原作の日本鉄道網をローカルに同梱する場合は、`index.mod` が入った `jnr` のパスを指定します。Web版のタイトルに「日本鉄道網」が追加されます。WPF版は従来どおり `whr_wpf/jnr` のデータを通常ビルド時に実行ファイルの横へ配置します。任意のフォルダーからローカル用の出力を作る場合は、両版とも同じプロパティを使えます。

```powershell
$jnrPath = (Resolve-Path .\whr_wpf\jnr).Path
dotnet run --project whr_web "-p:JnrScenarioDirectory=$jnrPath" --urls http://localhost:5070
dotnet publish whr_wpf/whr_wpf.csproj -c Release "-p:JnrScenarioDirectory=$jnrPath" -o artifacts/wpf-local
```

公開用のビルドにはこのプロパティを指定せず、ローカル同梱用とは分けた出力先を使います。

GitHub Pages には、`master` の更新時に Web テストを実行し、成功したビルドの静的ファイルを自動公開します。手動で静的サーバーに配信する場合は、`artifacts/web-publish/wwwroot` の中身を配信元にします。既存のWindows版のビルド手順は別に記載しています。

Edge と Node.js がある Windows では、公開ファイルだけを `/WHR_WPF/` 配下に配信するブラウザ試験を実行できます。

```powershell
npm install --prefix artifacts/web-browser --no-audit --no-fund playwright@1.65.2
$env:NODE_PATH = (Resolve-Path artifacts/web-browser/node_modules).Path
node tests/web/Smoke.cjs artifacts/web-publish/wwwroot
```

## 開発環境

- [.NET 10 がサポートする Windows](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)（x64）
- [.NET 10 SDK（Windows x64）](https://dotnet.microsoft.com/download/dotnet/10.0)
- Visual Studio を使う場合は Visual Studio 2026 18.0 以降を最新の更新まで適用し、「.NET デスクトップ開発」をインストール

### 開発環境セットアップ

開発には以下の環境が必要となります。

1. [.NET 10 SDK（Windows x64）](https://dotnet.microsoft.com/download/dotnet/10.0)をインストールしてください。
1. リポジトリのルートで `dotnet build whr_wpf.sln` を実行してください。
1. 出力フォルダの「世界鉄道網.exe」を実行し、タイトルで「列島幹線」を選んでください。
1. 原作シナリオで遊ぶ場合は、オリジナル配布物の `jnr` フォルダを `whr_wpf/jnr` に配置して再ビルドしてください。「始めから」と「チュートリアル」で使用します。

自動テストはリポジトリのルートで `dotnet test whr_wpf.sln` を実行します。

テストは、WPF版の現在の挙動を記録する `CurrentBehavior`、回収した原作ソースに基づく人口計算を確認する `OriginalPopulation`、採用した原作由来の状態変更を確認する `AdoptedOriginalState`、ユーザーが選んだ仕様を確認する `SelectedBehavior` に分けています。現状記録だけを実行する場合は `dotnet test whr_wpf.sln --filter TestCategory=CurrentBehavior` を使用します。テスト用の小さなシナリオをコードで作成するため、配布データの取得は不要です。

改修は、変更対象の現状を記録してからリファクタリングし、その後に原作との違いを比較する順序で進めます。現状挙動のテストが通ることは、その挙動が望ましい仕様だという意味ではありません。失敗時の途中変更や負数の扱いなど、気になる挙動も `CurrentBehavior` と日本語コメントで記録し、仕様変更として採用する際に期待値を更新します。

原作との[比較結果](docs/original-analysis.md)、[Astraによる設計仮説](docs/design-hypotheses.md)、[採用判断のADR](docs/decisions/0001-original-comparison-policy.md)、[判断待ち一覧](docs/pending-decisions.md)を分けて記録しています。

単線の削減操作は設備を保持する[休止](docs/decisions/0003-suspend-and-reconstruct.md)です。休止中は運行と維持費が停止し、投入編成を返却します。再建画面は保持した規格を引き継ぎ、原作寄りに建設費を再度支払います。

### WPFのE2Eテスト

Windowsにログインし、ロックを解除した対話セッションで、リポジトリのルートから実行します。.NET 10 SDK と Windows PowerShell 5.1を使います。

```powershell
dotnet build whr_wpf/whr_wpf.csproj -o artifacts/e2e/app
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File tests/e2e/Start-AndAdvanceWeek.ps1 -AppPath artifacts/e2e/app/世界鉄道網.exe
```

同じコマンドに `-Journey FileDialogs` を付けると、シナリオのフォルダー選択、保存、再起動して再開する操作を実際のWindows標準ダイアログで確認します。2枚目の地図で保存し、元画像を移動しても2枚目から再開でき、地図の切り替えで駅名が更新されることも確認します。アプリのコピー、検証用シナリオ、セーブはその実行専用の作業ディレクトリに置きます。

`-Journey Deadline` は、複数週送りで期限に達し、結果画面を閉じてゲームオーバーの通知とアプリ終了まで確認します。

`-Journey RouteDetails` は、路線別収支の同名2路線から選んだ区間の詳細を開きます。その路線を休止し、資金不足で再建が失敗した後、週送りで得た資金を使って同じ路線を再建します。

`-Journey Tutorial` は、練習ガイドの開閉とセーブ無効、終了の取消、敷設・購入・運行・週送りによる練習完了、タイトル復帰後の再開始と通常開始を確認します。

`-Journey All` でこれら5導線を続けて実行できます。

テストは専用の小さなシナリオでゲームを起動し、週送りの前後で画面の日付と所持金を確認します。原作の配布データは不要です。成功時は起動から終了までの秒数、失敗時は確認できなかった操作とゲームの状態を出力します。実行ごとのビルドのコピーとシナリオは `artifacts/e2e/run-*` に残ります。確認後に削除できます。通常の `dotnet test` と、実画面での手動チェックとは別に実行します。

対象の選び方と実測結果は [ADR 0055](docs/decisions/0055-wpf-e2e-first-week.md) を参照してください。

### 人口増加処理

回収したオリジナル1.52の `main.as`、`include.as`、`start.as` に基づいて実装しています。技術補正前の総人口 `Ap` を保持し、年次の自然増加と技術開発による人口比率を適用して、運行中の路線・長距離接続によるシェアに配分します。首都補正、整数の切り捨て順序、シェアの半減も原作に合わせています。

成長率の切り替え年は、原作コードが使用する「モード期限 `myear` + 100」を再現しています。原作コメントの「1980年」とコードの条件は一致していません。複数マップの同名都市は、総人口に一度だけ算入し、年次更新後の人口を共有します。

オリジナル1.52の配布物は[Web ArchiveのZIP](https://web.archive.org/web/20240721073537id_/http://hp.vector.co.jp/authors/VA037302/world/down/wnr152.zip)から取得できます。[ソーススクリプト付きCAB](https://web.archive.org/web/20240721073536id_/http://hp.vector.co.jp/authors/VA037302/world/down/wnr152.cab)も保存されています。シナリオのShift_JISとUTF-8に対応しています。取得した `whr_wpf/jnr` はGit管理対象外です。

原作の仕様を確認し、失われた挙動を復元するため、当時の配布物や付属資料の保存版を参照しています。原作のソースや日本鉄道網の元データは、このリポジトリや公開版には収録していません。

### 実行環境セットアップ

ランタイムを同梱しない WPF 配布物を実行するには、以下をインストールします。
開発環境としてセットアップしたものについては、本セクションの手順は不要です。
「始めから」を使う場合は、上記の手順でEXEファイルと同じ階層に `jnr` フォルダーを配置してください。
別のシナリオで遊ぶ場合は、タイトルの「シナリオ」から `index.mod`、地図画像、CSVが入ったフォルダーを選択してください。

- .NET Desktop Runtime 10（Windows x64、最新の 10.0.x）
   <https://dotnet.microsoft.com/download/dotnet/10.0>

## オリジナル版より改良された箇所

- 技術開発画面を開いたまま次週/次月送りが可能
- 路線をクリックすると路線情報画面を表示可能

## 未実装機能など制約事項

オリジナル版のver1.52比での未実装機能は以下の通りです。  
暇をみて追って開発する予定です。

- ゲーム全般
  - セーブ/ロード → 対応しました
    ゲーム画面の「セーブ」で `.whrsave`（形式2）を作成し、タイトルの「続きから」で開きます。地図を同梱しているため、元のシナリオフォルダーを移動しても再開できます。試作の形式1と旧 `save.dat` の読み込み・移行には対応していません。
  - チュートリアルモード → 対応しました
    タイトルの「チュートリアル」で、標準シナリオの京都〜大阪を使って敷設・編成購入・ダイヤ設定・週送りを練習できます。「終了」でタイトルに戻れます。練習内容は保存されません。
- シナリオ関連
  - jnrシナリオの敷設済路線の情報の読み込み  → 対応しました
  - 複数のモードの読み込み  → 対応しました
    一番上のモードの設定のみの読み込みに対応 → 対応しました
  - ゲーム内目標(路線敷設、技術開発等) → 対応しました
- ゲーム機能
  - 複数週送り
  - 路線毎収支情報の一覧表示
  - 複数マップ切り替え → 対応しました。最大16枚を前後のマップへ循環して切り替えられます。複数マップのセーブには全画像と表示中のマップを収録します。
  - 駅名表示ON/OFF
  - コンテキストメニューからの各種コマンド呼び出し → 対応しました
  - 編成削除 → 対応しました
  - 路線運行ダイヤ設定内での輸送力増強
  - 系統ダイヤ設定内でのスピードアップと輸送力増強

## ファイル構成

- whr_wpf.sln → ソリューションファイル
- whr_wpf
  - Model → ゲームロジック関連オブジェクト格納用ディレクトリ
  - Util → 各種ユーティリティー格納用ディレクトリ
  - View → View格納用ディレクトリ
  - ViewModel → ViewModelクラス格納用ディレクトリ
  - App.xaml → アプリケーション開始点
  - App.xaml.cs → アプリケーション開始点コードビハインド
  - AssemblyInfo.cs → アセンブリ情報
  - whr_wpf.csproj → C#プロジェクトファイル

## 設計

### モデル

基本的にはMVVMを採用しています。  
ただし、MVVMに基づいて実装すると難読化する割に保守性が上がらなさそうな箇所や、機能自体が少ない箇所については、コードビハインドにロジックを実装しています。  
また、MVVMに基づいている箇所は、コードビハインド内コンストラクタにてViewModelを初期化する作りとしています。

### 名前空間同士の依存関係について

ViewやViewModelをModelに依存させてはいますが、ModelをView側に依存させない構成にしております。  
Modelは可能な限りUIとは切り離したいです。(やむを得ない箇所は一部ありますが)

## ライセンス

オリジナルのものを継承し、以下に抵触しないようお願いいたします。

1. このゲームを利用して(他人に売る等)お金を稼ぐこと。
2. 無断で不特定多数に対して配布すること。
3. その他日本の法律に抵触すること

## あとがき

C#の経験には乏しく、WPFは初めて使いましたので、学習も目的とした開発となりました。  
読みづらい箇所、設計的に良くない箇所があると思いますが、申し訳ありませんがどうかよろしくお願いします。
