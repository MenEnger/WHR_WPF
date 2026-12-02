using System.Windows.Input;
using whr_wpf.ViewModel;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class WeekAdvanceGameOverTests
    {
        [DataTestMethod]
        [DataRow("NextWeek")]
        [DataRow("NextMonth")]
        public void DeadlineUsesGameOverHandlerAfterAdvancingDate(string commandName)
        {
            var game = Game();
            game.MYear = game.Year;
            game.Month = 12;
            game.Week = 4;
            var deadline = game.MYear;
            var failures = new List<GameOverFailure>();
            var type = typeof(ViewModelBase).Assembly.GetType("whr_wpf.ViewModel.GamePageViewModel", throwOnError: true)!;
            using var vm = (IDisposable)Activator.CreateInstance(type, game, null, (Action<GameOverFailure>)failures.Add)!;
            var command = (ICommand)type.GetProperty(commandName)!.GetValue(vm)!;

            command.Execute(null);

            Assert.AreEqual(new GameOverFailure(GameOverReason.DeadlineExceeded, deadline + 1, deadline), failures.Single());
            Assert.AreEqual((deadline + 1, 1, 1), (game.Year, game.Month, game.Week));
            Assert.IsTrue(command.CanExecute(null));
        }
    }
}
