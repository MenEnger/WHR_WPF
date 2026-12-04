# 列島幹線

日本列島の主要都市と港をつなぐ、41駅・56区間のシナリオです。「港と幹線の復興」（1955年）は6区間、「列島物流の再編」（1985年）は13区間が運行済みの状態から始まります。甲府～名古屋と金沢～長野は途中駅を集約した区間として建設できます。追加した高崎・宮崎・益田・新宮・網走の接続方面は原作シナリオを参照し、列島幹線の駅構成に合わせて設定しました。人口、貨物、運行、技術、路線長はゲーム用の設定です。路線長は都市間の直線距離を1.18倍した概算です。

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
