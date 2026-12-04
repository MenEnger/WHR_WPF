using Bunit;
using whr_web.Components;
using whr_wpf.Model;

namespace whr_web.Tests;

[TestClass]
public sealed class LineFinancialOverviewTests
{
    [TestMethod]
    public void SortsUnroundedFinancialValuesAndOpensTheSelectedLineReference()
    {
        using var ui = new BunitContext();
        var game = new GameInfo();
        var shortLine = Route("沿岸", 1, 1_000);
        var longLine = Route("内陸", 2, 2_000);
        var suspended = Route("休止", 2, 0);
        suspended.outlayLastWeek = 1;
        suspended.incomeLastWeek = 0;
        suspended.ReduceOrRemoveLane(game);
        var unlaid = Route("未開通", 1, 999);
        unlaid.IsExist = false;
        game.lines.AddRange([shortLine, longLine, suspended, unlaid]);
        Line? selected = null;
        var panel = ui.Render<LineFinancialOverview>(parameters => parameters
            .Add(view => view.Game, game).Add(view => view.SelectLine, line => selected = line));

        Assert.AreEqual(3, panel.FindAll("tbody tr").Count);
        var rows = panel.FindAll("tbody tr");
        CollectionAssert.AreEqual(new[] { "営業中", "10", "0.0", "—", "1,200", "0", "-100", "-0.1" },
            rows[0].QuerySelectorAll("td").Select(cell => cell.TextContent).ToArray());
        CollectionAssert.AreEqual(new[] { "休止中", "-10", "—", "0.0", "1,200", "0", "-100", "—" },
            rows[2].QuerySelectorAll("td").Select(cell => cell.TextContent).ToArray());
        var sort = panel.FindAll("thead button").Single(button => button.TextContent.Trim() == "前週収支（万円/km）");
        sort.Click();
        CollectionAssert.AreEqual(new[] { "同名 起点〜休止", "同名 起点〜内陸", "同名 起点〜沿岸" }, RouteOrder());
        panel.FindAll("tbody button")[1].Click();
        Assert.AreSame(longLine, selected);
        longLine.incomeLastWeek = 10;
        panel.Render();
        CollectionAssert.AreEqual(new[] { "同名 起点〜休止", "同名 起点〜沿岸", "同名 起点〜内陸" }, RouteOrder());

        string[] RouteOrder() => panel.FindAll("tbody button").Select(button => button.TextContent).ToArray();
    }

    private static Line Route(string end, int map, int distance)
    {
        var line = new Line
        {
            Name = "同名", Start = new Station { Name = "起点", MapNumber = map }, End = new Station { Name = end, MapNumber = map },
            IsExist = true, LaneNum = 1, incomeLastWeek = 1, passengersLastWeek = 12, totalBalance = -10
        };
        if (distance > 0) line.Distance = distance;
        return line;
    }
}
