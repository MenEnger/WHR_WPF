using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class GameOverviewTests
{
    [TestMethod]
    public void DisplaysCurrentTechnologyAndDoesNotUseTheExtensionAsAnOldGoalDeadline()
    {
        using var ui = new BunitContext();
        var game = new GameInfo { BasicYear = 1880 };
        game.InitializeScenarioModes([new Mode
        {
            Year = 1880, MYear = 1890, goalMoney = 6_000,
            DefautltCompositions = [], LineSettings = [], KeitoDefaultSettings = []
        }]);
        game.StartMode(game.Modes.Single());
        var panel = ui.Render<GameOverview>(parameters => parameters.Add(view => view.Game, game));
        StringAssert.Contains(panel.Markup, "難易度</dt><dd>なし");
        StringAssert.Contains(panel.Markup, "1890年末までに");
        StringAssert.Contains(panel.Markup, "開発済み技術はありません");

        game.Difficulty = DifficultyLevelEnum.Hard;
        game.genkaiJoki = 90;
        game.genkaiDenki = 120;
        game.genkaiKidosha = 140;
        game.genkaiLinear = 0;
        game.isDevelopedBlockingSignal = true;
        game.isDevelopedAutoGate = true;
        game.isDevelopedMachineTilt = true;
        panel.Render();
        StringAssert.Contains(panel.Markup, "むずかしい");
        CollectionAssert.AreEqual(new[] { "蒸気機関90 km/h", "電気モーター120 km/h", "ディーゼル機関140 km/h", "リニアモーター0 km/h" },
            panel.FindAll(".overview-columns dl div").Select(item => item.TextContent.Trim()).ToArray());
        CollectionAssert.AreEqual(new[] { "機械式車体傾斜装置", "閉塞信号", "自動改札機" },
            panel.FindAll("[aria-label='開発済み技術'] li").Select(item => item.TextContent).ToArray());
        StringAssert.Contains(panel.Markup, $"経済動向指数</dt><dd>{game.CalcEconomicIndex()}");

        game.MYear = 2300;
        panel.Render(parameters => parameters.Add(view => view.FreeMode, true));
        StringAssert.Contains(panel.Markup, "目標なし（フリーモード）");
        Assert.IsFalse(panel.Markup.Contains("2300年末"));
        Assert.IsFalse(panel.Markup.Contains("1890年末"));
    }
}
