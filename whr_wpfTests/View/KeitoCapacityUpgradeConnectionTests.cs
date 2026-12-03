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
    public class KeitoCapacityUpgradeConnectionTests
    {
        [STATestMethod]
        public void CapacityButtonCanBeScrolledIntoAHeightConstrainedSettingsView()
        {
            var game = Game();
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            var window = new KeitoDiagramSettingWindow(Through(game, line), game);
            try
            {
                var scroll = (ScrollViewer)window.Content;
                var button = (Button)window.FindName("CapacityUpBtn");
                var size = new Size(200, 200);
                scroll.Measure(size);
                scroll.Arrange(new Rect(size));
                scroll.UpdateLayout();

                var viewport = (ScrollContentPresenter)scroll.Template.FindName("PART_ScrollContentPresenter", scroll);
                Assert.AreEqual(Visibility.Visible, scroll.ComputedVerticalScrollBarVisibility);
                Assert.IsTrue(button.ActualHeight > 0);
                Assert.IsTrue(button.TranslatePoint(new Point(), viewport).Y >= viewport.ActualHeight);
                scroll.ScrollToBottom();
                scroll.UpdateLayout();
                double top = button.TranslatePoint(new Point(), viewport).Y;
                Assert.IsTrue(top >= 0 && top + button.ActualHeight <= viewport.ActualHeight + 0.1);
            }
            finally { window.Close(); }
        }

        [STATestMethod]
        public void CapacityUpgradeRefreshesDraftEligibilityAndKeepsExistingAssignment()
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var line = Model.Tests.CurrentBehaviorFixture.Line(game);
            line.End.Name = "終着";
            var train = Stock(game, 100);
            var draft = Stock(game, 100);
            draft.Name = "入力中の編成";
            var target = Through(game, line);
            target.SettingComposition(train, 5, game);
            bool accept = false;
            string? message = null;
            var errors = new List<string>();
            var window = (KeitoDiagramSettingWindow)Activator.CreateInstance(typeof(KeitoDiagramSettingWindow),
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                [target, game, (Func<string, bool>)(text => { message = text; return accept; }), (Action<string>)errors.Add], null)!;
            try
            {
                Pump(window);
                var input = (TextBox)window.FindName("RunningPerDayTextBox");
                input.Text = "350";
                input.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
                var selector = (ComboBox)window.FindName("CompositionList");
                selector.SetCurrentValue(ComboBox.SelectedItemProperty, draft);
                selector.GetBindingExpression(ComboBox.SelectedItemProperty)!.UpdateSource();
                var capacity = (Button)window.FindName("CapacityUpBtn");
                var apply = (Button)window.FindName("KetteiBtn");
                var equipment = (Label)window.FindName("EquipmentServiceLimitLabel");
                Assert.IsFalse(apply.Command.CanExecute(null));
                Assert.AreEqual("設備上の上限　310本/日", equipment.Content);
                long money = game.Money;

                capacity.Command.Execute(null);
                StringAssert.Contains(message, "A～終着");
                StringAssert.Contains(message, "310 → 620");
                Assert.AreEqual((2, money), (line.LaneNum, game.Money));

                accept = true;
                capacity.Command.Execute(null);
                Pump(window);
                Assert.AreEqual(4, line.LaneNum);
                Assert.AreEqual(0, errors.Count);
                Assert.AreEqual("設備上の上限　620本/日", equipment.Content);
                Assert.IsTrue(apply.Command.CanExecute(null));
                Assert.AreSame(draft, selector.SelectedItem);
                Assert.AreEqual("350", input.Text);
                Assert.AreSame(train, target.useComposition);
                Assert.AreEqual(5, target.runningPerDay);
            }
            finally { window.Close(); }
        }

        private static void Pump(DispatcherObject owner) => owner.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
