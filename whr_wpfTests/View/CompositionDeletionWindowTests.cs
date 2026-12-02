using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.View.Vehicle;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class CompositionDeletionWindowTests
    {
        [STATestMethod]
        public void ConfirmationShowsTheTotalAndCancellationPreservesTheSelection()
        {
            var game = new GameInfo();
            var selected = new DefautltComposition { Name = "同名編成", Price = 19 };
            var other = new DefautltComposition { Name = selected.Name };
            selected.Release(2);
            game.compositions.AddRange([other, selected]);
            long funds = game.Money;
            string? confirmation = null;
            bool approve = false;
            var window = new CompositionManageWindow(game);
            window.DataContext = Activator.CreateInstance(window.DataContext.GetType(), game, window,
                (Func<string, bool>)(message => { confirmation = message; return approve; }),
                (Action<string>)(error => Assert.Fail(error)));
            var list = (ComboBox)window.FindName("CompositionList");
            var button = (Button)window.FindName("DeleteCompositionButton");
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.AreEqual(2, list.Items.Count);
            list.SelectedItem = selected;
            Assert.AreSame(selected, list.SelectedItem);

            Invoke(button);
            StringAssert.Contains(confirmation, "余剰2編成を合計30万円");
            Assert.AreSame(selected, list.SelectedItem);
            Assert.AreEqual(2, list.Items.Count);
            Assert.AreEqual(2, selected.HeldUnits);
            Assert.AreEqual(funds, game.Money);

            approve = true;
            Invoke(button);
            Assert.AreSame(other, list.Items[0]);
            Assert.AreEqual(1, list.Items.Count);
            Assert.IsNull(list.SelectedItem);
            Assert.AreEqual(0, selected.HeldUnits);
            Assert.AreEqual(funds + 3, game.Money);

            list.SelectedItem = other;
            Invoke(button);
            Assert.AreEqual("「同名編成」の編成定義を削除しますか？", confirmation);
            Assert.AreEqual(0, list.Items.Count);
            Assert.IsFalse(button.IsEnabled);
            Assert.AreEqual(funds + 3, game.Money);
        }

        private static void Invoke(Button button)
        {
            button.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.IsTrue(button.Command.CanExecute(null), "編成を選択すると削除コマンドが利用できる。");
            var peer = new ButtonAutomationPeer(button);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            button.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
    }
}
