using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class TrackStandardUpgradesTests
{
    [TestMethod]
    [DataRow("電化する", false, true, RailGaugeEnum.Narrow, RailGaugeEnum.Narrow, 1)]
    [DataRow("非電化にする", true, false, RailGaugeEnum.Narrow, RailGaugeEnum.Narrow, 1)]
    [DataRow("標準軌にする", false, false, RailGaugeEnum.Narrow, RailGaugeEnum.Regular, 1)]
    [DataRow("狭軌にする", false, false, RailGaugeEnum.Regular, RailGaugeEnum.Narrow, 1)]
    [DataRow("非電化にする", true, false, RailGaugeEnum.Narrow, RailGaugeEnum.Narrow, 0)]
    public void ConfirmingTrackChangesReleasesDirectAndThroughStock(string action, bool electrifiedBefore, bool electrifiedAfter,
        RailGaugeEnum gaugeBefore, RailGaugeEnum gaugeAfter, int trips)
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, Year = 1880, BasicYear = 1880, SteamYear = 1970, LineMakeCost = 100 };
        var route = new Line
        {
            Name = "試験線", Start = new Station { Name = "始点" }, End = new Station { Name = "終点" },
            Distance = 9, IsExist = true, Type = RailTypeEnum.Iron, IsElectrified = electrifiedBefore, gauge = gaugeBefore,
            bestSpeed = 60, LaneNum = 2, taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
        };
        var through = new KeitoDiagram { Name = "試験系統", start = route.Start, end = route.End, route = [route] };
        game.lines.Add(route);
        game.diagrams.Add(through);
        route.belongingKeitoDiagrams.Add(through);
        var train = new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = gaugeBefore == RailGaugeEnum.Narrow ? CarGaugeEnum.Narrow : CarGaugeEnum.Regular
        };
        train.Purchase(game, 2);
        route.ApplyServiceSetting(route.PreviewServiceSetting(train, trips, game), game);
        through.ApplyServiceSetting(through.PreviewServiceSetting(train, trips, game), game);
        int unitsBefore = train.HeldUnits;
        int released = route.useCompositionNum + through.useCompositionNum;
        long cost = action switch
        {
            "電化する" => route.CalcElectrifyCost(game), "標準軌にする" => route.CalcExpanseGaugeCost(game),
            "狭軌にする" => route.CalcNarrowGaugeCost(game), _ => 0
        };
        if (action == "狭軌にする") Assert.IsTrue(cost > 0);
        game.Money = action == "非電化にする" ? -1 : cost;
        long moneyBefore = game.Money;
        var panel = ui.Render<TrackStandardUpgrades>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, route));

        string listedCost = panel.FindAll(".work-choice").Single(choice => choice.QuerySelector("button")!.TextContent == action)
            .QuerySelector("span")!.TextContent;
        Click(action);
        Assert.AreEqual(panel.FindAll(".work-quote dd")[^1].TextContent, listedCost);
        var affected = panel.Find("[aria-label='解除される運行']");
        StringAssert.Contains(affected.TextContent, "直接・試験線");
        StringAssert.Contains(affected.TextContent, "系統・試験系統");
        Click("取り消す");
        Assert.AreEqual((trips, trips, moneyBefore, unitsBefore), (route.runningPerDay, through.runningPerDay, game.Money, train.HeldUnits));
        Assert.AreEqual(gaugeBefore, route.gauge);

        Click(action);
        through.runningPerDay = 2;
        Click("設備変更を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "設備または運行が変わりました");
        Assert.AreEqual((trips, 2, moneyBefore, unitsBefore), (route.runningPerDay, through.runningPerDay, game.Money, train.HeldUnits));
        through.runningPerDay = trips;
        Click(action);
        Click("設備変更を確定");
        Assert.AreEqual((electrifiedAfter, gaugeAfter, 0, 0), (route.IsElectrified!.Value, route.gauge, route.runningPerDay, through.runningPerDay));
        Assert.IsNull(route.useComposition);
        Assert.IsNull(through.useComposition);
        Assert.AreEqual((moneyBefore - cost, -cost, unitsBefore + released), (game.Money, route.totalBalance, train.HeldUnits));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }
}
