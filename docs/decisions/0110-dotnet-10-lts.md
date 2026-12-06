# ADR 0110 .NET 10 LTS への移行

## 背景

.NET 9 のセキュリティサポートは 2026 年 11 月 10 日に終了した。Web 版はすでに .NET 10 を対象とする一方、WPF 版と共通ライブラリは .NET 9 を対象としていた。開発用 SDK と配布先のランタイムの両方で、セキュリティ修正を受けられる構成が必要になった。既存の Web 配布構成は [ADR 0058](0058-browser-game-runtime.md) を参照する。[Microsoft のサポートポリシー](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## 判断

WPF 本体と WPF テストを `net10.0-windows`、Core・シナリオと各テスト、シナリオ試遊 CLI を `net10.0` にそろえる。Web 版は既存の .NET 10 と共通ライブラリ参照を継続する。ランタイムを同梱しない WPF 配布物には、配布先で最新の .NET 10 Desktop Runtime を使う。

SDK の追加だけで運用する案では、WPF 実行時に .NET 9 が残る。共通ライブラリを複数の .NET バージョン向けに発行する案は、サポートが終了した .NET 9 を維持するためにビルドと検証の組み合わせが増える。単一の対象にそろえることで、既存の参照構成で Web と WPF をサポート対象にできる。

## 影響と確認

開発には .NET 10 SDK、Visual Studio を使う場合は .NET 10 対応版が必要になる。WPF の配布先には .NET 10 Desktop Runtime が必要になる。WPF・Core・シナリオの既存単体テスト、WPF の Release 発行と同梱シナリオの起動、Web テストと Release 発行、およびシナリオ試遊 CLI を確認する。NuGet の直接・推移的依存関係の監査結果を PR に記録する。

関連 Issue は [#169](https://github.com/MenEnger/WHR_WPF/issues/169)。
