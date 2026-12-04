using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class RouteRebuildTests
{
    [TestMethod]
    public void SuspensionWhileEditingDoesNotTurnARebuildIntoAResume()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var line = new Line { Name = "試験線", IsExist = true, LaneNum = 1, bestSpeed = 60, Distance = 9 };
        var panel = ui.Render<RouteWorks>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));
        panel.FindAll("button").Single(button => button.TextContent == "作り直す").Click();
        line.ReduceOrRemoveLane(game);
        panel.Render();
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "路線の状態が変わりました");
        Assert.IsTrue(panel.FindAll("button").Single(button => button.TextContent == "見積もりを確認").HasAttribute("disabled"));
        panel.FindAll("button").Single(button => button.TextContent == "取り消す").Click();
        Assert.IsTrue(panel.FindAll("button").Any(button => button.TextContent == "再建する"));
        Assert.AreEqual(100_000L, game.Money);
    }

    [TestMethod]
    public void RebuildChecksOldEquipmentAndPaysTheFullCostWithoutRemovingExistingServices()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880, SteamYear = 1970 };
        var line = new Line
        {
            Name = "試験線", Start = new Station { Name = "A" }, End = new Station { Name = "B" }, Distance = 9,
            IsExist = true, LaneNum = 1, bestSpeed = 60, bestSpeedUpKaisu = 2, Type = RailTypeEnum.Iron,
            gauge = RailGaugeEnum.Narrow, IsElectrified = false, diagram = DiagramType.LimittedExpressPrior
        };
        var through = new KeitoDiagram { Name = "試験系統", start = line.Start, end = line.End, route = [line] };
        var train = new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow
        };
        game.lines.Add(line);
        game.diagrams.Add(through);
        line.belongingKeitoDiagrams.Add(through);
        train.Purchase(game, 2);
        line.ApplyServiceSetting(line.PreviewServiceSetting(train, 1, game), game);
        through.ApplyServiceSetting(through.PreviewServiceSetting(train, 1, game), game);
        long moneyBefore = game.Money;
        var panel = ui.Render<RouteWorks>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));

        Click("作り直す");
        Assert.AreEqual("120", panel.Find("#route-speed").GetAttribute("value"));
        Click("見積もりを確認");
        StringAssert.Contains(panel.Markup, "速度向上の回数は0回");
        line.bestSpeedUpKaisu++;
        Click("工事を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "見積もりが変わりました");
        Assert.AreEqual((60, 3, moneyBefore), (line.bestSpeed, line.bestSpeedUpKaisu, game.Money));
        Click("見積もりを確認");
        long cost = line.CalcConstructCost(120, 2, RailTypeEnum.Iron, RailGaugeEnum.Narrow, true, TaihisenEnum.Every20km, game);
        Click("工事を確定");
        Assert.AreEqual((120, 0, 2, true, moneyBefore - cost, -cost),
            (line.bestSpeed, line.bestSpeedUpKaisu, line.LaneNum, line.IsElectrified!.Value, game.Money, line.totalBalance));
        Assert.AreSame(train, line.useComposition);
        Assert.AreSame(train, through.useComposition);
        Assert.AreEqual((1, 1, 1, 1, 0), (line.runningPerDay, through.runningPerDay, line.useCompositionNum, through.useCompositionNum, train.HeldUnits));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent.Trim() == label).Click();
    }
}
