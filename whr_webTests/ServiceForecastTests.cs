using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class ServiceForecastTests
{
    [TestMethod]
    public void DraftForecastUpdatesWithoutPurchasingAndShowsAnIncompatibleTrainImmediately()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 100, Year = 1880, SteamYear = 1970 };
        var route = new Line
        {
            Name = "試験線", Start = new Station { Name = "A" }, End = new Station { Name = "B" },
            Distance = 9, IsExist = true, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = false,
            bestSpeed = 60, LaneNum = 2, taihisen = TaihisenEnum.Every20km, passengersLastWeek = 10
        };
        var steam = new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 4, Price = 80, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        };
        var electric = new DefautltComposition
        {
            Name = "電動編成", BestSpeed = 60, CarCount = 6, Price = 120, Power = PowerEnum.Electricity,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        };
        game.compositions.AddRange([steam, electric]);
        var panel = ui.Render<ServiceEditor>(parameters => parameters.Add(view => view.Game, game).Add(view => view.Route, route));

        panel.Find("#direct-composition").Change("0");
        panel.Find("#direct-trips").Input("1");
        var forecast = panel.Find("[aria-label='運行の予測']");
        StringAssert.Contains(forecast.TextContent, "4 両");
        StringAssert.Contains(forecast.TextContent, "800万円");
        StringAssert.Contains(forecast.TextContent, "特急優先ダイヤ");
        StringAssert.Contains(forecast.TextContent, "1 編成");
        StringAssert.Contains(forecast.TextContent, "10 分");
        panel.Find("#direct-trips").Input("");
        Assert.IsFalse(panel.Find("[aria-label='運行の予測']").TextContent.Contains("投入編成"));

        panel.Find("#direct-composition").Change("1");
        StringAssert.Contains(panel.Find("[aria-label='運行の予測']").TextContent, "路線の電化が必要");
        panel.Find("#direct-trips").Input("1");
        Assert.AreEqual((100L, 0, 0, 0), (game.Money, route.runningPerDay, steam.HeldUnits, electric.HeldUnits));
        Assert.IsNull(route.useComposition);
    }
}
