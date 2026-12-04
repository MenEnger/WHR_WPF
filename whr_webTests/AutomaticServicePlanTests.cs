using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class AutomaticServicePlanTests
{
    [TestMethod]
    public void UnaffordableAndStaleQuotesCannotApplyButARevisedQuoteCan()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var (game, line, train) = CreateGame();
        game.Money = 99;
        var panel = ui.Render<AutomaticServicePlan>(parameters => parameters.Add(view => view.Game, game));
        var apply = () => panel.Find("button.primary");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "資金が不足");
        Assert.IsTrue(apply().HasAttribute("disabled"));
        Assert.AreEqual((99L, 0, 0), (game.Money, line.runningPerDay, train.HeldUnits));

        game.Money = 200;
        panel.Render();
        train.Price = 120;
        apply().Click();
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "見積もりをやり直して");
        Assert.IsTrue(apply().HasAttribute("disabled"));
        Assert.AreEqual((200L, 0, 0), (game.Money, line.runningPerDay, train.HeldUnits));

        panel.FindAll("button").Single(button => button.TextContent == "見積もりをやり直す").Click();
        StringAssert.Contains(panel.Find(".vehicle-costs").TextContent, "1,200万円");
        apply().Click();
        Assert.AreSame(train, line.useComposition);
        Assert.AreEqual((80L, 1, 0), (game.Money, line.useCompositionNum, train.HeldUnits));
        Assert.IsTrue(apply().HasAttribute("disabled"));
    }

    [TestMethod]
    public void ZeroCostWithAnAssignmentIsAllowedEvenWithNegativeFunds()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var (game, line, train) = CreateGame();
        game.Money = 100;
        train.Purchase(game, 1);
        game.Money = -1;
        var panel = ui.Render<AutomaticServicePlan>(parameters => parameters.Add(view => view.Game, game));
        Assert.IsFalse(panel.Find("button.primary").HasAttribute("disabled"));
        panel.Find("button.primary").Click();
        Assert.AreEqual((-1L, 1, 0), (game.Money, line.useCompositionNum, train.HeldUnits));
    }

    [TestMethod]
    public void FailingToRefreshDiscardsThePreviousQuote()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var (game, line, _) = CreateGame();
        game.Money = 200;
        var panel = ui.Render<AutomaticServicePlan>(parameters => parameters.Add(view => view.Game, game));
        Assert.IsFalse(panel.Find("button.primary").HasAttribute("disabled"));

        game.compositions.Clear();
        panel.FindAll("button").Single(button => button.TextContent == "見積もりをやり直す").Click();
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "運行できる編成がありません");
        Assert.IsFalse(panel.FindAll("[aria-label='切り替える運行']").Any());
        Assert.IsTrue(panel.Find("button.primary").HasAttribute("disabled"));
        Assert.AreEqual((200L, 0), (game.Money, line.runningPerDay));
    }

    private static (GameInfo Game, Line Line, DefautltComposition Train) CreateGame()
    {
        var game = new GameInfo { Year = 1880, BasicYear = 1880, SteamYear = 1970, Rpm = 100 };
        var line = new Line
        {
            Name = "試験線", Start = new Station { Name = "始点", Population = 100 },
            End = new Station { Name = "終点", Population = 150 }, Distance = 9, IsExist = true,
            Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, bestSpeed = 60, LaneNum = 2,
            taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
        };
        var train = new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        };
        game.lines.Add(line);
        game.compositions.Add(train);
        return (game, line, train);
    }
}
