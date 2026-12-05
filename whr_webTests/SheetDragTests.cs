using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

// スマホの下部シートをドラッグで開閉したとき、JSから受け取る吸着先の段階を検証する。
[TestClass]
public sealed class SheetDragTests
{
    private static IRenderedComponent<NetworkPanel> RenderPanel(BunitContext ui)
    {
        var station = new Station { Name = "港町" };
        return ui.Render<NetworkPanel>(parameters => parameters
            .Add(view => view.Game, new GameInfo())
            .Add(view => view.Stations, new[] { station })
            .Add(view => view.Lines, Array.Empty<Line>()));
    }

    [TestMethod]
    public void AttachesTheDragHandlerOnceAfterTheFirstRender()
    {
        using var ui = new BunitContext();
        var attach = ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true);
        attach.SetVoidResult();
        var panel = RenderPanel(ui);
        panel.Render();
        Assert.AreEqual(1, attach.Invocations.Count);
    }

    [TestMethod]
    public void MovesToTheDroppedStateAndIgnoresUnknownStates()
    {
        using var ui = new BunitContext();
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var panel = RenderPanel(ui);
        var aside = () => panel.Find("aside.network-panel");
        Assert.AreEqual("Peek", aside().GetAttribute("data-sheet"));

        panel.InvokeAsync(() => panel.Instance.SetSheet("Full"));
        Assert.AreEqual("Full", aside().GetAttribute("data-sheet"));
        Assert.AreEqual("true", panel.Find(".sheet-handle").GetAttribute("aria-expanded"));

        // 段階以外の値や数値の文字列では変えない。
        panel.InvokeAsync(() => panel.Instance.SetSheet("Hidden"));
        panel.InvokeAsync(() => panel.Instance.SetSheet("7"));
        panel.InvokeAsync(() => panel.Instance.SetSheet("1"));
        panel.InvokeAsync(() => panel.Instance.SetSheet("Peek, Half"));
        panel.InvokeAsync(() => panel.Instance.SetSheet("half"));
        Assert.AreEqual("Full", aside().GetAttribute("data-sheet"));

        panel.InvokeAsync(() => panel.Instance.SetSheet("Peek"));
        Assert.AreEqual("Peek", aside().GetAttribute("data-sheet"));
        Assert.AreEqual("false", panel.Find(".sheet-handle").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void TappingTheHandleStillCyclesTheStates()
    {
        using var ui = new BunitContext();
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var panel = RenderPanel(ui);
        panel.Find(".sheet-handle").Click();
        Assert.AreEqual("Half", panel.Find("aside.network-panel").GetAttribute("data-sheet"));
        panel.Find(".sheet-handle").Click();
        Assert.AreEqual("Full", panel.Find("aside.network-panel").GetAttribute("data-sheet"));
        panel.Find(".sheet-handle").Click();
        Assert.AreEqual("Peek", panel.Find("aside.network-panel").GetAttribute("data-sheet"));
    }
}
