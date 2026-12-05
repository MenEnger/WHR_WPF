using Bunit;
using Microsoft.Extensions.DependencyInjection;
using whr_wpf.Model;

namespace whr_web.Tests;

// タイトル画面の既定シナリオが列島幹線であることを、起動時とタイトルへ戻った後で検証する。
[TestClass]
public sealed class TitleDefaultTests
{
    [TestMethod]
    public void SelectsJapanAtStartupWithoutMovingFocusAndAgainAfterReturningToTitle()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        ui.Services.AddSingleton<Func<DifficultyLevelEnum, GameInfo>>(_ => new GameInfo());
        var screen = ui.Render<App>();

        screen.WaitForAssertion(() => Assert.AreEqual("列島幹線", screen.Find("#start-heading").TextContent), TimeSpan.FromSeconds(10));
        Assert.AreEqual("true", screen.FindAll(".scenario-choices button").Single(button => button.TextContent == "列島幹線").GetAttribute("aria-pressed"));
        // 利用者の操作ではない既定の選択では、見出しへフォーカスを移さない。
        Assert.IsFalse(ui.JSInterop.Invocations.Any(call => call.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase)));

        screen.Find(".start-actions button").Click();
        screen.WaitForAssertion(() => Assert.IsTrue(screen.FindAll(".dispatch-strip").Count == 1), TimeSpan.FromSeconds(10));
        screen.FindAll(".system-actions button").Single(button => button.TextContent == "タイトルへ").Click();
        screen.Find("[aria-label=終了確認] button.primary").Click();

        screen.WaitForAssertion(() => Assert.AreEqual("列島幹線", screen.Find("#start-heading").TextContent), TimeSpan.FromSeconds(10));
    }
}
