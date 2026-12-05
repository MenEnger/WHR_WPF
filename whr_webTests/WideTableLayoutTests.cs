using Bunit;
using Microsoft.Extensions.DependencyInjection;
using whr_wpf.Model;

namespace whr_web.Tests;

// 列の多い路線別収支を開いている間だけ、PCで右列を広げる目印（wide-table）を付ける。幅の切替自体はCSSが行う。
[TestClass]
public sealed class WideTableLayoutTests
{
    [TestMethod]
    public void LineFinancialsWidenTheSideOnlyWhileOpen()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>(
            (DifficultyLevelEnum difficulty) => DeadlineTests.Start(difficulty, goal: 9_000));
        var screen = ui.Render<App>();
        DeadlineTests.StartCoastal(screen);
        var main = () => screen.Find("#main");
        Assert.IsFalse(main().ClassList.Contains("wide-table"));

        // 表のない画面では広げない。
        screen.Find("[data-panel-trigger=game-overview]").Click();
        Assert.IsFalse(main().ClassList.Contains("wide-table"));

        screen.Find("[data-panel-trigger=line-financial-overview]").Click();
        Assert.IsTrue(main().ClassList.Contains("wide-table"));

        // 閉じたら地図の幅を戻す（閉じても表の状態は保持される）。
        screen.Find("[data-panel-trigger=line-financial-overview]").Click();
        Assert.IsFalse(main().ClassList.Contains("wide-table"));
    }
}
