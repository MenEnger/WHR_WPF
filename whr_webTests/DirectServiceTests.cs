using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class DirectServiceTests
{
    [TestMethod]
    public void SwitchingBuysOnlyAfterConfirmationAndZeroTripsReleasesTheAssignedStock()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 1_000, Year = 1880, SteamYear = 1970 };
        var route = new Line
        {
            Name = "試験線", Start = new Station { Name = "始点" }, End = new Station { Name = "終点" },
            Distance = 9, IsExist = true, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow,
            bestSpeed = 60, LaneNum = 2, taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
        };
        game.lines.Add(route);
        var previous = Train(100);
        var replacement = Train(120);
        var throughStock = Train(100);
        var through = new KeitoDiagram { Name = "試験系統", start = route.Start, end = route.End, route = [route] };
        game.diagrams.Add(through);
        route.belongingKeitoDiagrams.Add(through);
        game.compositions.AddRange([previous, replacement, throughStock]);
        throughStock.Purchase(game, 1);
        through.ApplyServiceSetting(through.PreviewServiceSetting(throughStock, 1, game), game);
        game.Money = 1_000;
        previous.Purchase(game, 1);
        route.ApplyServiceSetting(route.PreviewServiceSetting(previous, 1, game), game);
        var panel = ui.Render<ServiceEditor>(parameters => parameters
            .Add(view => view.Game, game).Add(view => view.Route, route));

        panel.Find("#direct-composition").Change("1");
        Click("ダイヤを設定");
        Assert.AreSame(previous, route.useComposition);
        Assert.AreEqual(900L, game.Money);
        Click("取り消す");
        Assert.AreEqual(1, route.runningPerDay);

        Click("ダイヤを設定");
        panel.Find("#direct-trips").Input("");
        Assert.IsFalse(panel.FindAll("button").Any(button => button.TextContent == "購入して適用"));
        Click("ダイヤを設定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "整数で入力");
        Assert.AreSame(previous, route.useComposition);
        Assert.AreEqual(1, route.runningPerDay);

        panel.Find("#direct-trips").Input("1");
        Click("ダイヤを設定");
        game.Money = 119;
        Click("購入して適用");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "資金が不足");
        Assert.AreSame(previous, route.useComposition);
        Assert.AreEqual((119L, 1, 0, 0), (game.Money, route.runningPerDay, previous.HeldUnits, replacement.HeldUnits));

        game.Money = 900;
        Click("ダイヤを設定");
        Click("購入して適用");
        Assert.AreSame(replacement, route.useComposition);
        Assert.AreEqual((780L, 1, 1, 0), (game.Money, route.runningPerDay, previous.HeldUnits, replacement.HeldUnits));

        panel.Find("#direct-trips").Input("0");
        Click("ダイヤを設定");
        Assert.AreSame(replacement, route.useComposition);
        Assert.AreEqual((780L, 0, 1), (game.Money, route.runningPerDay, replacement.HeldUnits));
        Assert.AreSame(throughStock, through.useComposition);
        Assert.AreEqual((1, 1, 0), (through.runningPerDay, through.useCompositionNum, throughStock.HeldUnits));

        void Click(string caption) => panel.FindAll("button").Single(button => button.TextContent == caption).Click();
    }

    private static DefautltComposition Train(int price) => new()
    {
        Name = "同名編成", BestSpeed = 60, CarCount = 8, Price = price,
        Power = PowerEnum.Steam, Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
    };
}
