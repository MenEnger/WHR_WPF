using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

// スマホで倍率の丸ボタンから拡大・縮小の操作を開閉する。表示の切替はCSSが data-open を見て行う。
[TestClass]
public sealed class MapZoomToggleTests
{
    [TestMethod]
    public void TogglingOpensAndClosesTheZoomControlsWithoutRemovingThem()
    {
        using var ui = new BunitContext();
        var map = ui.Render<RailMap>(parameters => parameters
            .Add(view => view.Stations, new[] { new Station { Name = "港町" } })
            .Add(view => view.Lines, Array.Empty<Line>())
            .Add(view => view.BackgroundUrl, "map.png"));
        var controls = () => map.Find(".map-zoom-controls");
        var toggle = () => map.Find(".map-zoom-toggle");

        Assert.IsFalse(controls().HasAttribute("data-open"));
        Assert.AreEqual("false", toggle().GetAttribute("aria-expanded"));
        Assert.AreEqual("100%", map.Find(".map-zoom-level").TextContent);
        // 畳んでいても操作ボタンは残し、PCの表示やJSの倍率更新が同じ要素を使えるようにする。
        Assert.AreEqual(3, map.FindAll("[data-map-zoom]").Count);

        toggle().Click();
        Assert.IsTrue(controls().HasAttribute("data-open"));
        Assert.AreEqual("true", toggle().GetAttribute("aria-expanded"));
        Assert.AreEqual(3, map.FindAll("[data-map-zoom]").Count);

        toggle().Click();
        Assert.IsFalse(controls().HasAttribute("data-open"));
        Assert.AreEqual("false", toggle().GetAttribute("aria-expanded"));
    }
}
