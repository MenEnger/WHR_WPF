using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.View.Line;
using Rail = whr_wpf.Model.Line;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class LineFinancialOverviewTests
    {
        [STATestMethod]
        public void ShowsSuspendedLineWithSignedAmountsAndExcludesUnbuiltLine()
        {
            var game = new GameInfo();
            var suspended = MakeLine(20, 30);
            suspended.Distance = 3;
            suspended.totalBalance = -23;
            suspended.passengersLastWeek = 17;
            suspended.ReduceOrRemoveLane(game);
            var unbuilt = MakeLine(0, 0);
            unbuilt.IsExist = false;
            game.lines.AddRange([suspended, unbuilt]);
            game.lastSeenLine = unbuilt;

            var window = new LineFinancialOverviewWindow(game.lines, _ => Assert.Fail("一覧を開くだけでは詳細へ移動しない。"));
            var grid = ArrangeGrid(window);

            Assert.AreEqual(1, grid.Items.Count);
            Assert.AreEqual("休止中", CellText(grid, 0, 1));
            Assert.AreEqual("-100", CellText(grid, 0, 2));
            Assert.AreEqual("-33.3", CellText(grid, 0, 3));
            Assert.AreEqual("66.7", CellText(grid, 0, 4));
            Assert.AreEqual("1,700", CellText(grid, 0, 5));
            Assert.AreEqual("0", CellText(grid, 0, 6));
            Assert.AreEqual("-230", CellText(grid, 0, 7));
            Assert.AreEqual("-76.7", CellText(grid, 0, 8));
            Assert.AreSame(unbuilt, game.lastSeenLine);
            Assert.AreEqual((20L, 30L, -23L, 17), (suspended.incomeLastWeek, suspended.outlayLastWeek, suspended.totalBalance, suspended.passengersLastWeek));
        }

        [STATestMethod]
        public void SortsByNumericBalanceAndRefreshesTheExactLineAfterDetails()
        {
            var larger = MakeLine(10, 0);
            var smaller = MakeLine(2, 0);
            Rail? openedLine = null;
            var window = new LineFinancialOverviewWindow([larger, smaller], line =>
            {
                openedLine = line;
                line.incomeLastWeek = 30;
            });
            var grid = ArrangeGrid(window);

            grid.Items.SortDescriptions.Add(new SortDescription(grid.Columns[2].SortMemberPath, ListSortDirection.Ascending));
            ArrangeGrid(window);
            Assert.AreEqual("20", CellText(grid, 0, 2));
            Assert.AreEqual("100", CellText(grid, 1, 2));
            Assert.AreEqual("—", CellText(grid, 0, 3));
            Assert.AreEqual("—", CellText(grid, 0, 4));
            Assert.AreEqual("0", CellText(grid, 0, 7));
            Assert.AreEqual("—", CellText(grid, 0, 8));

            var presenter = (ContentPresenter)grid.Columns[0].GetCellContent(grid.Items[0]);
            var button = (Button)presenter.ContentTemplate.FindName("LineDetailsButton", presenter);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ArrangeGrid(window);

            Assert.AreSame(smaller, openedLine);
            Assert.AreEqual("100", CellText(grid, 0, 2));
            Assert.AreEqual("300", CellText(grid, 1, 2));
        }

        private static Rail MakeLine(long income, long outlay) => new()
        {
            Name = "同名線",
            Start = new Station { Name = "起点" },
            End = new Station { Name = "終点" },
            IsExist = true,
            LaneNum = 1,
            incomeLastWeek = income,
            outlayLastWeek = outlay,
        };

        private static DataGrid ArrangeGrid(LineFinancialOverviewWindow window)
        {
            var grid = (DataGrid)window.FindName("Routes");
            grid.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var size = new Size(1200, 300);
            grid.Measure(size);
            grid.Arrange(new Rect(size));
            grid.UpdateLayout();
            return grid;
        }

        private static string CellText(DataGrid grid, int row, int column) =>
            ((TextBlock)grid.Columns[column].GetCellContent(grid.Items[row])).Text;
    }
}
