using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class CompositionCreationTests
{
    [TestMethod]
    public void SameNamedCarsHaveSeparateCountsAndLargePricesStayVisible()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { Money = 200 };
        var first = NewCar(140_000_000);
        var second = NewCar(130_000_000);
        game.vehicles.AddRange([first, second]);
        var panel = ui.Render<CompositionManagement>(parameters => parameters.Add(view => view.Game, game));
        panel.Find("#composition-name").Input("試験編成");
        panel.Find("#composition-vehicle-0").Input("16");
        panel.Find("#composition-vehicle-1").Input("1");
        string quote = panel.Find(".vehicle-costs div:last-child dd").TextContent;
        Assert.AreEqual("2,370,000億円", quote);

        panel.Find("button.primary").Click();

        var saved = (Composition)game.compositions.Single();
        Assert.AreEqual(16, saved.Vehicles[first]);
        Assert.AreEqual(1, saved.Vehicles[second]);
        Assert.AreEqual(17, saved.CarCount);
        Assert.AreEqual(0, saved.HeldUnits);
        Assert.AreEqual(200L, game.Money);
        Assert.AreEqual(quote, panel.Find(".developed-vehicles li span:last-child").TextContent);
    }

    private static Car NewCar(int price) => new()
    {
        Name = "同名車両", bestSpeed = 80, power = PowerEnum.Steam, gauge = CarGaugeEnum.Narrow,
        type = RailTypeEnum.Iron, seat = SeatEnum.None, money = price
    };
}
