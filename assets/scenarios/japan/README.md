# 列島幹線

日本列島の主要都市と港をつなぐ、36駅・44区間のシナリオです。「港と幹線の復興」（1955年）は6区間、「列島物流の再編」（1985年）は13区間が運行済みの状態から始まります。人口、貨物、運行、技術、路線長はゲーム用の設定です。路線長は都市間の直線距離を1.18倍した概算です。

## 地図の出典

海岸線は Natural Earth 1:10m Admin 0 Countries v5.1.2 の日本のポリゴンを投影し、本州・北海道・四国・九州と周辺の島を描画しました。Natural Earth のデータはパブリックドメインです。[データ](https://github.com/nvkelso/natural-earth-vector/blob/v5.1.2/geojson/ne_10m_admin_0_countries.geojson) · [利用条件](https://www.naturalearthdata.com/about/terms-of-use/)

## 地図とシナリオを作り直す

`map.svg` が地図のベクター原稿です。地図と駅座標は同じ投影式で生成します。ゲーム用 `map.bmp` はこのSVGを980×684ピクセル・24ビットに変換したものです。

ルートのREADMEにある Node.js・Playwright・Edge の環境を用意し、リポジトリのルートで実行します。地理データを手元に用意した場合は、引数でそのファイルを指定できます。スクリプトは指定版のSHA-256を照合します。

```powershell
node scripts/scenarios/generate-japan.cjs
```

駅・路線・モードを編集するときは `scripts/scenarios/japan-network.cjs` を変更して再生成します。WPFとWebの通常ビルドは生成済みファイルを使います。
