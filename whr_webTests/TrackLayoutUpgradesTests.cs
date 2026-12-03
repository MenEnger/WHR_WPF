using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class TrackLayoutUpgradesTests
{
    [TestMethod]
    public void ThreeTrackLinePreservesOperationWhenExpandingAndReleasesStockWhenReducing()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var line = CreateLine();
        var train = new DefautltComposition { Name = "試験編成" };
        var connectingTrain = new DefautltComposition { Name = "系統編成" };
        var through = new KeitoDiagram
        {
            Name = "試験系統", start = new Station { Name = "始点" }, end = new Station { Name = "終点" },
            route = [line], useComposition = connectingTrain, useCompositionNum = 1, runningPerDay = 1
        };
        line.belongingKeitoDiagrams.Add(through);
        line.useComposition = train;
        line.useCompositionNum = 1;
        line.runningPerDay = 2;
        var panel = ui.Render<TrackLayoutUpgrades>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));

        long cost = line.CalcAddLaneCost(game);
        Click("増線する");
        StringAssert.Contains(panel.Markup, "3線 → 5線");
        Click("線路工事を確定");
        Assert.AreEqual((5, TaihisenEnum.None, DiagramType.Parallel, 2, 100_000 - cost),
            (line.LaneNum, line.taihisen, line.diagram, line.runningPerDay, game.Money));
        Assert.AreSame(train, line.useComposition);
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "待避線を変更"));

        game.Money = -1;
        panel.Render();
        Click("減線する");
        StringAssert.Contains(panel.Markup, "5線 → 3線");
        StringAssert.Contains(panel.Find("[aria-label='解除される運行']").TextContent, "試験編成");
        through.runningPerDay = 2;
        Click("線路工事を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "設備または運行が変わりました");
        Assert.AreEqual((5, 2, 2, 0, 0), (line.LaneNum, line.runningPerDay, through.runningPerDay, train.HeldUnits, connectingTrain.HeldUnits));
        Click("減線する");
        Click("線路工事を確定");
        Assert.AreEqual((3, 0, -1L, 1), (line.LaneNum, line.runningPerDay, game.Money, train.HeldUnits));
        Assert.AreEqual((0, 1), (through.runningPerDay, connectingTrain.HeldUnits));
        Click("減線する");
        StringAssert.Contains(panel.Markup, "3線 → 単線");
        Click("線路工事を確定");
        Assert.AreEqual(1, line.LaneNum);
        Assert.AreEqual(1, line.GetLaneCountAfterReduction());
        Assert.IsTrue(line.IsExist);
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "減線する"));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }

    [TestMethod]
    public void PassingLoopEditorUsesTheCurrentSelectionAndRechecksItsEstimate()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var line = CreateLine();
        var panel = ui.Render<TrackLayoutUpgrades>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));

        Click("待避線を変更");
        Assert.IsNotNull(panel.Find("#layout-passing option[value=Every20km]").GetAttribute("selected"));
        Click("見積もりを確認");
        Assert.IsTrue(line.CalcTaihisenChangeCost(line.taihisen, game) > 0);
        line.taihisen = TaihisenEnum.Every50km;
        Click("線路工事を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "工事内容をもう一度確認");
        Assert.AreEqual(100_000L, game.Money);

        Click("待避線を変更");
        panel.Find("#layout-passing").Change(nameof(TaihisenEnum.Every10km));
        long cost = line.CalcTaihisenChangeCost(TaihisenEnum.Every10km, game);
        Click("見積もりを確認");
        Click("線路工事を確定");
        Assert.AreEqual((TaihisenEnum.Every10km, 100_000 - cost, -cost), (line.taihisen, game.Money, line.totalBalance));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }

    private static Line CreateLine() => new()
    {
        Name = "試験線", IsExist = true, Distance = 9, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow,
        IsElectrified = false, bestSpeed = 60, LaneNum = 3, taihisen = TaihisenEnum.Every20km,
        diagram = DiagramType.LimittedExpressPrior, grade = LineGrade.Main
    };
}
