using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class NetworkInformationTests
{
    [TestMethod]
    public void SearchFiltersTheListsAndKeepsSameNamedRoutesDistinct()
    {
        using var ui = new BunitContext();
        // 路線網パネルは描画後に下部シートのドラッグ操作を登録する。
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var first = new Station { Name = "North" };
        var last = new Station { Name = "South" };
        var other = new Station { Name = "港町" };
        var northern = new Line { Name = "本線", Start = first, End = other };
        var southern = new Line { Name = "本線", Start = last, End = other };
        Line? selected = null;
        var panel = ui.Render<NetworkPanel>(parameters => parameters
            .Add(view => view.Game, new GameInfo())
            .Add(view => view.Stations, new[] { first, last, other })
            .Add(view => view.Lines, new[] { northern, southern })
            .Add(view => view.SelectedStation, first)
            .Add(view => view.SelectLine, line => selected = line));
        var search = panel.Find("input[type=search]");
        search.Input(" south ");
        var result = panel.FindAll("[aria-label='駅一覧'] button");
        Assert.AreEqual(1, result.Count);
        StringAssert.Contains(result[0].TextContent, "South");
        StringAssert.Contains(panel.Find(".selected-info h3").TextContent, "North");
        panel.Render(parameters => parameters.Add(view => view.ShowRoutes, true));
        result = panel.FindAll("[aria-label='路線一覧'] button");
        Assert.AreEqual(1, result.Count);
        result[0].Click();
        Assert.AreSame(southern, selected);
        search.Input("本線");
        Assert.AreEqual(2, panel.FindAll("[aria-label='路線一覧'] button").Count);
        search.Input("該当なし");
        Assert.AreEqual(0, panel.FindAll("[aria-label='路線一覧'] button").Count);
        StringAssert.Contains(panel.Find(".network-no-results").TextContent, "該当する路線はありません");
    }

    [TestMethod]
    public void ThroughServiceReportsSectionStatusAndCountsCargoOnlyWhenEnabled()
    {
        using var ui = new BunitContext();
        // 路線網パネルは描画後に下部シートのドラッグ操作を登録する。
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var game = new GameInfo { Kamotu = KamotsuEnum.DecreaseFrom1970 };
        var active = new Line { Name = "営業区間", IsExist = true, LaneNum = 1, Distance = 9, kamotsuNumLastWeek = 3 };
        var suspended = new Line { Name = "休止区間", IsExist = true, LaneNum = 1, Distance = 9 };
        suspended.ReduceOrRemoveLane(game);
        var unlaid = new Line { Name = "未敷設区間", Distance = 9 };
        var first = new Station { Name = "A" };
        var last = new Station { Name = "B" };
        foreach (var section in new[] { active, suspended, unlaid })
        {
            section.Start = first;
            section.End = last;
        }
        game.diagrams.Add(new KeitoDiagram { Name = "試験系統", start = first, end = last, route = [active, suspended, unlaid] });
        var panel = ui.Render<ThroughServices>(parameters => parameters.Add(view => view.Game, game));
        StringAssert.Contains(panel.Markup, "休止・未敷設区間あり");
        var sections = panel.FindAll("[aria-label='経由路線'] li");
        StringAssert.Contains(sections[0].TextContent, "貨物 3 本/日");
        StringAssert.Contains(sections[0].TextContent, $"余剰 {active.CalcExcessCapacity(true, game.genkaikyoyo)} 本/日");
        Assert.IsFalse(sections[1].TextContent.Contains("余剰"));
        Assert.IsFalse(sections[2].TextContent.Contains("余剰"));
        game.Kamotu = KamotsuEnum.Nothing;
        panel.Render();
        var updated = panel.Find("[aria-label='経由路線'] li").TextContent;
        Assert.IsFalse(updated.Contains("貨物"));
        StringAssert.Contains(updated, $"余剰 {active.CalcExcessCapacity(false, game.genkaikyoyo)} 本/日");
    }

    [TestMethod]
    public void StationUsesTheScenarioPopulationUnitAndLinksToTheExactConnectedRoute()
    {
        using var ui = new BunitContext();
        ui.JSInterop.Mode = JSRuntimeMode.Loose;
        var game = new GameInfo();
        var first = new Station { Name = "始点", Population = 35 };
        var sameNameFirst = new Line { Name = "同名", Start = first, End = new Station { Name = "沿岸" }, Distance = 9 };
        var sameNameSecond = new Line { Name = "同名", Start = first, End = new Station { Name = "内陸", MapNumber = 2 }, Distance = 19 };
        first.BelongingLines.AddRange([sameNameFirst, sameNameSecond]);
        Line? selected = null;
        var panel = ui.Render<NetworkPanel>(parameters => parameters.Add(view => view.Game, game)
            .Add(view => view.SelectedStation, first).Add(view => view.SelectLine, line => selected = line));
        StringAssert.Contains(panel.Find(".selected-info").TextContent, "35 万人");
        panel.FindAll("[aria-label='接続路線'] button")[1].Click();
        Assert.AreSame(sameNameSecond, selected);
    }

    [TestMethod]
    public void SuspendedLineShowsRetainedEquipmentAndMoneyWhileUnlaidLineOmitsThem()
    {
        using var ui = new BunitContext();
        // 路線網パネルは描画後に下部シートのドラッグ操作を登録する。
        ui.JSInterop.SetupVoid("whrSheetDrag.attach", _ => true).SetVoidResult();
        var game = new GameInfo();
        var line = new Line
        {
            Name = "試験線", Start = new Station { Name = "A" }, End = new Station { Name = "B" },
            IsExist = true, Distance = 9, LaneNum = 1, bestSpeed = 60, Type = RailTypeEnum.Iron,
            gauge = RailGaugeEnum.Regular, IsElectrified = true, taihisen = TaihisenEnum.Every10km,
            incomeLastWeek = 10, outlayLastWeek = 30, totalBalance = 40
        };
        line.ReduceOrRemoveLane(game);
        var panel = ui.Render<NetworkPanel>(parameters => parameters.Add(view => view.Game, game).Add(view => view.SelectedLine, line));
        StringAssert.Contains(panel.Markup, "電化標準軌");
        StringAssert.Contains(panel.Markup, "10 kmごと");
        StringAssert.Contains(panel.Markup, "−200万円");
        StringAssert.Contains(panel.Markup, "400万円");
        var unlaid = new Line { Name = "次の路線", Start = line.Start, End = line.End, Distance = 20 };
        panel.Render(parameters => parameters.Add(view => view.SelectedLine, unlaid));
        Assert.IsFalse(panel.Markup.Contains("軌道規格"));
        Assert.IsFalse(panel.Markup.Contains("累計収支"));
    }
}
