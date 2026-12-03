using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class CompositionTradingTests
{
    [TestMethod]
    public void SameNamedTemplatesTradeAndDeleteOnlyTheSelectedComposition()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var game = new GameInfo { Money = 1_000 };
        var selected = new DefautltComposition { Name = "同名編成", Price = 19 };
        var other = new DefautltComposition { Name = "同名編成", Price = 99 };
        game.compositions.AddRange([other, selected]);
        var panel = ui.Render<CompositionManagement>(parameters => parameters.Add(view => view.Game, game));
        panel.FindAll(".composition-entry")[1].Click();
        panel.Find("#composition-trade-count").Input("2");

        ClickTrade("購入する");
        ClickTrade("取り消す");
        Assert.AreEqual(1_000L, game.Money);
        Assert.AreEqual(0, selected.HeldUnits);
        ClickTrade("購入する");
        selected.Price = 20;
        ClickTrade("取引を確定");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "取引条件が変わりました");
        Assert.AreEqual(1_000L, game.Money);
        Assert.AreEqual(0, selected.HeldUnits);
        selected.Price = 19;
        ClickTrade("購入する");
        ClickTrade("取引を確定");
        Assert.AreEqual(962L, game.Money);
        Assert.AreEqual(2, selected.HeldUnits);

        ClickTrade("売却する");
        StringAssert.Contains(panel.Find(".composition-trade").TextContent, "30万円を受け取ります");
        ClickTrade("取引を確定");
        Assert.AreEqual(965L, game.Money);
        Assert.AreEqual(0, selected.HeldUnits);
        ClickTrade("購入する");
        ClickTrade("取引を確定");

        ClickTrade("編成を削除");
        StringAssert.Contains(panel.Find(".composition-trade").TextContent, "余剰2編成を30万円で売却");
        ClickTrade("取引を確定");
        Assert.AreSame(other, game.compositions.Single());
        Assert.AreEqual(930L, game.Money);
        Assert.AreEqual(0, other.HeldUnits);

        void ClickTrade(string text) => panel.FindAll(".composition-trade button").Single(button => button.TextContent == text).Click();
    }
}
