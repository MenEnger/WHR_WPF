# Web版の機能対応表

現行WPF版の実装済み機能を、レビュー可能な単位のPRでWeb版に移す。段階ごとに操作、失敗時の状態、キーボード操作と狭い画面での到達性を確認する。未完了の段階を公開画面の操作として表示しない。

段階1の最初の実装では、Edgeで通常進行、目標達成後の継続、タイトルへの復帰を確認済み。通常モード・フリーモードの期限切れと再開始は、期限直前のゲームを使ってWebコンポーネント試験で確認する。

[駅・路線・系統の詳細](../decisions/0081-web-network-information.md) は設備、旅客・貨物、収支を扱い、駅や系統から接続・経由路線の詳細へ移動できる。

段階2では [建設・単線休止・再建](../decisions/0059-web-route-works.md) と [営業中の路線の作り直し](../decisions/0075-web-operating-route-rebuild.md) を扱う。

設備改良は [直接路線の速度向上](../decisions/0072-web-direct-speed-upgrade.md)、[電化・非電化・改軌](../decisions/0073-web-track-standard-upgrades.md)、[増減線・待避線](../decisions/0074-web-track-layout-upgrades.md)、[直接・系統の輸送力向上](../decisions/0076-web-service-capacity.md)、[系統の速度向上](../decisions/0077-web-through-speed-upgrade.md) を扱う。

段階3は [週次技術投資](../decisions/0064-web-technology-investment.md)、[車両開発](../decisions/0065-web-vehicle-development.md)、[編成作成](../decisions/0066-web-composition-creation.md)、[編成の売買と削除](../decisions/0067-web-composition-trading.md) を扱う。

段階4の個別設定は [路線の直接ダイヤ](../decisions/0068-web-direct-service.md)、[定義済みの系統ダイヤ](../decisions/0069-web-through-service.md)、[運行の予測](../decisions/0083-web-service-forecasts.md) を扱う。一括設定は [自動ダイヤ](../decisions/0070-web-automatic-service-plan.md) と [半自動ダイヤ](../decisions/0071-web-semiautomatic-service-plan.md) を扱う。

段階5は [次月と複数週送り](../decisions/0060-web-week-advance.md)、[全体情報](../decisions/0078-web-game-overview.md)、[路線別収支](../decisions/0079-web-line-financial-overview.md) を扱う。

段階6は [ローカルシナリオと地図切替](../decisions/0061-web-local-scenario.md) と [地図メニュー](../decisions/0082-web-map-context-actions.md) を扱う。

段階7は [共有セーブ形式のストリーム入出力](../decisions/0062-save-archive-streams.md)、[Webのダウンロード・再開](../decisions/0063-web-save-resume.md)、[練習モード](../decisions/0080-web-practice.md) を扱う。

| 段階 | 対象 | Web向けに検討する差 |
| --- | --- | --- |
| 1 | 独自シナリオ、難易度、地図・一覧からの駅と路線の選択、週送り、目標・終了 | 駅と路線の情報を同じ画面のパネルに表示。終了確認後にタイトルへ戻る |
| 2 | 路線の建設・休止・再建、電化・速度・軌道・線数・待避線 | 選択した路線の近くに操作を置き、見積もりを確認して適用 |
| 3 | 技術開発、車両開発、編成作成・購入・売却 | 投資不可や編成を売却できない理由を操作のそばに表示 |
| 4 | 路線と系統のダイヤ・速度・輸送力、半自動・自動ダイヤ | 適用前に費用、変更と警告を一つの確認画面で見せる |
| 5 | 月送り、複数週、全体情報、前週と累計の路線別収支 | 週次の結果と通知を画面内に表示し、処理を止めた理由を残す |
| 6 | シナリオ取り込み、モード選択、複数マップ、駅名表示、文脈別の操作 | ローカルで選んだファイル一式を解析し、地図は切り替え前に読込を確定。文脈別操作はキーボードとタッチでも使えるようにする |
| 7 | 保存・再開、練習モード | `.whrsave` をダウンロードし、ファイル選択で再開。練習は独立したゲームとして保存対象外 |
| 8 | WPFとの差分確認と主要導線E2E、静的配信 | 既存仕様と異なる決定・理由を記録し、公開用ファイルだけでの動作を確認 |

保存と再開では既存アーカイブとの相互運用を評価する。ファイルの選択を取り消した場合や読み込みが失敗した場合は、現在のゲームを維持する。選択画面と詳細を分ける場合は、閉じた後に元の操作へフォーカスを戻す。

配布時は `dotnet publish` が生成する静的ファイルを使う。Edgeでは公開ファイルだけをリポジトリ名のサブパスから読み込み、主要操作をPC幅・スマートフォン幅で確認する。GitHub Pagesへの公開設定はリポジトリの管理操作として別に扱う。
