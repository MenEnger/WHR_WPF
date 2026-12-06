using whr_wpf.Model;
using whr_wpf.Util;

// 使い方: dotnet run -c Release --project scripts/scenarios/japan-era-playtest -- [難易度] [シード...]
// ソリューション外のため、Coreの公開APIを変えたときは手動でビルドを確認する。
// 各モードを「放置」と、想定攻略を機械的に行う「操作」で期限まで進め、達成時期を出力する。
// 「高速網と路線整理」は、地方線を休止しない「操作（休止なし）」も出力し、休止が必須でないことを確かめる。
// 「明治日本の鉄道開発」は、開業区間をすぐ運行して技術にも先に投資する「操作（順次運行・先行投資）」も出力し、資金が尽きて詰まないことを確かめる。
// csproj で出力先へコピーした生成済みシナリオを読む。
var scenario = Path.Combine(AppContext.BaseDirectory, "japan");
var difficulty = args.Length > 0 ? Enum.Parse<DifficultyLevelEnum>(args[0]) : DifficultyLevelEnum.Normal;
int[] seeds = args.Length > 1 ? args.Skip(1).Select(int.Parse).ToArray() : [73, 211, 5, 17, 99];
var modes = ScenerioLoadUtil.LoadFile(scenario, null, new Random(1)).Modes.Select(mode => mode.Name).ToArray();

foreach (var modeName in modes)
foreach (var (label, strategy) in Plays(modeName))
foreach (var seed in seeds)
{
    var game = ScenerioLoadUtil.LoadFile(scenario, null, new Random(seed));
    game.Difficulty = difficulty;
    game.StartMode(game.Modes.Single(mode => mode.Name == modeName));
    string result = "未達";
    try
    {
        while (true)
        {
            strategy?.Invoke(game);
            if (game.NextWeek().OfType<GoalsAchievedEvent>().Any()) { result = $"{game.Year}年{game.Month}月に達成"; break; }
        }
    }
    catch (GameOverException error) { result = $"{error.Failure.Year}年に終了（{error.Failure.Reason}）"; }
    var backbone = game.lines.Where(line => line.grade == LineGrade.MostImportant).ToArray();
    Console.WriteLine($"{modeName}\t{label}\tシード{seed}\t{result}\t所持金{game.Money / 1000}億円\t" +
        $"最重要幹線{backbone.Count(line => line.IsExist)}/{backbone.Length}区間\t最低評価速度{backbone.Min(line => line.CalcHyokaSpeed())} km/h");
}

static IEnumerable<(string Label, Action<GameInfo> Strategy)> Plays(string modeName)
{
    yield return ("放置", null);
    yield return ("操作", Strategy.For(modeName, closeLocal: true));
    if (modeName == "高速網と路線整理") yield return ("操作（休止なし）", Strategy.For(modeName, closeLocal: false));
    if (modeName == "明治日本の鉄道開発") yield return ("操作（順次運行・先行投資）", Strategy.MeijiStepwise);
}

/// <summary>想定攻略を単純化した操作。上手な遊び方ではなく、達成可能性の下限を見る。</summary>
static class Strategy
{
    // 最重要幹線を、東海道→東北→山陽・鹿児島の順に扱う。
    private static readonly string[] Backbone =
        ["東京 横浜 静岡 名古屋 京都 大阪", "東京 宇都宮 福島 仙台 盛岡 青森", "大阪 岡山 広島 下関 小倉 博多"];

    // closeLocal は「高速網と路線整理」だけで使う。
    public static Action<GameInfo> For(string mode, bool closeLocal) => mode switch
    {
        "明治日本の鉄道開発" => game => { Extend(game); if (BackboneLines(game).Take(5).All(line => line.IsExist)) Plan(game); InvestSteam(game, early: false); },
        "新幹線の時代" => game => { Rebuild(game, 210, 150); Plan(game); },
        "高速網と路線整理" => game => { Rebuild(game, 270, 200); if (closeLocal) CloseLocalDeficits(game); Plan(game); },
        _ => throw new ArgumentException(mode)
    };

    // 明治: 東京から隣接する最重要幹線を安い順に敷き、開業区間を初めから自動ダイヤ案で運行する。技術にも開始時から投資する。
    public static void MeijiStepwise(GameInfo game)
    {
        var built = game.lines.Where(line => line.IsExist).ToList();
        var next = BackboneLines(game)
            .Where(line => !line.IsExist && built.Any(b => b.Start == line.Start || b.Start == line.End || b.End == line.Start || b.End == line.End))
            .MinBy(line => ConstructCost(line, game));
        if (next is not null && game.Money > ConstructCost(next, game) + 3000)
            next.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
        Plan(game);
        InvestSteam(game, early: true);
    }

    private static long ConstructCost(Line line, GameInfo game) =>
        line.CalcConstructCost(45, 1, RailTypeEnum.Iron, RailGaugeEnum.Narrow, false, TaihisenEnum.Every20km, game);

    // 明治: 全通後は所持金300億円超で週5億円、100億円超で週1億円を蒸気の開発に投資し、それ以下は止める。
    // early では全通前も、所持金100億円超なら週1億円を投資する。
    private static void InvestSteam(GameInfo game, bool early)
    {
        if (!game.CanSteamDevelop()) return;
        bool completed = BackboneLines(game).All(line => line.IsExist);
        var amount = completed && game.Money > 300000 ? InvestmentAmountEnum.OK5
            : (completed || early) && game.Money > 100000 ? InvestmentAmountEnum.OK1
            : InvestmentAmountEnum.Nothing;
        game.SetSteamInvestment(amount);
    }

    private static IEnumerable<Line> BackboneLines(GameInfo game)
    {
        foreach (var stops in Backbone.Select(route => route.Split(' ')))
            for (int i = 1; i < stops.Length; i++)
                yield return game.lines.Single(line => (line.Start.Name, line.End.Name) == (stops[i - 1], stops[i])
                    || (line.Start.Name, line.End.Name) == (stops[i], stops[i - 1]));
    }

    // 毎月、自動ダイヤ案の購入額が所持金の半分以下なら適用する。
    private static void Plan(GameInfo game)
    {
        if (game.Week != 1) return;
        try
        {
            var quote = game.PreviewAutomaticServicePlan();
            if (quote.Cost <= game.Money / 2) game.ApplyServicePlan(quote);
        }
        catch (ServiceSettingRejectedException) { }
    }

    // 明治: 東海道から順に、45 km/hの非電化狭軌単線で敷設する。開業済みの東京～横浜を除き、東海道の全通までは運行しない。
    private static void Extend(GameInfo game)
    {
        var next = BackboneLines(game).FirstOrDefault(line => !line.IsExist);
        if (next is null) return;
        long cost = next.CalcConstructCost(45, 1, RailTypeEnum.Iron, RailGaugeEnum.Narrow, false, TaihisenEnum.Every20km, game);
        if (game.Money > cost + 5000)
            next.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
    }

    // 戦後: 標準軌電車を開発し、最重要幹線を標準軌・電化・複線で作り直す。
    // 速度目標に届かない区間は高速編成へ差し替え、必要なら線増する。
    private static void Rebuild(GameInfo game, int speed, int goal)
    {
        string name = $"高速{speed}";
        if (!game.vehicles.Any(vehicle => vehicle.Name == name))
        {
            game.DevelopVehicle(name, speed, PowerEnum.Electricity, CarGaugeEnum.Regular, SeatEnum.Rotatable, CarTiltEnum.None);
            game.CreateComposition(name, [new KeyValuePair<Car, int>(game.vehicles.Single(vehicle => vehicle.Name == name), 12)]);
        }
        var target = BackboneLines(game).FirstOrDefault(line => !(line.gauge == RailGaugeEnum.Regular && line.bestSpeed >= speed));
        if (target is not null)
        {
            long cost = target.CalcConstructCost(speed, 2, RailTypeEnum.Iron, RailGaugeEnum.Regular, true, TaihisenEnum.Every20km, game);
            if (game.Money > cost + 50000)
                target.Construct(speed, RailTypeEnum.Iron, true, RailGaugeEnum.Regular, 2, TaihisenEnum.Every20km, game);
        }
        if (game.Week != 3) return;
        var fast = game.compositions.Single(composition => composition.Name == name);
        foreach (var line in BackboneLines(game).Where(line => line.gauge == RailGaugeEnum.Regular && line.bestSpeed >= speed && line.CalcHyokaSpeed() < goal))
        {
            try
            {
                if (line.LaneNum < 4 && line.CanAddLane() && game.Money > line.CalcAddLaneCost(game) + 50000) line.AddLane(game);
                int trips = Math.Max(1, Math.Min(line.runningPerDay, line.GenkaiHonsuuUnderCurrent(game.genkaikyoyo)));
                var quote = line.PreviewServiceSetting(fast, trips, game);
                if (quote.Cost < game.Money / 4) line.ApplyServiceSetting(quote, game);
            }
            catch (ServiceSettingRejectedException) { }
        }
    }

    // 1985: 毎年6月、前週が赤字の地方線を休止する。
    private static void CloseLocalDeficits(GameInfo game)
    {
        if (game.Month != 6 || game.Week != 1) return;
        foreach (var line in game.lines.Where(line => line.IsExist && line.grade == LineGrade.Local
            && line.incomeLastWeek - line.outlayLastWeek < 0).ToList())
            while (line.IsExist && line.CanReduceOrRemoveLane()) line.ReduceOrRemoveLane(game);
    }
}
