using Bunit;
using Microsoft.Extensions.DependencyInjection;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class DeadlineTests
{
    // タイトル画面の既定は列島幹線のため、期限の検査に使う潮凪地方を選び直してから始める。
    internal static void StartCoastal(IRenderedComponent<App> screen)
    {
        // 既定の読込が終わる（選択肢が押せる）まで待ってから選び直す。
        screen.WaitForAssertion(() =>
        {
            Assert.AreEqual("列島幹線", screen.Find("#start-heading").TextContent);
            Assert.IsFalse(screen.FindAll(".scenario-choices button").Any(button => button.HasAttribute("disabled")));
        }, TimeSpan.FromSeconds(10));
        screen.FindAll(".scenario-choices button").Single(button => button.TextContent == "潮凪地方").Click();
        screen.WaitForAssertion(() => Assert.AreEqual("潮凪地方", screen.Find("#start-heading").TextContent), TimeSpan.FromSeconds(10));
        screen.Find(".start-actions button.primary").Click();
        screen.WaitForAssertion(() => Assert.IsTrue(screen.FindAll(".advance").Any()), TimeSpan.FromSeconds(10));
    }

    [TestMethod]
    public void UnmetDeadlineShowsTheFinalStateAndAllowsStartingOver()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        GameInfo? started = null;
        int starts = 0;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>((DifficultyLevelEnum difficulty) =>
        {
            started = Start(difficulty, goal: 9_000);
            if (++starts == 1) SetFinalWeek(started);
            return started;
        });
        var screen = ui.Render<App>();
        StartCoastal(screen);
        StringAssert.Contains(screen.Markup, "1880年12月・第4週");

        screen.Find(".advance").Click();
        StringAssert.Contains(screen.Markup, "1881年1月・第1週");
        StringAssert.Contains(screen.Find("[role=alert]").TextContent, "1880年末までに目標を達成できなかった");
        Assert.IsTrue(screen.Find(".advance").HasAttribute("disabled"));
        Assert.AreEqual(1881, started!.Year);

        screen.Find("[data-panel-trigger=game-overview]").Click();
        StringAssert.Contains(screen.Find(".weekly-trends").TextContent, "週送り後に実績が表示されます。");
        Assert.AreEqual(0, screen.FindAll(".weekly-trends tbody tr").Count);

        screen.FindAll(".system-actions button").Single(button => button.TextContent == "タイトルへ").Click();
        screen.Find("[aria-label=終了確認] button.primary").Click();
        StartCoastal(screen);
        Assert.AreEqual(2, starts);
        Assert.IsFalse(screen.Find(".advance").HasAttribute("disabled"));
        Assert.IsFalse(screen.FindAll(".notice.error").Any());
        StringAssert.Contains(screen.Markup, "1880年1月・第1週");
        screen.Find(".advance").Click();
        StringAssert.Contains(screen.Markup, "1880年1月・第2週");
        Assert.AreEqual("0円", screen.Find(".stat:last-child dd").TextContent);
    }

    [TestMethod]
    public void FreeModeDeadlineDoesNotSayTheGoalWasMissed()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        GameInfo? started = null;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>(
            (DifficultyLevelEnum difficulty) => started = Start(difficulty, goal: 1));
        var screen = ui.Render<App>();
        StartCoastal(screen);
        screen.Find(".advance").Click();
        StringAssert.Contains(screen.Markup, "目標達成");
        Assert.IsFalse(screen.Find(".advance").HasAttribute("disabled"));

        SetFinalWeek(started!);
        screen.Find(".advance").Click();
        StringAssert.Contains(screen.Markup, "2301年1月・第1週");
        var alert = screen.Find("[role=alert]").TextContent;
        StringAssert.Contains(alert, "フリーモードの最終年（2300年）が終了");
        Assert.IsFalse(alert.Contains("目標を達成できなかった", StringComparison.Ordinal));
        Assert.IsTrue(screen.Find(".advance").HasAttribute("disabled"));
    }

    [TestMethod]
    public async Task BatchDeadlineKeepsCompletedWeeksAndEarlierNotificationsVisible()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>((DifficultyLevelEnum difficulty) =>
        {
            var game = Start(difficulty, goal: 9_000);
            SetFinalWeek(game);
            game.MYear = 1881;
            game.SteamYear = 1881;
            game.warModeList.Add(new GameInfo.WarMode { StartYear = 1881, EndYear = 1885, kamotsuIndex = 110 });
            return game;
        });
        var screen = ui.Render<App>();
        StartCoastal(screen);
        screen.Find(".time-actions button:first-child").Click();
        screen.Find("#week-limit").Change("50");
        await screen.Find("[aria-labelledby=week-settings-title] button.primary").ClickAsync(new());

        StringAssert.Contains(screen.Markup, "48週完了。ゲームの終了条件に達しました。");
        StringAssert.Contains(screen.Markup, "1882年1月・第1週");
        StringAssert.Contains(screen.Find("[role=alert]").TextContent, "1881年末までに目標を達成できなかった");
        var notifications = screen.FindAll(".events li");
        Assert.AreEqual(2, notifications.Count);
        StringAssert.Contains(notifications[0].TextContent, "蒸気機関車");
        StringAssert.Contains(notifications[1].TextContent, "戦時体制");
        Assert.IsTrue(screen.Find(".advance").HasAttribute("disabled"));

        screen.Find("[data-panel-trigger=game-overview]").Click();
        var dates = screen.FindAll(".weekly-trends tbody th").Select(date => date.TextContent).ToArray();
        Assert.AreEqual(48, dates.Length);
        Assert.AreEqual("1880年12月・第4週", dates[0]);
        Assert.AreEqual("1881年12月・第3週", dates[^1]);
    }

    [TestMethod]
    public void HeadingAddsTheUnmetSpeedGoalSectionCount()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        GameInfo? started = null;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>((DifficultyLevelEnum difficulty) =>
        {
            started = Start(difficulty, goal: 9_000);
            started.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 50);
            var first = new Station { Name = "北" };
            var last = new Station { Name = "南" };
            started.lines.Add(new Line { Name = "未敷設の幹線", Start = first, End = last, Distance = 9, grade = LineGrade.MostImportant });
            return started;
        });
        var screen = ui.Render<App>();
        StartCoastal(screen);
        StringAssert.Contains(screen.Find(".dashboard-heading p").TextContent, "最重要幹線の評価速度 50 km/h（未達1区間）");

        started!.SelectedMode.ClearGoals();
        screen.Find(".advance").Click();
        Assert.IsFalse(screen.Find(".dashboard-heading p").TextContent.Contains("未達", StringComparison.Ordinal));
    }

    internal static GameInfo Start(DifficultyLevelEnum difficulty, long goal)
    {
        var game = new GameInfo(new Random(1)) { Difficulty = difficulty };
        game.InitializeScenarioSettings(new ScenarioSettings
        {
            Version = 3, BasicYear = 1880, SteamYear = 1970, FarePerKm = 10, Rpm = 100,
            LineMakeCost = 100, TechCost = 100, Season = SeasonEnum.Constantly
        });
        game.InitializeScenarioNetwork(new ScenarioNetwork(
            [new("試験駅", 1, StationSize.Capital, 100, 100, 10_000, 1)], [], [], []));
        game.InitializeScenarioModes([new Mode
        {
            Name = "期限確認", Money = 1_000, Year = 1880, MYear = 1880, goalMoney = goal,
            DefautltCompositions = [], LineSettings = [], KeitoDefaultSettings = []
        }]);
        game.StartMode(game.Modes.Single());
        return game;
    }

    private static void SetFinalWeek(GameInfo game)
    {
        game.Year = game.MYear;
        game.Month = 12;
        game.Week = 4;
    }
}
