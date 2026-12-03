using System.Reflection;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.View.Line;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class LineCapacityUpgradeConnectionTests
    {
        [STATestMethod]
        [DataRow("7")]
        [DataRow("")]
        public void CapacityButtonKeepsTheDraftOpenOnCancellationShortageAndSuccess(string draftTrips)
        {
            var game = Game();
            var route = Model.Tests.CurrentBehaviorFixture.Line(game);
            var train = Stock(game, 70);
            var draftTrain = Stock(game, 20);
            draftTrain.Name = "下書き編成";
            route.SettingComposition(train, 5, DiagramType.Regular, game);
            bool approve = false;
            var quotes = new List<string>();
            var errors = new List<string>();
            var window = (LineDiagramSettingWindow)Activator.CreateInstance(typeof(LineDiagramSettingWindow),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [route, game, (Func<string, bool>)(text => { quotes.Add(text); return approve; }), (Action<string>)errors.Add], null)!;
            int closed = 0;
            window.Closed += (_, _) => closed++;
            try
            {
                Pump(window);
                var input = (TextBox)window.FindName("RunningPerDayTextBox");
                input.Text = "7";
                input.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                var selection = (ComboBox)window.FindName("CompositionList");
                selection.SetCurrentValue(ComboBox.SelectedItemProperty, draftTrain);
                selection.GetBindingExpression(ComboBox.SelectedItemProperty)!.UpdateSource();
                input.SetCurrentValue(TextBox.TextProperty, draftTrips);
                var button = (Button)window.FindName("CapacityUpBtn");
                var limit = (Label)window.FindName("DirectServiceLimitLabel");
                string initialLimit = (string)limit.Content;
                long money = game.Money;
                Assert.IsTrue(button.Command.CanExecute(null));
                Assert.AreSame(draftTrain, selection.SelectedItem);
                Assert.AreEqual(draftTrips, input.Text);

                button.Command.Execute(null);
                Assert.AreEqual((2, money, 0), (route.LaneNum, game.Money, closed));
                StringAssert.Contains(quotes.Single(), "費用");
                StringAssert.Contains(quotes.Single(), "直接運行上限");
                approve = true;
                game.Money = 0;
                button.Command.Execute(null);
                Assert.AreEqual(1, errors.Count);
                Assert.AreEqual((2, 0L, 0), (route.LaneNum, game.Money, closed));

                game.Money = money;
                var quote = route.PreviewCapacityUpgrade(game);
                button.Command.Execute(null);
                Pump(window);
                Assert.AreEqual((4, money - quote.Cost, 0), (route.LaneNum, game.Money, closed));
                Assert.AreEqual($"直接運行上限　{quote.After}本/日", limit.Content);
                Assert.AreNotEqual(initialLimit, limit.Content);
                Assert.AreEqual(draftTrips, input.Text);
                Assert.AreEqual(5, route.runningPerDay);
                Assert.AreSame(draftTrain, selection.SelectedItem);
                Assert.AreSame(train, route.useComposition);
            }
            finally { window.Close(); }
        }

        private static void Pump(DispatcherObject owner) => owner.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
