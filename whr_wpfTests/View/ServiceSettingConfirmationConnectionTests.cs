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
    public class ServiceSettingConfirmationConnectionTests
    {
        [STATestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void CancelAndInsufficientFundsKeepDraftAndOldServiceUntilSuccessfulRetry(bool through)
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            var keito = Through(game, line);
            var old = Stock(game, 2);
            var draft = Stock(game, 1);
            if (through) keito.SettingComposition(old, 60, game);
            else line.SettingComposition(old, 60, DiagramType.LimittedExpressPrior, game);
            Window window = through ? new KeitoDiagramSettingWindow(keito, game)
                : new LineDiagramSettingWindow(line, game);
            int closed = 0;
            var errors = new List<string>();
            var confirmations = new List<string>();
            bool accept = false;
            window.Closed += (_, _) => closed++;
            object target = through ? keito : line;
            window.DataContext = Activator.CreateInstance(window.DataContext.GetType(),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [game, target, window, null, null,
                    (Func<string, bool>)(text => { confirmations.Add(text); return accept; }),
                    (Action<string>)errors.Add], null);
            try
            {
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var selector = (ComboBox)window.FindName("CompositionList");
                selector.SetCurrentValue(ComboBox.SelectedItemProperty, draft);
                selector.GetBindingExpression(ComboBox.SelectedItemProperty)!.UpdateSource();
                var input = (TextBox)window.FindName("RunningPerDayTextBox");
                input.Text = "110";
                input.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                var command = ((Button)window.FindName("KetteiBtn")).Command;
                Assert.IsTrue(command.CanExecute(null));

                var previous = Snapshot();
                command.Execute(null);
                Assert.AreEqual(previous, Snapshot());
                Assert.AreEqual((0, 0, 1), (closed, errors.Count, confirmations.Count));
                StringAssert.Contains(confirmations[0], "2編成");
                StringAssert.Contains(confirmations[0], "2000万円");

                accept = true;
                game.Money = 199;
                previous = Snapshot();
                command.Execute(null);
                Assert.AreEqual(previous, Snapshot());
                Assert.AreEqual((0, 1, 2), (closed, errors.Count, confirmations.Count));
                Assert.AreEqual("お金が足りません", errors[0]);
                Assert.AreSame(draft, selector.SelectedItem);
                Assert.AreEqual("110", input.Text);

                game.Money = 200;
                command.Execute(null);
                Assert.AreEqual((draft, 110, 3, 2, 0, DiagramType.Regular, 0L), Snapshot());
                Assert.AreEqual((1, 1, 3), (closed, errors.Count, confirmations.Count));
            }
            finally { if (closed == 0) window.Close(); }

            (IComposition Stock, int Frequency, int Used, int OldStock, int NewStock, DiagramType Diagram, long Money) Snapshot()
                => (through ? keito.useComposition : line.useComposition,
                    through ? keito.runningPerDay : line.runningPerDay,
                    through ? keito.useCompositionNum : line.useCompositionNum,
                    old.HeldUnits, draft.HeldUnits, line.diagram, game.Money);
        }
    }
}
