# #174 Core の状態変更の組み合わせを検証する

## 確認範囲

基準は #175 マージ後の `c8785cf`。Windows で画面なしの公開 API を、潮凪地方、列島幹線「新幹線の時代」「高速網と路線整理」「明治日本の鉄道開発」と、区間・系統を絞った試験用データで実行した。主な対象は ADR 0004・0012・0014・0016・0019・0028・0029・0050・0051・0053。以下の結果は記載した操作と入力についてのもの。

| 契約 | 組み合わせ | 結果 |
| --- | --- | --- |
| 設備と編成の適合 | 狭軌の直接便・直通系統を設定 → 標準軌へ改築 → 週送り・自動ダイヤ見積もり | 設備と不一致の運行が残り、候補のない系統が自動案全体を拒否する。#173 に集約 |
| 共有区間の必要編成数 | 45 km 複線で直接便60本 → 同じ区間に直通60本を見積もり・適用 | 手動設定は既存直接便を6編成のまま維持するが、変更後のダイヤでは7編成が必要。一括案は既存便を示して拒否。#176 |
| 購入数・余剰在庫の境界 | 余剰1 → 初期・自作編成で最大整数の個数を購入 | 支払い後、余剰が `-2147483648` になる。#178 |
| 見積もり後の条件変更 | 見積もり → 追加購入で在庫変更 → 同じ承認を一括適用 | 4モードで拒否。列島幹線3モードでは資金、在庫、割当て、ダイヤが変更されないことも比較した |
| 手動と一括の再照合 | 直接便で編成AからBへの見積もり → 同本数・同費用の編成Cへ変更 → Bの見積もりを適用 | 手動は承認済みの必要数・費用・候補ダイヤが同じため適用可。一括は旧配備も承認に含めるため拒否。ADR 0050 の再照合対象の違い |
| 一括の運休 | 稼働線に設定 → 一括で運休を見積もり・適用 | 4モードで本数0・投入0、設備は敷設済みのまま。潮凪地方は検証用に資金を加算し、40 km/hの狭軌蒸気車を開発した |
| 開始時の自動案 | 通常開始 → 自動案を見積もる。明治は1区間を敷設してから実行 | 潮凪地方、新幹線の時代、明治は成功。高速網と路線整理は基準版で例外。#173 修正後は九州連絡を理由付きで外し、51件を見積もった |
| 減線・休止と系統 | 複線から減線 → 単線を休止 → 保存と復元 → 次週 | 潮凪地方と列島幹線3モードで、休止区間の旅客・週収支は0。直通の本数は0で区間から系統への参照を維持。明治は1区間を敷設して確認 |
| 週次処理・目標・人口 | 全営業線を休止 → 48週 | 4モードで例外、負の駅人口、目標達成イベントは0件 |
| 保存時の定義 | セーブを作成 → シナリオファイルを除いた環境で復元 | 保存時の駅、設定、運行を保存データの定義から復元する。既存のアーカイブ往復テストで確認 |
| セーブの割当て | 休止区間の保存値を使用編成数−1・本数3にして復元 | 4モードで矛盾した状態を受理した。通常の休止操作では再現せず、入力データの検証漏れ。#177 |
| 購入と運休時の返却 | 直接便に1編成を投入 → 余剰を上限まで購入 → 単線を休止 | 潮凪地方で返却後の余剰が `-2147483648`。#178の局所検査を加えた後も再現。#180 |

## 根拠と失敗する回帰テスト

- #176（高）。[手動設定](../../whr_core/Model/KeitoDiagram.cs) の `CalculateServiceSetting` が候補ダイヤで変更する系統の編成だけを計算する。[一括設定](../../whr_core/Model/GameInfoServicePlan.cs) の `CheckUneditedAllocations` は継続便も計算する。手順と修正前に失敗する期待値は [ServiceSettingQuoteTests](../../whr_coreTests/Model/ServiceSettingQuoteTests.cs) に残した。共有ダイヤが遅くなると、維持できる編成数より多い運行を収支や速度の計算へ渡す。
- #178（中）。[Composition と DefautltComposition](../../whr_core/Model/GameObjects.cs) の `Purchase` が支払い後に余剰を加算する。[CompositionPurchaseLimitTests](../../whr_coreTests/Model/CompositionPurchaseLimitTests.cs) で超過拒否、資金と余剰の維持、上限ちょうどを確認する。極端に大きな数量と所持金が必要だが、Core の購入 API で到達する。
- #177（中）。[保存グラフ](../../whr_core/Model/GameInfoSaveRestore.cs) の `RestoreSaveGraph` が数値と参照を個別に復元する。[GameSaveArchiveTests](../../whr_scenarioTests/Model/GameSaveArchiveTests.cs) で ZIP アーカイブ自体は正常な異常値が読込エラーになることを示す。運行と設備の状態が矛盾した保存データの受理を防ぐ。
- #180（中）。[休止処理](https://github.com/MenEnger/WHR_WPF/blob/c8785cf/whr_core/Model/Line.cs#L767) が編成を返却し、[余剰の加算](https://github.com/MenEnger/WHR_WPF/blob/c8785cf/whr_core/Model/GameObjects.cs#L388) があふれる。保有総数の上限として防ぐなら、下記の購入を資金・割当て・余剰の変更前に拒否する試験を使える。旧セーブ、設備変更の返却、一括購入を同じ契約にそろえるため、修正は #180 に分けた。

```csharp
// Game()、Line()、Stock() は CurrentBehaviorFixture の値。一次休止になるよう単線にする。
var game = Game();
var line = Line(game);
line.LaneNum = 1;
var train = Stock(game);
line.ApplyServiceSetting(line.PreviewServiceSetting(train, 1, game), game);
var count = int.MaxValue - train.HeldUnits;
game.Money = (long)train.Price * count;
var before = (game.Money, train.HeldUnits, line.useCompositionNum);
Assert.ThrowsException<InvalidOperationException>(() => game.BuyComposition(train, count));
Assert.AreEqual(before, (game.Money, train.HeldUnits, line.useCompositionNum));
```
