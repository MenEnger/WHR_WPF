using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class ThroughSpeedUpgradeTests
{
    [TestMethod]
    public void SwitchingToAnotherThroughServiceWithTheSameSectionsDiscardsTheQuote()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100_000, LineMakeCost = 100, Year = 1880, BasicYear = 1880 };
        var first = Track("試験線1", 299);
        var second = Track("試験線2", 200);
        for (int index = 0; index < 2; index++)
        {
            game.diagrams.Add(new KeitoDiagram
            {
                Name = "同名系統", start = first.Start, end = second.End, route = [first, second, first]
            });
        }
        var panel = ui.Render<ThroughServices>(parameters => parameters.Add(view => view.Game, game));
        Click("系統の速度を向上する");
        var rows = panel.FindAll("[aria-label='工事する区間'] li");
        Assert.AreEqual(2, rows.Count);
        StringAssert.Contains(rows[0].TextContent, "299 → 300 km/h");
        StringAssert.Contains(rows[1].TextContent, "200 → 220 km/h");
        panel.Find("#through-selection").Change("1");
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "系統の速度向上を確定"));
        Assert.AreEqual((299, 200, 100_000L), (first.bestSpeed, second.bestSpeed, game.Money));

        Click("系統の速度を向上する");
        second.bestSpeedUpKaisu = 5;
        Click("系統の速度向上を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "見積もりをやり直してください");
        Assert.AreEqual((299, 200, 100_000L), (first.bestSpeed, second.bestSpeed, game.Money));
        second.bestSpeedUpKaisu = 0;
        Click("系統の速度を向上する");
        long cost = game.diagrams[1].PreviewSpeedUpgrade(game).Cost;
        Click("系統の速度向上を確定");
        Assert.AreEqual((300, 220, 100_000 - cost), (first.bestSpeed, second.bestSpeed, game.Money));

        void Click(string label) => panel.FindAll("button").Single(button => button.TextContent == label).Click();
    }

    private static Line Track(string name, int speed) => new()
    {
        Name = name, Start = new Station { Name = "始点" }, End = new Station { Name = "終点" },
        Distance = 9, IsExist = true, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow,
        bestSpeed = speed, LaneNum = 2, taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
    };
}
