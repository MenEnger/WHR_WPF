# 列島幹線

日本列島の主要都市と港をつなぐ、41駅・56区間のシナリオです。青森～東京～大阪～下関～博多の15区間を最重要幹線、需要の少ない16区間を地方線としています。甲府～名古屋と金沢～長野は途中駅を集約した区間として建設できます。追加した高崎・宮崎・益田・新宮・網走の接続方面は原作シナリオを参照し、列島幹線の駅構成に合わせて設定しました。人口、貨物、運行、技術、路線長はゲーム用の設定です。路線長は都市間の直線距離を1.18倍した概算です。

年代ごとに3つのモードがあります。「新幹線の時代」（1955年）は全国の狭軌網から始まり、1985年末までに最重要幹線すべての評価速度を150 km/h以上にします。「高速網と路線整理」（1985年）は東京～博多・東京～盛岡の新幹線と在来線を引き継ぎ、2015年末までに最重要幹線を200 km/h以上にします。達成した週に所持金2兆円以上が必要で、赤字の地方線を休止すると所持金目標に早く届きます。評価速度は区間の運行と直通列車の平均のため、遅い直通列車は高速の編成に替えてください。「明治日本の鉄道開発」（1872年）は東京～横浜だけが開業した状態から、1912年末までに最重要幹線を全通させ、最高100 km/hの蒸気機関車を開発します。開発には技術投資が必要です。開始年は新橋～横浜の開業年です。条件の検討と試遊結果は[年代別モードの設計](../../../docs/design/japan-era-modes.md)にあります。[新橋～横浜の開業資料](https://www.ndl.go.jp/kaleido/entry/32/1.html)

釧路～網走は釧網本線です。実在する路線名を使い、複数路線を集約した区間では主要な経由路線名を「・」で併記しています。表示名とゲーム内の軌道規格・開業状態は別に設定できます。[JR北海道](https://www.jrhokkaido.co.jp/corporate/company/com_02.html) · [JR東日本](https://www.jreast.co.jp/map/pdf/map_tokyo.pdf) · [JR東海](https://company.jr-central.co.jp/company/area/) · [JR西日本](https://www.jr-odekake.net/route/) · [JR九州](https://www.jrkyushu.co.jp/company/info/data/line_km.html)

## 地図の出典

海岸線は Natural Earth 1:10m Admin 0 Countries v5.1.2 の日本のポリゴンを投影しました。主要四島を基準に地図へ大きく収めるため、伊豆半島の張り出しを簡略化し、伊豆諸島など一部の島を省略しています。Natural Earth のデータはパブリックドメインです。[データ](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_admin_0_countries.geojson) · [利用条件](https://www.naturalearthdata.com/about/terms-of-use/)

## 地図とシナリオを作り直す

`map.svg` が地図のベクター原稿です。地図と駅座標は同じ投影式で生成します。ゲーム用 `map.bmp` はこのSVGを980×684ピクセル・24ビットに変換したものです。

ルートのREADMEにある Node.js・Playwright・Edge の環境を用意し、リポジトリのルートで実行します。地理データを手元に用意した場合は、引数でそのファイルを指定できます。スクリプトは指定版のSHA-256を照合します。

```powershell
node scripts/scenarios/generate-japan.cjs
```

駅・路線・モードを編集するときは `scripts/scenarios/japan-network.cjs` を変更して再生成します。WPFとWebの通常ビルドは生成済みファイルを使います。

モードの開始条件や目標を変えたときは、放置と単純な操作で各モードを期限まで進める試遊プログラムで達成時期を確認できます。

```powershell
dotnet run -c Release --project scripts/scenarios/japan-era-playtest
```
