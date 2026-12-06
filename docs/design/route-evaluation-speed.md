# 区間ごとの評価速度の表示（#184）

## 現状と問題

- 評価速度の目標（mlbs）は、対象の全区間について `TotalNumberTrips(false) > 0 && CalcHyokaSpeed() >= 目標` を求め、週の終わりに判定する（`GameInfoLogic.CheckAchievement`、`GameInfoWeekly.CheckWeeklyGoals`）。
- 評価速度（`Line.CalcHyokaSpeed`）は、区間の直接便と区間を通る直通系統のうち編成を投入しているものの平均速度を、本数で重み付けせずに平均した値。未営業（未敷設・休止）か、ダイヤが「設定なし」（容量超過）のときは0を返す。
- Web の区間詳細（`NetworkPanel.razor`）・WPF の路線情報（`LineInfoViewModel`）は最高速度・本数・収支を表示するが、評価速度と、その内訳になる直通系統の速度は表示しない。目標表示（Web `GameText.Goals`、WPF `InfoViewModel`）は目標値だけを示す。
- そのため、列島幹線の戦後2モードで、どの区間が届いていないか、遅い直通列車・本数0・休止が原因かをプレイヤーが確かめられない（#172 の仕様レビュー）。ユーザーは評価速度の表示を許可した（2026-12-06）。

## 仕様

### 区間詳細

1. 営業中の区間には、目標の有無にかかわらず「評価速度」の行を出す。値は `CalcHyokaSpeed` の値（km/h）。旅客本数が0なら「運行なし」と出す。
2. Web は評価速度の行の下に内訳を出す（本数0で「運行なし」のときは出さない。本数があってダイヤ設定なしで0のときは「ダイヤ設定なしのため0」と添える）：直接便「直接 X km/h」と、区間を通る直通系統ごとの「系統名 Y km/h」（評価速度の計算に入るものだけ）。添え書きで「本数で重み付けしない平均」と示す。WPF は画面の幅が狭いため内訳を出さない。
3. 評価速度の目標があるモードで、区間が目標の対象なら、営業の有無にかかわらず「目標」の行を出す。まず目標判定と同じ条件で「条件を満たす」かを決め、満たさない場合だけ理由を次の順に分ける。WPF は行の幅に収めるため空白を省いた短い文（「目標150km/h：未営業」「目標150km/h：運行なし」「目標150km/h：あと27km/h」「目標150km/h：到達」）にする。
   1. 未営業（未敷設・休止）：「目標 150 km/h：未営業」。未敷設か休止かは、画面の既存の状態表示（Web `GameText.NetworkStatus`、WPF `LineStatus`）で示す。
   2. 旅客本数0：「目標 150 km/h：運行なし」
   3. 評価速度が目標未満（本数1以上で評価速度0の場合を含む）：「目標 150 km/h：あと 27 km/h」
   4. （条件を満たす場合）Web：「目標 150 km/h 以上（条件を満たす）」
4. 目標のないモード、対象外の区間、練習・フリーモード（目標解除後）では目標の行を出さない。

### 目標の進み具合

5. 評価速度の目標に未達の区間があるとき、Web の見出し（`App.razor` の常時表示）と概要の「現在の目標」の目標文字列で、評価速度の目標の直後に「（未達3区間）」と数だけを添える。未達がなければ何も添えない（ユーザー判断、2026-12-06）。見出しと概要で同じ文字列を使うため、概要では次の段落と数が重なるが、これは許容する。1955年モードでは開始直後から全15区間が未達で「（未達15区間）」と出るが、意図した表示である。
6. Web は概要（`GameOverview`）の「現在の目標」の下に別の段落を出す。
   - 未達がある：「評価速度の目標：未達3区間（東京〜横浜、盛岡〜青森、小倉〜博多）」。区間は「起点〜終点」で示し、最大3区間まで並べ、残りは「ほか N区間」とする。並びは路線の登録順。
   - 未達がない：「評価速度の目標：すべての対象区間が条件を満たしています（週の終わりに判定）」。所持金など他の条件の達成は示さない。
7. WPF は情報画面の達成目標で、速度目標の行の次に「　未達3区間」を別の行で出す（区間名は出さない）。

## 影響

- Core：速度目標の条件を、表示と判定で共有する（判定結果は変えない）。評価速度の内訳を取り出す公開メソッドを足し、`CalcHyokaSpeed` も同じ抽出を使う（値は変えない）。キャッシュはしない。対象は列島では15区間で、描画のたびに計算しても負担は小さい。
- Web：`NetworkPanel.razor`、`GameOverview.razor`、`App.razor`、`GameText`。目標文字列は、未達のある評価速度の目標のときだけ変わる。目標文字列を見る試験（`tests/web/Smoke.cjs:316,321`、`GameOverviewTests.cs:23,44`、`DeadlineTests.cs:44,109`）を確認した結果、速度目標を含む文字列の全体を照合する試験はなく、期待値の変更は不要。見出しは運行・編成の変更と週送りで App 全体が再描画されるため、既存の更新経路で足りる。スマホ幅の見出しは数文字長くなるだけで、既存の折り返しに収まることを確認する。区間詳細に「km/h」の行が増えるため、`tests/web/Smoke.cjs` で区間詳細の中を `getByText("… km/h", exact)` で探す箇所が衝突しないことを確認する。
- WPF：`LineInfoViewModel`・`LineInfoPage.xaml`（評価速度・目標の2行。既存の幅250・高さ20の行に収まる仕様3の短い文。フォントの代替で幅が変わり得るため、実装後に画面で確認する）、`InfoViewModel`。更新は既存の `InvokeAllNotify` で通知される。
- セーブ形式は変わらない（表示時に計算する）。旧モードのセーブは保存されている目標で表示する。
- `mlbs` を使うのは現状、列島幹線の戦後2モードだけ。他のシナリオでは評価速度の行だけが増える。地図間の路線も、地図に関係なく対象として数える。
- 文字入力検索、選択した区間の参照、画面遷移には触れない。
- 試遊コンソール（`scripts/scenarios/japan-era-playtest`）の速度の確認は判定条件の複製だが、ソリューション外の検証用のため置き換えない。

## 設計

- `Line` に `IReadOnlyList<EvaluationSpeedComponent> EvaluationSpeedComponents()` を加える。`EvaluationSpeedComponent`（`whr_core/Model/EvaluationSpeedComponent.cs`、`public sealed record EvaluationSpeedComponent(string ThroughName, int Speed)`）は判定時点の系統名（直接便なら null）と平均速度を持つ。抽出条件は現在の `CalcHyokaSpeed` と同じで、未営業・ダイヤ設定なしなら空（`CalcAverageSpeed` を呼ばない）。`CalcHyokaSpeed` はこの一覧の速度を long で合計して件数で割る（現行と同じ切り捨て）。現行も呼ぶたびに一覧を作っており、週次計算の負担は変わらない。
- `GameInfo` に次を加える（`GameInfoLogic.cs`、既存の `ExtractLinesByTargetType` を使う）。
  - `LineSpeedGoalStatus? EvaluateLineSpeedGoal(Line line)`：速度目標がない、または区間が対象外なら null。`LineSpeedGoalStatus` は目標速度・評価速度・状態（`LineSpeedGoalState`：`NotOperating`、`NoService`、`TooSlow`、`Met`）を持つ値（`whr_core/Model/LineSpeedGoalStatus.cs` に列挙と record を置く）。先に `IsLineSpeedGoalMet` で `Met` を決め、満たさないときだけ `!IsExist` → 本数0 → それ以外の順に理由を分ける。
  - `IReadOnlyList<Line> UnmetLineSpeedGoalLines()`：対象のうち `Met` でない区間を路線の登録順で返す。目標がなければ空。
  - `CheckAchievement` の速度目標の判定は `ExtractLinesByTargetType(target).All(line => IsLineSpeedGoalMet(line, goal))` とし、`EvaluateLineSpeedGoal` の `Met` も同じ `IsLineSpeedGoalMet` で決める。
- Web は `GameText` に、状態・内訳・進み具合を文字列にする関数を足し、Razor は表示だけにする。目標文字列は `GameText.Goals(GameInfo game)` に変え、中で `SelectedMode`・`MYear`・`UnmetLineSpeedGoalLines().Count` を使う。呼び出し元（見出し・概要）が未達数を渡し忘れる余地をなくす。既存の `Goals(Mode, int)` は Web 内の2か所だけが使う内部の関数のため、置き換えても互換性の問題はない。WPF は ViewModel のプロパティにする。

## テスト

- Core（`whr_coreTests`、小さな試験用データ）：
  - `EvaluationSpeedComponents` と `CalcHyokaSpeed` の一致（直接便のみ、直通系統あり、投入編成なしの系統を除く、未営業・ダイヤ設定なしで空、端数の切り捨て）。
  - `EvaluateLineSpeedGoal`：目標なし・対象外で null、未営業（未敷設・休止）、本数0、本数1以上で速度0、目標−1（TooSlow）、目標ちょうど（Met）。対象抽出（最重要幹線、最重要幹線＋幹線）。
  - `UnmetLineSpeedGoalLines` の順序、目標解除後に空。
  - 判定との一致は `NextWeek()` の `GoalsAchievedEvent` で確かめる（`CheckAchievement` は private）。
- シナリオ（`PublicJapanScenarioTests` の速度目標の既存試験）：遅い直通列車・本数0・回復の各段階で `UnmetLineSpeedGoalLines` を確かめる。
- Web（bUnit）：区間詳細の評価速度・内訳・目標の行と、目標文字列の未達数（未達あり・なし・目標なし）・概要の進み具合（未達あり・なし・4区間以上・目標なし）は新しい `EvaluationSpeedDisplayTests` に、見出しの未達数は App を描画する `DeadlineTests` に足す。
- WPF：`LineInfoViewModel`・`InfoViewModel` の文字列。

## 判断の記録

- 採用判断は ADR 0109 に記録する（0108 は #172 の PR #183 が使用）。追加する公開APIは既存に足すだけで、互換性に影響しないことも記録する。
- 「区間ごとの評価速度を画面に出すか」の判断待ちは #183 のブランチにだけある。#183 のマージ後にこのブランチをリベースし、判断待ちの該当節を削除して ADR 0109 を参照する。#183 より先にマージする場合は、#183 側で該当節を削除する。

## レビューの記録

- 仕様・影響レビュー：WPF で条件を満たした文言が行に収まらない（短い文を仕様に追加）、Met を先に判定する、内訳は系統の参照ではなく名前を持つ、などを反映した。
- 見出しへの未達数の追加の再レビュー：既存の試験の期待値は変わらないことを確認した。`Goals` の省略可能な引数は渡し忘れに気付けないため、`Goals(GameInfo)` にした。概要での数の重なりは許容と明記した。
- コードレビュー：WPF の路線情報は窓の高さが固定でスクロールしないため、行の追加でボタンが切れる見込みだった。上の余白を合わせて30px減らした。休止区間の試験、概要のちょうど3区間の境界、シナリオ試験の途中状態の確認を強め、Web の速度目標の行を種別の直後に移した。

## 検討して採らなかった案

- 見出しに未達の区間名まで出す：スマホ幅の見出しが長くなる。見出しは数だけにし、区間名は概要に出す。
- 概要の目標文字列には未達数を添えず段落だけにする：見出しと概要で目標文字列の関数を分ける必要があり、重なりを避ける利点より保守の負担が大きい。
- 内訳を出さない：遅い直通列車が原因かを確かめられず、問題の半分が残る。
- WPF にも内訳と区間名を出す：路線情報・情報画面とも幅が固定で収まらない。WPF の画面構成の見直しは本件の範囲外とする。
