using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class ThroughServicesTests
{
    [TestMethod]
    public void ChangingToSameNamedThroughServiceDiscardsThePendingPurchase()
    {
        using var ui = new BunitContext();
        var start = new Station { Name = "始点" };
        var end = new Station { Name = "終点" };
        var game = new GameInfo { Money = 1_000, Year = 1880, SteamYear = 1970 };
        var firstLine = BuildLine("試験線1");
        var secondLine = BuildLine("試験線2");
        var first = AddThrough(firstLine);
        var second = AddThrough(secondLine);
        game.compositions.Add(new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        });
        var panel = ui.Render<ThroughServices>(parameters => parameters.Add(view => view.Game, game));
        StringAssert.Contains(panel.Markup, "電化状態未設定の区間あり");

        Review();
        Assert.IsTrue(panel.FindAll("button").Any(button => button.TextContent == "購入して適用"));
        panel.Find("#through-selection").Change("1");
        Assert.AreSame(second, game.lastSeenKeito);
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "購入して適用"));
        Assert.AreEqual("0", panel.Find("#through-trips").GetAttribute("value"));

        panel.Find("#through-selection").Change("0");
        secondLine.IsExist = false;
        panel.Find("#through-selection").Change("1");
        Assert.AreSame(second, game.lastSeenKeito);
        Assert.IsFalse(panel.FindAll("#through-trips").Any());
        StringAssert.Contains(panel.Markup, "運行を設定できません");
        secondLine.IsExist = true;
        panel.Find("#through-selection").Change("0");
        Assert.AreSame(first, game.lastSeenKeito);
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "購入して適用"));

        panel.Find("#through-selection").Change("1");
        Review();
        Click("購入して適用");
        Assert.AreEqual((0, 1, 900L), (first.runningPerDay, second.runningPerDay, game.Money));
        Assert.AreSame(game.compositions.Single(), second.useComposition);

        void Review()
        {
            panel.Find("#through-composition").Change("0");
            panel.Find("#through-trips").Input("1");
            Click("ダイヤを設定");
        }
        void Click(string caption) => panel.FindAll("button").Single(button => button.TextContent == caption).Click();
        Line BuildLine(string name)
        {
            var line = new Line
            {
                Name = name, Start = start, End = end, Distance = 9, IsExist = true, Type = RailTypeEnum.Iron,
                gauge = RailGaugeEnum.Narrow, bestSpeed = 60, LaneNum = 2, grade = LineGrade.Main
            };
            game.lines.Add(line);
            return line;
        }
        KeitoDiagram AddThrough(Line line)
        {
            var through = new KeitoDiagram { Name = "同名系統", start = start, end = end, route = [line] };
            game.diagrams.Add(through);
            line.belongingKeitoDiagrams.Add(through);
            return through;
        }
    }
}
