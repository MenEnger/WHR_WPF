using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.View.Line;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class KeitoSpeedUpgradeConnectionTests
    {
        [STATestMethod]
        public void LongEstimateCanBeScrolledToTheLastSectionWhileKeepingTheButtonsVisible()
        {
            var game = Game();
            var stations = Enumerable.Range(0, 31).Select(index => Town($"試験駅{index:D2}", 100)).ToArray();
            var lines = stations.Zip(stations.Skip(1), (start, end) => new Model.Line
            {
                Start = start, End = end, Distance = 50, bestSpeed = 60,
                IsExist = true, LaneNum = 2, Type = RailTypeEnum.Iron, grade = LineGrade.Main
            }).ToArray();
            var target = Through(game, lines);
            string? text = null;
            var settings = (KeitoDiagramSettingWindow)Activator.CreateInstance(typeof(KeitoDiagramSettingWindow),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [target, game, (Func<string, bool>)(message => { text = message; return false; }),
                    (Action<string>)(error => Assert.Fail(error))], null)!;

            try
            {
                Pump(settings);
                ((Button)settings.FindName("SpeedUpBtn")).Command.Execute(null);
                Assert.IsNotNull(text);
                var type = typeof(KeitoDiagramSettingWindow).Assembly.GetType(
                    "whr_wpf.View.Line.KeitoSpeedConfirmationWindow", throwOnError: true)!;
                var confirmation = (Window)Activator.CreateInstance(type,
                    BindingFlags.Instance | BindingFlags.NonPublic, null, [null, text], null)!;
                try
                {
                    var content = (DockPanel)confirmation.Content;
                    var summary = (TextBlock)confirmation.FindName("Summary");
                    var scroll = content.Children.OfType<ScrollViewer>().Single();
                    var buttons = content.Children.OfType<StackPanel>().Single();
                    var size = new Size(440, 360);
                    content.Measure(size);
                    content.Arrange(new Rect(size));
                    content.UpdateLayout();

                    StringAssert.Contains(summary.Text.Split('\n')[^1], "試験駅29～試験駅30");
                    Assert.IsTrue(scroll.ScrollableHeight > 0.0);
                    Assert.AreEqual(0.0, scroll.VerticalOffset);
                    scroll.ScrollToBottom();
                    content.UpdateLayout();
                    Assert.AreEqual(scroll.ScrollableHeight, scroll.VerticalOffset, 0.1);
                    Assert.IsTrue(buttons.ActualHeight > 0.0);
                    Assert.IsTrue(buttons.TranslatePoint(new Point(0, buttons.ActualHeight), content).Y <= size.Height);
                }
                finally { confirmation.Close(); }
            }
            finally { settings.Close(); }
        }

        [STATestMethod]
        [DataRow("3")]
        [DataRow("")]
        public void SettingWindowReviewsTheChangeAndRefreshesTravelTimeWithoutApplyingTheDraft(string draftTrips)
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            line.Distance = 90;
            line.End.Name = "終着";
            var originalTrain = Stock(game);
            originalTrain.BestSpeed = 150;
            var draft = Stock(game);
            draft.Name = "入力中の編成";
            draft.BestSpeed = 150;
            var target = Through(game, line);
            target.SettingComposition(originalTrain, 2, game);
            bool approve = false;
            string? message = null;
            var errors = new List<string>();
            var window = (KeitoDiagramSettingWindow)Activator.CreateInstance(typeof(KeitoDiagramSettingWindow),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [target, game, (Func<string, bool>)(text => { message = text; return approve; }), (Action<string>)errors.Add], null)!;
            try
            {
                Pump(window);
                var selector = (ComboBox)window.FindName("CompositionList");
                selector.SetCurrentValue(ComboBox.SelectedItemProperty, draft);
                selector.GetBindingExpression(ComboBox.SelectedItemProperty)!.UpdateSource();
                var input = (TextBox)window.FindName("RunningPerDayTextBox");
                input.Text = "3";
                input.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                input.SetCurrentValue(TextBox.TextProperty, draftTrips);
                var button = (Button)window.FindName("SpeedUpBtn");
                var minutes = (Label)window.FindName("RequiredMinutesLabel");
                var before = minutes.Content;
                long balance = game.Money;
                Assert.IsTrue(button.Command.CanExecute(null));

                button.Command.Execute(null);
                StringAssert.Contains(message, "A～終着");
                StringAssert.Contains(message, "60 → 70km/h");
                StringAssert.Contains(message, "総費用");
                Assert.AreEqual((60, balance), (line.bestSpeed, game.Money));
                Assert.AreEqual(before, minutes.Content);

                approve = true;
                button.Command.Execute(null);
                Pump(window);
                Assert.AreEqual(70, line.bestSpeed);
                Assert.AreNotEqual(before, minutes.Content);
                Assert.AreSame(draft, selector.SelectedItem);
                Assert.AreEqual(draftTrips, input.Text);
                Assert.AreSame(originalTrain, target.useComposition);
                Assert.AreEqual(2, target.runningPerDay);
                Assert.AreEqual(0, errors.Count);
            }
            finally { window.Close(); }
        }

        private static void Pump(DispatcherObject owner) => owner.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
