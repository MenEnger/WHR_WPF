using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class CapacityUpgradeTests
{
    [TestMethod]
    public void OnlyTheQuotedSectionIsBuiltEvenWhenTheThroughLimitStaysTheSame()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var first = CreateLine("試験線1");
        var second = CreateLine("試験線2");
        var through = new KeitoDiagram { Name = "試験系統", start = first.Start, end = second.End, route = [first, second] };
        foreach (var line in through.route) line.belongingKeitoDiagrams.Add(through);
        var panel = ui.Render<CapacityUpgrade>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Through, through));

        Click("輸送力を向上する");
        var quoted = through.PreviewCapacityUpgrade(game);
        Assert.AreSame(first, quoted.Line);
        Assert.AreEqual(quoted.Before, quoted.After);
        StringAssert.Contains(panel.Markup, "試験線1");
        StringAssert.Contains(panel.Markup, $"{quoted.Before} → {quoted.After} 本/日");
        StringAssert.Contains(panel.Markup, "系統全体の本数は増えません");
        through.route.Reverse();
        Click("輸送力向上を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "見積もりをやり直してください");
        Assert.AreEqual((2, 2, 100_000L), (first.LaneNum, second.LaneNum, game.Money));

        Click("輸送力を向上する");
        game.Money = quoted.Work.Cost - 1;
        Click("輸送力向上を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "資金が不足");
        Assert.AreEqual((2, 2, quoted.Work.Cost - 1), (first.LaneNum, second.LaneNum, game.Money));

        game.Money = quoted.Work.Cost;
        Click("輸送力を向上する");
        StringAssert.Contains(panel.Markup, "試験線2");
        Click("輸送力向上を確定");
        Assert.AreEqual((2, 4, 0L, -quoted.Work.Cost), (first.LaneNum, second.LaneNum, game.Money, second.totalBalance));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }

    [TestMethod]
    public void DirectUpgradeUsesPassingLoopsWhenTheyIncreaseCapacity()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var line = CreateLine("試験線");
        line.LaneNum = 1;
        line.taihisen = TaihisenEnum.None;
        var panel = ui.Render<CapacityUpgrade>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, line));

        panel.Find("button").Click();
        StringAssert.Contains(panel.Markup, "待避線を 5 kmごと に変更");
        panel.Find("button.primary").Click();
        Assert.AreEqual((1, TaihisenEnum.Every5km), (line.LaneNum, line.taihisen));
    }

    private static Line CreateLine(string name) => new()
    {
        Name = name, Start = new Station { Name = "始点" }, End = new Station { Name = "終点" },
        Distance = 9, IsExist = true, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow,
        bestSpeed = 60, LaneNum = 2, taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
    };
}
