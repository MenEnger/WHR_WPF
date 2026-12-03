using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class ServicePlanConnectionTests
    {
        [STATestMethod]
        public void GamePageConnectsTheMenuAndEnablesItOnlyWithBuiltLines()
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game, false);
            var page = new GamePage(game);
            var size = new Size(980, 730);
            page.Measure(size);
            page.Arrange(new Rect(size));
            page.UpdateLayout();
            page.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            var entry = (Button)page.FindName("SemiautomaticServiceButton");
            Assert.IsNotNull(entry.Command);
            Assert.IsFalse(entry.Command.CanExecute(null));
            line.IsExist = true;
            Assert.IsTrue(entry.Command.CanExecute(null));
            var automatic = (Button)page.FindName("AutomaticServiceButton");
            Assert.IsNotNull(automatic.Command);
            Assert.IsTrue(automatic.Command.CanExecute(null));
        }

        [STATestMethod]
        public void AutomaticConfirmationShowsCostAndKeepsCurrentServiceUntilAffordable()
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            var train = Stock(game, 0);
            game.Money = 99;
            Type windowType = typeof(GamePage).Assembly.GetType("whr_wpf.View.ServicePlanWindow", throwOnError: true)!;
            var window = (Window)Activator.CreateInstance(windowType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, [game, true], null)!;
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            try
            {
                Assert.AreEqual("自動ダイヤ設定", window.Title);
                var summary = (TextBlock)window.FindName("Summary");
                StringAssert.Contains(summary.Text, line.Name);
                StringAssert.Contains(summary.Text, "1000万円");
                Assert.AreEqual((99L, 0), (game.Money, line.runningPerDay));
                Apply();
                Assert.IsFalse(closed);
                Assert.AreEqual("お金が足りません", ((TextBlock)window.FindName("Feedback")).Text);
                Assert.AreEqual((99L, 0, 0), (game.Money, line.runningPerDay, train.HeldUnits));
                game.Money = 100;
                Apply();
                Assert.IsTrue(closed);
                Assert.AreEqual((0L, 54, 1), (game.Money, line.runningPerDay, line.useCompositionNum));
            }
            finally { if (!closed) window.Close(); }
            void Apply() => ((Button)window.FindName("ApplyButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        [STATestMethod]
        public void CancellingAnAffordableAutomaticPlanLeavesFundsAndServiceUntouched()
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            var train = Stock(game, 0);
            game.Money = 100;
            Type windowType = typeof(GamePage).Assembly.GetType("whr_wpf.View.ServicePlanWindow", throwOnError: true)!;
            var window = (Window)Activator.CreateInstance(windowType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, [game, true], null)!;
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            try
            {
                var summary = (TextBlock)window.FindName("Summary");
                StringAssert.Contains(summary.Text, "1000万円");
                Assert.IsTrue(((Button)window.FindName("ApplyButton")).IsEnabled);

                CancelReview(window);

                Assert.IsTrue(closed);
                Assert.AreEqual((100L, 0, 0, 0), (game.Money, train.HeldUnits, line.runningPerDay, line.useCompositionNum));
                Assert.IsNull(line.useComposition);
            }
            finally { if (!closed) window.Close(); }
        }

        [STATestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReviewsWarningsAndOnlyStopsTheSelectedServiceOnApproval(bool approve)
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            var through = Through(game, line);
            var train = Stock(game, 2);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            line.passengersLastWeek = 1;
            Type windowType = typeof(GamePage).Assembly.GetType("whr_wpf.View.ServicePlanWindow", throwOnError: true)!;
            var window = (Window)Activator.CreateInstance(windowType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, [game], null)!;
            bool closed = false;
            window.Closed += (_, _) => closed = true;
            try
            {
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var choices = (ListBox)window.FindName("Targets");
                var selectTrain = (ComboBox)window.FindName("Compositions");
                var frequency = (TextBox)window.FindName("Frequency");
                Assert.AreEqual(2, choices.Items.Count);
                choices.SelectedIndex = 1;
                Click("SuspendButton");
                choices.SelectedIndex = 0;
                Assert.AreSame(train, selectTrain.SelectedItem);
                Click("RecommendButton");
                Assert.AreEqual("2", frequency.Text);
                Click("SetServiceButton");
                choices.SelectedIndex = 1;
                Assert.AreEqual("0", frequency.Text);
                choices.SelectedIndex = 0;
                Assert.AreEqual("2", frequency.Text);

                Click("PreviewButton");
                var summary = (TextBlock)window.FindName("Summary");
                StringAssert.Contains(summary.Text, "警告　運休にする運行（1件）");
                StringAssert.Contains(summary.Text, line.Name);
                StringAssert.Contains(summary.Text, through.Name);
                Assert.AreEqual((60, 0, 0), (line.runningPerDay, through.runningPerDay, train.HeldUnits));

                Click("BackButton");
                Assert.AreEqual("2", frequency.Text);
                Click("PreviewButton");
                if (approve) Click("ApplyButton");
                else CancelReview(window);
                Assert.IsTrue(closed);
                Assert.AreEqual(approve ? (0, 2, 1) : (60, 0, 0),
                    (line.runningPerDay, through.runningPerDay, train.HeldUnits));
                Assert.IsTrue(line.IsExist);
            }
            finally { if (!closed) window.Close(); }
            void Click(string name) => ((Button)window.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static void CancelReview(Window window)
        {
            var cancel = new ButtonAutomationPeer((Button)window.FindName("CancelReviewButton"));
            var invoke = (IInvokeProvider)cancel.GetPattern(PatternInterface.Invoke);
            bool timedOut = false;
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            timeout.Tick += (_, _) => { timedOut = true; window.Close(); };
            timeout.Start();
            try
            {
                window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(invoke.Invoke));
                Assert.AreEqual(false, window.ShowDialog());
                Assert.IsFalse(timedOut);
            }
            finally { timeout.Stop(); }
        }
    }
}
