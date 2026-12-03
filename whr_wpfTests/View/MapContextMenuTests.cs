using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.Model.Tests;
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
            var root = (Grid)page.FindName("RootGrid");
            var menu = root.ContextMenu;
            var lineInfo = Item(menu, "この路線の情報");
            var townInfo = Item(menu, "この駅の都市情報");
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

            var showNames = Item(menu, "駅名表示");
            Assert.IsTrue(showNames.IsChecked);
            showNames.SetCurrentValue(MenuItem.IsCheckedProperty, false);
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Assert.AreEqual(false, ((ToggleButton)page.FindName("StationNameToggle")).IsChecked);
            Assert.AreEqual(Visibility.Collapsed, names.Visibility);

            var marker = VisualTreeHelper.HitTest(map, new Point(start.X, start.Y))!.VisualHit as FrameworkElement;
            Assert.IsNotNull(marker);
            OpenFrom(marker);
            Assert.AreSame(start, townInfo.CommandParameter);
            var toolbarButton = (Button)page.FindName("NextWeekButton");
            Assert.IsTrue(OpenFrom(toolbarButton).Handled, "地図外の右クリックでは地図メニューを開かない。");
            Assert.IsFalse(OpenFrom(toolbarButton, keyboard: true).Handled, "WPFに共通メニューを開かせる。");
            Assert.AreEqual(Visibility.Collapsed, townInfo.Visibility);
            Assert.IsNull(townInfo.CommandParameter);
            OpenFrom(lineShape);
            Assert.AreSame(route, lineInfo.CommandParameter);
            OpenFrom(map);
            Assert.IsNull(lineInfo.CommandParameter);
            Assert.AreEqual(Visibility.Collapsed, lineInfo.Visibility);
            Assert.IsNull(game.lastSeenLine);
            Assert.IsNull(game.lastSeenKeito);
        }

        [STATestMethod]
        public void MouseAreaExtendsPastTheVisibleLineAndFollowsMapTargets()
        {
            using var files = new ScenarioFiles();
            string mapPath = Path.Combine(files.DirectoryPath, "map.bmp");
            File.Copy(mapPath, Path.Combine(files.DirectoryPath, "map2.bmp"));
            var game = new GameInfo { Maps = 2, MapImagePath = mapPath };
            var first = AddRoute(300, 1);
            var nearby = AddRoute(303, 1);
            AddRoute(340, 1, built: false);
            var otherMap = AddRoute(300, 2);
            var page = new GamePage(game);
            page.DrawMap();
            var map = ArrangeMap(page);
            var menu = ((Grid)page.FindName("RootGrid")).ContextMenu;
            var lineInfo = Item(menu, "この路線の情報");

            var visibleLine = (RailShape)Hit(400, 300);
            Assert.AreSame(first, visibleLine.DataContext, "別の路線の判定範囲よりも実線を優先する。");
            Assert.AreEqual(1d, visibleLine.StrokeThickness);
            Assert.AreEqual(Colors.White, ((SolidColorBrush)visibleLine.Stroke).Color);
            var extended = (RailShape)Hit(400, 297);
            Assert.AreEqual(8d, extended.StrokeThickness);
            Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)extended.Stroke).Color);
            var binding = extended.InputBindings.OfType<MouseBinding>().Single();
            Assert.AreEqual(MouseAction.LeftClick, binding.MouseAction);
            Assert.AreSame(lineInfo.Command, binding.Command);
            Assert.AreSame(first, binding.CommandParameter);
            OpenFrom(extended);
            Assert.AreSame(first, lineInfo.CommandParameter);

            OpenFrom(Hit(400, 301));
            Assert.AreSame(nearby, lineInfo.CommandParameter, "判定範囲同士の重なりは手前の路線を優先する。");
            OpenFrom(Hit(300, 300));
            Assert.AreSame(first.Start, Item(menu, "この駅の都市情報").CommandParameter);
            OpenFrom(Hit(400, 295));
            Assert.IsNull(lineInfo.CommandParameter, "判定範囲外は余白として扱う。");
            OpenFrom(Hit(400, 338));
            Assert.IsNull(lineInfo.CommandParameter, "未敷設の路線は判定しない。");

            ((Button)page.FindName("NextMap")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ArrangeMap(page);
            OpenFrom(Hit(400, 297));
            Assert.AreSame(otherMap, lineInfo.CommandParameter);

            UIElement Hit(int x, int y) => (UIElement)VisualTreeHelper.HitTest(map, new Point(x, y))!.VisualHit;

            Rail AddRoute(int y, int mapNumber, bool built = true)
            {
                var start = new Station { Name = "起点", X = 300, Y = y, MapNumber = mapNumber, Size = StationSize.Other };
                var end = new Station { Name = "終点", X = 500, Y = y, MapNumber = mapNumber, Size = StationSize.Other };
                var route = new Rail { Start = start, End = end, IsExist = built, Type = RailTypeEnum.Iron, IsElectrified = false, LaneNum = 1 };
                game.stations.AddRange([start, end]);
                game.lines.Add(route);
                return route;
            }
        }

        [STATestMethod]
        public void CommonCommandsShareToolbarInstancesAndHandleEmptyLists()
        {
            var page = new GamePage(new GameInfo());
            ArrangeMap(page);
            var menu = ((Grid)page.FindName("RootGrid")).ContextMenu;
            var toolbar = (ToolBar)page.FindName("menu");
            foreach (string header in new[] { "路線コマンド", "系統ダイヤ", "週送り" })
            {
                var tool = toolbar.Items.OfType<Button>().Single(button => Equals(button.Content, header));
                Assert.IsNotNull(tool.Command);
                Assert.AreSame(tool.Command, Item(menu, header).Command);
            }

            foreach (string header in new[] { "路線コマンド", "系統ダイヤ" })
            {
                var command = Item(menu, header).Command;
                Assert.IsFalse(command.CanExecute(null));
                command.Execute(null);
            }
        }

        [STATestMethod]
        public void ContextMenuKeyFromToolbarOpensTheCommonMenu()
        {
            var page = (GamePage)Activator.CreateInstance(typeof(GamePage),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [new ScenarioPresentation(new GameInfo()), true, false, null, null], null)!;
            var window = new Window { Content = page, Width = 1000, Height = 760, ShowInTaskbar = false, ShowActivated = false };
            var root = (Grid)page.FindName("RootGrid");
            var menu = root.ContextMenu;
            try
            {
                window.Show();
                var button = (Button)page.FindName("NextWeekButton");
                // 実デスクトップへキーを送らず、WPFの入力処理群を通してメニューキーを渡す。
                var keyUp = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(button),
                    Environment.TickCount, Key.Apps) { RoutedEvent = Keyboard.KeyUpEvent, Source = button };
                InputManager.Current.ProcessInput(keyUp);
                Assert.IsTrue(menu.IsOpen);
                Assert.AreSame(root, menu.PlacementTarget);
                Assert.AreEqual(PlacementMode.Center, menu.Placement);
                Assert.AreEqual(Visibility.Visible, Item(menu, "次週").Visibility);
                Assert.AreEqual(Visibility.Collapsed, Item(menu, "この路線の情報").Visibility);
                Assert.AreEqual(Visibility.Collapsed, Item(menu, "この駅の都市情報").Visibility);
            }
            finally
            {
                menu.IsOpen = false;
                window.Close();
            }
        }

        private static Grid ArrangeMap(GamePage page)
        {
            var map = (Grid)page.FindName("DispGrid");
            var root = (Grid)page.FindName("RootGrid");
            root.ContextMenu.PlacementTarget = root;
            var size = new Size(980, 730);
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            return map;
        }

        private static MenuItem Item(ContextMenu menu, string header) =>
            menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, header));

        private static ContextMenuEventArgs OpenFrom(UIElement source, bool keyboard = false)
        {
            // WPFのルーティング経路を、ポップアップを開かずに検査する。
            double position = keyboard ? -1 : 0;
            var args = (ContextMenuEventArgs)Activator.CreateInstance(typeof(ContextMenuEventArgs),
                BindingFlags.Instance | BindingFlags.NonPublic, null, [source, true, position, position], null)!;
            args.RoutedEvent = ContextMenuService.ContextMenuOpeningEvent;
            source.RaiseEvent(args);
            return args;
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
