using System.Reflection;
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
