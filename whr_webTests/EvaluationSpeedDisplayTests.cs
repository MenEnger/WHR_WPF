using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

// 区間詳細の評価速度と、概要の評価速度の目標の進み具合（#184）。
[TestClass]
public sealed class EvaluationSpeedDisplayTests
{
    [TestMethod]
    public void RouteDetailShowsEvaluationSpeedBreakdownAndGoal()
    {
        using var ui = new BunitContext();
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var game = Game(speedGoal: 50);
        var line = Section(game, "A", "B", LineGrade.MostImportant);
        var stock = Stock(60);
        Direct(line, stock);
        var through = new KeitoDiagram { Name = "急行", start = line.Start, end = line.End, route = [line], useComposition = Stock(50), useCompositionNum = 1, runningPerDay = 1 };
        line.belongingKeitoDiagrams.Add(through);

        var panel = Render(ui, game, line);
        Assert.AreEqual("49 km/h", Value(panel, "評価速度"));
        Assert.AreEqual("直接 54 km/h、急行 45 km/h（本数で重み付けしない平均）", Value(panel, "評価速度の内訳"));
        Assert.AreEqual("目標 50 km/h：あと 1 km/h", Value(panel, "速度目標"));

        through.useComposition = stock;
        panel.Render();
        Assert.AreEqual("目標 50 km/h 以上（条件を満たす）", Value(panel, "速度目標"));

        line.diagram = DiagramType.None;
        panel.Render();
        Assert.AreEqual("0 km/h", Value(panel, "評価速度"));
        Assert.AreEqual("ダイヤ設定なしのため0", Value(panel, "評価速度の内訳"));
        Assert.AreEqual("目標 50 km/h：あと 50 km/h", Value(panel, "速度目標"));

        line.runningPerDay = 0;
        line.belongingKeitoDiagrams.Clear();
        panel.Render();
        Assert.AreEqual("運行なし", Value(panel, "評価速度"));
        Assert.IsNull(Value(panel, "評価速度の内訳"));
        Assert.AreEqual("目標 50 km/h：運行なし", Value(panel, "速度目標"));

        line.IsExist = false;
        panel.Render();
        Assert.IsNull(Value(panel, "評価速度"));
        Assert.AreEqual("目標 50 km/h：未営業", Value(panel, "速度目標"));
    }

    [TestMethod]
    public void RouteDetailOmitsTheGoalForLinesOutsideTheTargetOrWithoutGoal()
    {
        using var ui = new BunitContext();
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var game = Game(speedGoal: 50);
        var main = Section(game, "A", "B", LineGrade.Main);
        Direct(main, Stock(60));
        var panel = Render(ui, game, main);
        Assert.AreEqual("54 km/h", Value(panel, "評価速度"));
        Assert.IsNull(Value(panel, "速度目標"));

        var target = Section(game, "B", "C", LineGrade.MostImportant);
        game.SelectedMode.ClearGoals();
        panel = Render(ui, game, target);
        Assert.IsNull(Value(panel, "速度目標"));
    }

    [TestMethod]
    public void OverviewListsUnmetSectionsAndAddsTheCountToTheGoal()
    {
        using var ui = new BunitContext();
        var game = Game(speedGoal: 50);
        var lines = new[] { "A B", "B C", "C D", "D E" }
            .Select(pair => Section(game, pair[..1], pair[^1..], LineGrade.MostImportant)).ToArray();
        Section(game, "E", "F", LineGrade.Main);
        var panel = ui.Render<GameOverview>(parameters => parameters.Add(view => view.Game, game));
        StringAssert.Contains(panel.Markup, "最重要幹線の評価速度 50 km/h（未達4区間）");
        Assert.AreEqual("評価速度の目標：未達4区間（A〜B、B〜C、C〜D、ほか1区間）", panel.Find(".speed-goal-progress").TextContent);

        Direct(lines[3], Stock(60));
        panel.Render();
        Assert.AreEqual("評価速度の目標：未達3区間（A〜B、B〜C、C〜D）", panel.Find(".speed-goal-progress").TextContent, "3区間ちょうどなら「ほか」を付けない");

        foreach (var line in lines.Skip(1)) Direct(line, Stock(60));
        panel.Render();
        StringAssert.Contains(panel.Markup, "評価速度 50 km/h（未達1区間）");
        Assert.AreEqual("評価速度の目標：未達1区間（A〜B）", panel.Find(".speed-goal-progress").TextContent);

        Direct(lines[0], Stock(60));
        panel.Render();
        StringAssert.Contains(panel.Markup, "評価速度 50 km/h");
        Assert.IsFalse(panel.Markup.Contains("（未達"));
        Assert.AreEqual("評価速度の目標：すべての対象区間が条件を満たしています（週の終わりに判定）", panel.Find(".speed-goal-progress").TextContent);

        game.SelectedMode.ClearGoals();
        panel.Render();
        Assert.AreEqual(0, panel.FindAll(".speed-goal-progress").Count);
    }

    internal static GameInfo Game(int speedGoal)
    {
        var game = new GameInfo { BasicYear = 1880 };
        game.InitializeScenarioModes([new Mode
        {
            Year = 1880, MYear = 1890, goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, speedGoal),
            DefautltCompositions = [], LineSettings = [], KeitoDefaultSettings = []
        }]);
        game.StartMode(game.Modes.Single());
        return game;
    }

    internal static Line Section(GameInfo game, string start, string end, LineGrade grade)
    {
        Station Find(string name)
        {
            var station = game.stations.FirstOrDefault(item => item.Name == name);
            if (station is null) game.stations.Add(station = new Station { Name = name });
            return station;
        }
        var line = new Line
        {
            Name = $"{start}{end}線", Start = Find(start), End = Find(end), Distance = 9, IsExist = true,
            Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, bestSpeed = 60, LaneNum = 2,
            taihisen = TaihisenEnum.Every20km, diagram = DiagramType.LimittedExpressPrior, grade = grade
        };
        game.lines.Add(line);
        return line;
    }

    private static DefautltComposition Stock(int speed) => new()
    {
        Name = $"試験{speed}", BestSpeed = speed, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
        Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi, Tilt = CarTiltEnum.None
    };

    private static void Direct(Line line, IComposition stock)
    {
        line.useComposition = stock;
        line.useCompositionNum = 1;
        line.runningPerDay = 1;
    }

    private static IRenderedComponent<NetworkPanel> Render(BunitContext ui, GameInfo game, Line line)
        => ui.Render<NetworkPanel>(parameters => parameters
            .Add(view => view.Game, game)
            .Add(view => view.Stations, game.stations)
            .Add(view => view.Lines, game.lines)
            .Add(view => view.SelectedLine, line));

    private static string? Value(IRenderedComponent<NetworkPanel> panel, string term)
        => panel.FindAll(".selected-info dl div")
            .Where(item => item.QuerySelector("dt")?.TextContent == term)
            .Select(item => item.QuerySelector("dd")!.TextContent.Trim()).SingleOrDefault();
}
