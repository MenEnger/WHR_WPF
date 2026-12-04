using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class SemiautomaticServicePlanTests
{
    [TestMethod]
    public void DraftsKeepTheirTargetAndARejectedQuoteCanBeRevised()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var game = new GameInfo { Money = 1_000, Year = 1880, SteamYear = 1970 };
        var line = new Line
        {
            Name = "同名", Start = new Station { Name = "始点", Population = 200 },
            End = new Station { Name = "終点", Population = 300 }, Distance = 9, IsExist = true,
            Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, bestSpeed = 60, LaneNum = 2,
            taihisen = TaihisenEnum.Every20km, grade = LineGrade.Main
        };
        var through = new KeitoDiagram { Name = "同名", start = line.Start, end = line.End, route = [line] };
        var train = new DefautltComposition
        {
            Name = "試験編成", BestSpeed = 60, CarCount = 8, Price = 100, Power = PowerEnum.Steam,
            Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
        };
        game.lines.Add(line);
        game.diagrams.Add(through);
        line.belongingKeitoDiagrams.Add(through);
        game.compositions.Add(train);
        train.Purchase(game, 1);
        through.ApplyServiceSetting(through.PreviewServiceSetting(train, 1, game), game);

        int applied = 0;
        var panel = ui.Render<SemiautomaticServicePlan>(parameters => parameters
            .Add(view => view.Game, game).Add(view => view.Applied, () => applied++));

        Click("運休を下書き");
        panel.Find("#plan-target").Change("1");
        line.passengersLastWeek = 30;
        Assert.IsNull(game.RecommendServiceFrequency(line, train, []));
        int? recommendation = game.RecommendServiceFrequency(line, train, [ServicePlanChange.Suspend(through)]);
        Assert.IsNotNull(recommendation);
        Click("本数を提案");
        Assert.AreEqual(recommendation.Value.ToString(), panel.Find("#plan-frequency").GetAttribute("value"));
        Click("一括見積もりを確認");
        Assert.IsFalse(panel.FindAll("[aria-label='切り替える運行']").Any());
        Click("下書きに戻る");
        panel.Find("#plan-frequency").Input("3");
        Click("変更を下書き");
        panel.Find("#plan-frequency").Input("0");
        Click("変更を下書き");
        StringAssert.Contains(panel.Find("[role=alert]").TextContent, "1以上の整数");
        Click("一括見積もりを確認");
        StringAssert.Contains(panel.Find("[aria-label='運休になる運行']").TextContent, "系統・同名");
        StringAssert.Contains(panel.Find("[aria-label='切り替える運行']").TextContent, "0 → 3");
        Assert.AreEqual((1, 0, 900L), (through.runningPerDay, line.runningPerDay, game.Money));

        train.Release(1);
        Click("ダイヤを一括設定");
        Assert.IsTrue(panel.FindAll("button").Single(button => button.TextContent == "ダイヤを一括設定").HasAttribute("disabled"));
        Assert.AreEqual((1, 0, 900L, 0), (through.runningPerDay, line.runningPerDay, game.Money, applied));
        Click("下書きに戻る");
        Assert.AreEqual("3", panel.Find("#plan-frequency").GetAttribute("value"));
        Click("変更を取り消す");
        Click("一括見積もりを確認");
        Assert.IsFalse(panel.FindAll("[aria-label='切り替える運行']").Any());
        Click("ダイヤを一括設定");
        Assert.AreEqual((0, 0, 900L, 2, 1), (through.runningPerDay, line.runningPerDay, game.Money, train.HeldUnits, applied));

        void Click(string caption) => panel.FindAll("button").Single(button => button.TextContent == caption).Click();
    }
}
