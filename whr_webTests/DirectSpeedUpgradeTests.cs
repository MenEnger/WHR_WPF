using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class DirectSpeedUpgradeTests
{
    [TestMethod]
    public void ExpiredAndUnaffordableEstimatesPreserveOperationAndExactFundsAreEnough()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var stock = new DefautltComposition { Name = "試験編成" };
        var line = new Line
        {
            Name = "試験線", IsExist = true, LaneNum = 2, Distance = 10, bestSpeed = 190, Type = RailTypeEnum.Iron,
            gauge = RailGaugeEnum.Narrow, IsElectrified = false, diagram = DiagramType.Parallel,
            useComposition = stock, useCompositionNum = 2, runningPerDay = 4
        };
        var panel = ui.Render<DirectSpeedUpgrade>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));
        Click("速度を向上する");
        game.LineMakeCost = 200;
        Click("速度向上を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "工事条件が変わりました");
        Assert.AreEqual((190, 0, 100_000L, 0L), (line.bestSpeed, line.bestSpeedUpKaisu, game.Money, line.totalBalance));

        long cost = line.CalcSpeedUpCost(game);
        game.Money = cost - 1;
        Click("速度を向上する");
        Assert.IsTrue(panel.Find("button.primary").HasAttribute("disabled"));
        Click("取り消す");
        game.Money = cost;
        Click("速度を向上する");
        game.Money = cost - 1;
        Click("速度向上を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "資金が不足");
        Assert.AreEqual((190, 0, cost - 1, 0L), (line.bestSpeed, line.bestSpeedUpKaisu, game.Money, line.totalBalance));
        game.Money = cost;
        Click("速度を向上する");
        Click("速度向上を確定");
        Assert.AreEqual((200, 1, 0L, -cost), (line.bestSpeed, line.bestSpeedUpKaisu, game.Money, line.totalBalance));
        Assert.AreSame(stock, line.useComposition);
        Assert.AreEqual((DiagramType.Parallel, 2, 4), (line.diagram, line.useCompositionNum, line.runningPerDay));
        Click("速度を向上する");
        StringAssert.Contains(panel.Markup, "200 → 220 km/h");

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }
}
