# 列島幹線の地方区間の試走

1985年の「列島物流の再編」（#151で「高速網と路線整理」に置き換え。下の再現コードは当時のシナリオ用）を標準難易度で開始し、ゲーム本体だけを使って各条件を48週進めた。基準は #159 マージ時点（`b1a78c7`）の列島幹線とし、乱数シード73・211を使った。小倉～博多は開業済みの単線、比較区間は非電化狭軌の単線を設計速度60 km/h・待避線20 kmごとで新設し、いずれも初期の「地域気動車」を割り当てた。

## 小倉～博多

| 条件 | 48週の延べ乗車数 | 貨物本数（日間本数の48週分の和） | 48週の区間差引（万円） |
| --- | ---: | ---: | ---: |
| 単線・1本/日 | 212,200～242,800 | 192 | −11,180～−5,960 |
| 単線・3本/日 | 214,400～245,400 | 96 | −22,670～−17,380 |
| 単線・5本/日 | 216,600～247,600 | 0 | −33,920～−28,490 |
| 両端人口2倍・単線・3本/日 | 828,600～945,700 | 96 | 7,090～8,060 |
| 元の人口・複線・3本/日 | 214,400～245,400 | 3,653～3,696 | 385,820～387,610 |

差引は区間の週次収入と支出の差の合計。複線化の工費は別途773,280～882,640万円で、48週の黒字による全額回収には至っていない。単線では旅客本数を増やすほど貨物の枠が減り、旅客の増加より貨物収入の減少が上回った。複線にした場合は人口を変えずに同程度の旅客と多くの貨物を運べた。

手元の原作シナリオとの照合では、小倉と博多はどちらも列島幹線の方が初期人口値が大きい。原作への人口合わせは、この区間の収入を改善する根拠にならない。

## 他区間

益田～下関、高松～松山、大分～宮崎は、単線・3本/日でいずれのシードも赤字だった。このシナリオには3区間を通る長距離貨物経路の設定がない。両端人口を2倍にすると乗車数は増えたが、どの区間も黒字にはならなかった。少人数の区間では週次収入の整数丸めも効く。

今回の4区間から全駅の人口を一律に変更する根拠は得られなかった。年代別モードの初期設備や貨物経路を検討する #151 では、駅人口と別に、開業済みの貨物ネットワークと単線の容量配分を比較する。

## 再現

以下を、作業ディレクトリのルートから `whr_scenario/whr_scenario.csproj` を参照する .NET 9 コンソールで実行する。調べる端点・シード・本数と人口倍率を変更する。他区間も同じ手順で、未敷設なら `Construct` してから運行を設定する。

```csharp
using whr_wpf.Model;
using whr_wpf.Util;

foreach (int seed in new[] { 73, 211 })
foreach (var (trips, population, doubleTrack) in new[]
{
    (1, 1, false), (3, 1, false), (5, 1, false), (3, 2, false), (3, 1, true)
})
{
    var game = ScenerioLoadUtil.LoadFile(Path.GetFullPath("assets/scenarios/japan"), null, new Random(seed));
    game.Difficulty = DifficultyLevelEnum.Normal;
    game.StartMode(game.Modes.Single(mode => mode.Name == "列島物流の再編"));
    var line = game.lines.Single(line => line.Start.Name == "小倉" && line.End.Name == "博多");
    var train = game.compositions.Single(item => item.Power == PowerEnum.Diesel);
    line.Start.Population *= population;
    line.End.Population *= population;
    long buildCost = 0;
    if (doubleTrack)
    {
        buildCost = line.CalcAddLaneCost(game);
        line.AddLane(game);
    }
    line.ApplyServiceSetting(line.PreviewServiceSetting(train, trips, game), game);
    long passengers = 0, freight = 0, balance = 0;
    for (int week = 0; week < 48; week++)
    {
        game.NextWeek();
        passengers += line.passengersLastWeek * 100L;
        freight += line.kamotsuNumLastWeek;
        balance += (line.incomeLastWeek - line.outlayLastWeek) * 10L;
    }
    Console.WriteLine($"{seed} {trips} {population} {doubleTrack} {passengers} {freight} {balance} {buildCost * 10L}");
}
```
