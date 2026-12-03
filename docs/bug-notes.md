# 調査中に見つかった不具合候補

不具合候補は再現条件・根拠・影響と確認状況を記録する。仕様判断待ちは `pending-decisions.md`、起票済みのものは対応Issueを参照する。分離作業のついでに挙動を修正しない。

## 2026-10-07：車両・編成作成の入力検査

- 蒸気技術値0・使用期限前・要求速度0：CheckCreateVehicleが成功する一方、費用計算の蒸気技術値による除算でDivideByZeroExceptionになり得る。根拠はGameInfoLogic.csの蒸気判定とLogicUtil.CalcPurchaseCarCost。UI経由での到達可否とシナリオ入力条件は未確認。画面なしの操作窓口で、許可判定と実行の結果が食い違う候補として追跡する。
- 負の要求速度：車両チェックは上限しか見ず、編成速度は二乗平均のため負速度も正の速度になる。非正の編成数量は拒否せず除外される。根拠はCheckCreateVehicle、CheckMakeComposition、CalcCompositionBestSpeed。UIには速度0以上・数量0以上の操作制限があるが本体の入力検証は不足する可能性。負数拒否のADR 0004との適用範囲を確認する必要がある。今回は条件を変えず現状をテストする。
- 未定義の動力・軌間・座席・傾斜enum：既存検査では既知値の条件に該当せず通過し得る。UIが生成する値に限れば通常は出ないが、将来のWeb・共通操作窓口や外部入力では不整合を登録し得る。全操作の入力検証を整備するIssue #23/#28の段階で扱う。正常なゲーム入力の仕様と内部誤りを区別する。

上記は車両・編成の判定理由分離の対象外。モデル単体での再現結果は末尾に記載する。UI到達性と別Issue起票の必要性は後続調査で確認する。

## 2026-10-07：車両開発の確認文と編成の説明

- 車両開発確認文：VehicleDevelopViewModelの確認文は円単位まで含むAppendMoneyUnitの後に「拾万円」を追加するため、「円拾万円」になる。コードから確認済み、実ダイアログ未操作。Issue #27の表示整形に関連する別の表示修正候補。今回の理由分離では変更しない。
- 編成の負数量：検査・作成は非正数量を除外するが、CompositionMakeViewModel.Descriptionは速度・価格を全数量から計算する。負数量を直接設定すると説明と作成結果が不一致になり得る。通常の増減ボタンでは負数量にできず、他の入力経路は未確認。負数入力規則を決める際に説明側も揃える必要がある。

確認結果：VehicleValidationBehaviorTestsで、蒸気技術値0・要求速度0のチェック成功と実行時DivideByZeroException、負速度-40の編成が速度40として成立、未定義enumのチェック通過と編成作成を再現した。車両技術拒否・資金不足・費用計算失敗で資金と登録数は保持される。通常UI・シナリオからの到達性は未確認のままとする。

## 2026-10-07：ダイヤ設定画面の既存挙動候補

- 系統VMの本数エラー：KeitoDiagramSettingViewModel.RunningPerDayは上限超過時にErrorMsgを設定するが、適正な本数へ戻すとき消去しない。CanExecuteだけ回復し、上限エラー表示が残る可能性。コード確認、実画面未確認。
- 不足編成購入の取消・資金不足：両ダイヤ設定VMではExecuteWithMoneyが結果を返さず、取消や購入失敗の後も割当処理が続く。根拠は決定コマンドとViewModelBaseの確認・例外処理。実操作未確認。本体の編成不足による拒否と、画面の購入確認から運行切り替えまでの対応段階は [ADR 0050](decisions/0050-service-change-confirmation.md) を参照。

## 2026-10-07：設備操作の既存境界候補

- 待避線画面の拒否未捕捉：画面を開いた後に路線が休止または4線以上になった場合、TaihisenChangeViewModelの決定CanExecuteは選択有無のみを確認し、ChangeTaihiの拒否を捕捉しない。独自catchはMoneyShortExceptionのみ。コード確認済み、通常UIで画面をまたいで状態を変更できるかは未確認。今回catchは追加しない。
- 速度向上の入力境界：CanSpeedUpは現在速度で上限を判定し、改良回数は==5だけを拒否する。任意の上限直前速度からの増速で上限超過、回数6以上で制限通過が可能な候補。コード確認済み、通常UI/シナリオからの到達性未確認。入力規則の判断へ分離し今回は補正しない。

## 2026-10-07：編成管理画面の既存候補

- 購入ボタンの未選択：CompositionManageViewModel.BuyCommand.CanExecuteは数量だけを確認するため、編成未選択で正数量なら有効になり得る。確認文作成時のComposition.Price参照でnull例外の可能性。コード確認、実画面未確認。今回の数量不足分離で変更しない。
- 購入確認文の単位重複：CompositionManageViewModelもAppendMoneyUnitの後に「拾万円」を追加する。先に記録したVehicleDevelopViewModelと同型の表示問題。表示整形Issue #27の関連候補としてまとめて扱う。

## 2026-10-07：系統の頻度判定ループ候補

- KeitoDiagram.JudgeDiagramForRunningPerDayのwhile内switchはNone/未知diagramを扱わない。最大本数が要求へ届かず、その値がボトルネックとなる場合、状態が進まずループ終了しない可能性。コード上の候補、入力条件の到達性と実行再現は未確認。検証する場合は終了時間を統制し、通常のテスト実行を無期限に止めない。今回の拒否理由分離では変更しない。

## 2026-10-07：支払の負額入力候補

- GameInfo.SpendMoneyは負額を拒否せず、所持金が要求額以上なら減算の逆で資金を増やす。直接呼出で資金100/要求-25→125、Money通知1回、収入/支出集計は変化なしをテスト確認。UIから負額へ到達する条件は未確認。UI外の共通操作窓口の入力検証（#28）の関連候補。資金不足の文言分離では条件を変更しない。

## 2026-10-07：モード適用の不整合診断経路

- GameInfo.ApplyModeSettingの初期ダイヤ不整合はCannotContinueExceptionとなるが、ModeSelectPage.NavigateGameのSelectedMode設定にはcatchがなく、MainMenuPageのシナリオ読込診断保存へ接続されない。コード確認、実画面未確認。不整合モードを選ぶと案内・診断保存なしで伝播する可能性。建造拒否の分離へ混ぜず、共通操作窓口/シナリオ適用の診断境界で別途判断する。
- 既定の `jnr` に完結したモードがない場合、解析は空のモード一覧を返し、難易度選択後にModeSelectPageの初期表示で例外が出る。コード確認、実画面未確認。#11では任意フォルダー選択の経路だけを遷移前の診断・再選択へつなぐ。既定経路の扱いは別途追跡する。

## 2026-10-08：金額表示の大値境界

- 旧AppendMoneyUnitは10万円単位の入力をuncheckedで乗算し、命数法は兆以下4群だけを残す。入力100000000000は0円、long.MaxValueは10万円、long.MinValueは0円となり、288230376151711744は乗算後long.MinValueでMath.AbsがOverflowExceptionとなる。移動前の固定期待値12件で確認。通常UIでの到達条件は未確認。符号表示 #24とは区別した数値範囲の候補で、金額表示の責務移動では補正しない。

## 2026-10-08：休止路線の線数復元候補

- ConstructWindowViewModelは保存線数が1/2/4以外の場合に新しいLaneNumViewModelを作るが、LaneSuListへ追加しない。その値はItemsSourceに存在せず、再開画面で選択を復元できない可能性がある。コード確認のみ、通常UIやシナリオからの到達性・実画面の再現は未確認。#27の比較方式の変更とは別の選択肢構成の問題として扱い、今回は修正しない。

## 2026-10-08：投資入力と蒸気投資のバインド候補

- 蒸気投資ComboBox：TechnologyDevelopWindow.xaml:37のIsEnabledはCanSteamDevelopへバインドするが、TechnologyDevelopViewModelはCanSteamInvestを公開している。VisibilityはCanSteamInvestなので投資不可時には隠れる。コードで名称不一致を確認、実画面のバインド診断は未確認。累計投資表示の#24とは別の接続不整合候補。共通窓口の調査へ混ぜて修正しない。
- 未定義の投資額：weeklyInvestmentへ(int.MinValue)を直接設定すると、ChargeWeeklyTechnologyInvestments→AddMoneyでMoneyが変更された後、Math.Abs(increment)がOverflowExceptionとなり得て累計加算に届かない。コード確認のみ、実行再現・通常UI到達は未確認。UIは定義済みenumだけを選択させる。#28の本体入力検査で扱う候補で、途中失敗の巻戻しを今回自動採用しない。

## 2026-10-08：車両・編成作成の入力拒否の採用

上記の負速度・負数量・未定義enumについて、ユーザーが本体で契約違反を拒否する方針を回答した。未登録Car・1車種16両超と合わせてADR 0028へ採用判断を記録した。実装案のCore試験で拒否・不変性・境界を検証したが、ユーザー判断により既存方式で進め、Command方式の検討はIssue #60へ分離した。まだmasterへ適用済みではない。蒸気技術0/要求速度0の除算や算術overflowなど他の候補は今回修正しない。
