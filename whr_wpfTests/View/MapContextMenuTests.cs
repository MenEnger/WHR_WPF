using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using whr_wpf.Model;
using Rail = whr_wpf.Model.Line;
using RailShape = System.Windows.Shapes.Line;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class MapContextMenuTests
    {
        [STATestMethod]
        public void OpeningOnALineStationOrBlankMapUsesOnlyThatTarget()
        {
            var game = new GameInfo();
            var start = new Station { Name = "試験駅", X = 300, Y = 300, Size = StationSize.Other };
            var end = new Station { Name = "終点", X = 500, Y = 300, Size = StationSize.Other };
            var route = new Rail { Start = start, End = end, IsExist = true, Type = RailTypeEnum.Iron, IsElectrified = false, LaneNum = 1 };
            game.stations.AddRange([start, end]);
            game.lines.Add(route);
            var page = new GamePage(game);
            page.DrawMap();
            var map = ArrangeMap(page);
            var lineInfo = Item(map, "この路線の情報");
            var townInfo = Item(map, "この駅の都市情報");
            var viewModel = page.DataContext;
            Assert.AreSame(viewModel.GetType().GetProperty("LineInfo")!.GetValue(viewModel), lineInfo.Command);
            Assert.AreSame(viewModel.GetType().GetProperty("Town")!.GetValue(viewModel), townInfo.Command);
            var lineShape = VisualTreeHelper.HitTest(map, new Point(400, 300))!.VisualHit as RailShape;
            Assert.IsNotNull(lineShape);

            OpenFrom(lineShape);
            Assert.AreSame(route, lineInfo.CommandParameter);
            Assert.AreEqual(Visibility.Visible, lineInfo.Visibility);
            Assert.IsNull(townInfo.CommandParameter);

            var names = (ItemsControl)page.FindName("StationNames");
            var stationText = Descendants(names).OfType<TextBlock>().Single(text => text.Text == start.Name);
            OpenFrom(stationText);
            Assert.AreSame(start, townInfo.CommandParameter);
            Assert.AreEqual(Visibility.Visible, townInfo.Visibility);
            Assert.IsNull(lineInfo.CommandParameter);
            Assert.AreEqual(Visibility.Collapsed, lineInfo.Visibility);

            var showNames = Item(map, "駅名表示");
            Assert.IsTrue(showNames.IsChecked);
            showNames.SetCurrentValue(MenuItem.IsCheckedProperty, false);
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.AreEqual(false, ((ToggleButton)page.FindName("StationNameToggle")).IsChecked);
            Assert.AreEqual(Visibility.Collapsed, names.Visibility);

            var marker = VisualTreeHelper.HitTest(map, new Point(start.X, start.Y))!.VisualHit as FrameworkElement;
            Assert.IsNotNull(marker);
            OpenFrom(marker);
            Assert.AreSame(start, townInfo.CommandParameter);
            OpenFrom(marker, keyboard: true);
            Assert.AreEqual(Visibility.Collapsed, townInfo.Visibility);
            Assert.IsNull(townInfo.CommandParameter);
            OpenFrom(lineShape);
            OpenFrom(map);
            Assert.IsNull(lineInfo.CommandParameter);
            Assert.AreEqual(Visibility.Collapsed, lineInfo.Visibility);
            Assert.IsNull(game.lastSeenLine);
            Assert.IsNull(game.lastSeenKeito);
        }

        [STATestMethod]
        public void CommonCommandsShareToolbarInstancesAndHandleEmptyLists()
        {
            var page = new GamePage(new GameInfo());
            var map = ArrangeMap(page);
            var toolbar = (ToolBar)page.FindName("menu");
            foreach (string header in new[] { "路線コマンド", "系統ダイヤ", "週送り" })
            {
                var tool = toolbar.Items.OfType<Button>().Single(button => Equals(button.Content, header));
                Assert.IsNotNull(tool.Command);
                Assert.AreSame(tool.Command, Item(map, header).Command);
            }

            foreach (string header in new[] { "路線コマンド", "系統ダイヤ" })
            {
                var command = Item(map, header).Command;
                Assert.IsFalse(command.CanExecute(null));
                command.Execute(null);
            }
        }

        private static Grid ArrangeMap(GamePage page)
        {
            var map = (Grid)page.FindName("DispGrid");
            map.ContextMenu.PlacementTarget = map;
            var size = new Size(980, 730);
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            return map;
        }

        private static MenuItem Item(Grid map, string header) =>
            map.ContextMenu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, header));

        private static void OpenFrom(UIElement source, bool keyboard = false)
        {
            // WPFのルーティング経路を、ポップアップを開かずに検査する。
            double position = keyboard ? -1 : 0;
            var args = (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic, null, [source, true, position, position], null)!;
            args.RoutedEvent = ContextMenuService.ContextMenuOpeningEvent;
            source.RaiseEvent(args);
        }

        private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                var child = VisualTreeHelper.GetChild(parent, index);
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }
    }
}
