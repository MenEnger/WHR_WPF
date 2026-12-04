using whr_wpf.Model;

namespace whr_web.Game;

internal static class CoastalScenario
{
    public const string Name = "潮凪地方";

    public static GameInfo Start(DifficultyLevelEnum difficulty) => Create(difficulty, practice: false);

    public static (GameInfo Game, PracticeProgress Progress) StartPractice()
    {
        var game = Create(DifficultyLevelEnum.VeryEasy, practice: true);
        return (game, new PracticeProgress(game, game.lines.Single(line => line.Name == "朝峰線"), game.compositions.Single()));
    }

    private static GameInfo Create(DifficultyLevelEnum difficulty, bool practice)
    {
        var game = new GameInfo { Difficulty = difficulty };
        game.InitializeScenarioSettings(new ScenarioSettings
        {
            Version = 3, BasicYear = 1880, Season = SeasonEnum.Constantly, SteamYear = 1970,
            Cargo = KamotsuEnum.DecreaseFrom1970, FarePerKm = 10, Rpm = 100,
            // 開始時の資金でも短い単線の新設と再建を選べる工費にする。
            LineMakeCost = 2, TechCost = 100, SubsidyStartYear = 1880, SubsidyEndYear = 1890,
            SubsidyAmount = 45
        });
        game.InitializeScenarioNetwork(new ScenarioNetwork(
            [
                new("潮凪港", 1, StationSize.Capital, 284, 443, 72_000, 60),
                new("浜風", 1, StationSize.Other, 412, 527, 19_000, 22),
                new("白浦", 1, StationSize.Transit, 547, 400, 42_000, 40),
                new("柊野", 1, StationSize.Transit, 473, 253, 33_000, 27),
                new("朝峰", 1, StationSize.Other, 652, 157, 12_000, 18),
                new("青河", 1, StationSize.Other, 739, 296, 23_000, 29),
                new("遠瀬", 1, StationSize.Other, 692, 493, 18_000, 24),
                new("夕浜", 1, StationSize.Other, 209, 279, 15_000, 17)
            ],
            [
                new("湾岸線", 0, 1, LineGrade.Main, 18, LinePropertyType.Plain),
                new("湾岸線", 1, 2, LineGrade.Main, 25, LinePropertyType.Plain),
                new("中央線", 2, 3, LineGrade.Main, 26, LinePropertyType.JapaneseInterCity),
                new("朝峰線", 3, 4, LineGrade.Local, 34, LinePropertyType.Mountain),
                new("青河線", 3, 5, LineGrade.Local, 42, LinePropertyType.Plain),
                new("東岬線", 2, 6, LineGrade.Local, 28, LinePropertyType.Plain),
                new("夕浜線", 7, 0, LineGrade.Local, 24, LinePropertyType.Plain)
            ], [], []));

        var mode = new Mode
        {
            Name = practice ? "潮凪地方の練習" : Name, Year = 1880, Money = practice ? 20_000 : 3_000,
            MYear = 1890, goalMoney = practice ? null : 6_000,
            DefautltCompositions = practice ? [PracticeTrain()] : [], KeitoDefaultSettings = [],
            LineSettings = Enumerable.Range(0, game.lines.Count).Select(index => new Mode.LineDefaultSetting
            {
                IsExist = index < 3, LaneNum = index < 3 ? 1 : 0, bestSpeed = index < 3 ? 60 : 0,
                Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = false
            }).ToList()
        };
        game.InitializeScenarioModes([mode]);
        game.StartMode(game.Modes.Single());
        return game;
    }

    private static DefautltComposition PracticeTrain()
    {
        var train = new DefautltComposition
        {
            Name = "潮凪の蒸気編成", BestSpeed = 60, CarCount = 4, Price = 100,
            Power = PowerEnum.Steam, Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        };
        train.Release(1);
        return train;
    }
}
