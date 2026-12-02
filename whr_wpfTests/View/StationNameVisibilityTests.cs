using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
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
    public class StationNameVisibilityTests
    {
        [STATestMethod]
        public void HidingStationNamesKeepsMapTargetsAfterRedraw()
        {
            var game = new GameInfo();
            var start = new Station { Name = "起点", X = 300, Y = 300, Size = StationSize.Other, Population = 10 };
            var end = new Station { Name = "終点", X = 500, Y = 300, Size = StationSize.Other };
            var rail = new Rail { Start = start, End = end, IsExist = true, LaneNum = 1, Type = RailTypeEnum.Iron, IsElectrified = false, runningPerDay = 4 };
            game.stations.AddRange([start, end]);
            game.lines.Add(rail);

            var page = new GamePage(game);
            var names = (ItemsControl)page.FindName("StationNames");
            var toggle = (ToggleButton)page.FindName("StationNameToggle");
            var map = (Grid)page.FindName("DispGrid");
            var markers = (Canvas)page.FindName("StationMarkerCanvas");
            var toggleProvider = (IToggleProvider)new ToggleButtonAutomationPeer(toggle).GetPattern(PatternInterface.Toggle);

            page.DrawMap();
            Layout(page);
            Assert.AreEqual(true, toggle.IsChecked);
            Assert.AreEqual(Visibility.Visible, names.Visibility);
            Assert.AreSame(start, names.Items[0]);

            toggleProvider.Toggle();
            page.DrawMap();
            Layout(page);
            Assert.AreEqual(false, toggle.IsChecked);
            Assert.AreEqual(Visibility.Collapsed, names.Visibility);
            Assert.AreEqual(2, markers.Children.Count);
            Assert.AreSame(markers.Children[0], VisualTreeHelper.HitTest(map, new Point(start.X, start.Y))?.VisualHit);
            var lineShape = VisualTreeHelper.HitTest(map, new Point(400, 300))?.VisualHit as RailShape;
            Assert.IsNotNull(lineShape);
            Assert.AreSame(rail, lineShape.DataContext);

            toggleProvider.Toggle();
            Layout(page);
            Assert.AreEqual(true, toggle.IsChecked);
            Assert.AreEqual(Visibility.Visible, names.Visibility);
            Assert.AreEqual((10, 4), (start.Population, rail.runningPerDay));
        }

        private static void Layout(GamePage page)
        {
            // Loaded による開始メッセージを開かず、実際の画面の配置とバインドを更新する。
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var size = new Size(980, 730);
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
        }
    }
}
