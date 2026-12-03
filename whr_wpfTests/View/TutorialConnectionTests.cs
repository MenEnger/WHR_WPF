using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.Model.Tests;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class TutorialConnectionTests
    {
        [STATestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void PracticeChecksConstructionPurchaseAssignmentAndWeekBeforeCompleting(bool assignBeforePurchaseConfirmation)
        {
            using var files = PracticeFiles();
            var title = new MainMenuPage();
            var window = OpenTitle(title);
            try
            {
                var page = StartPractice(window, title, files);
                var game = ReadGame(page);
                var route = game.lines.Single();
                var train = game.compositions.Single();
                long initialMoney = game.Money;
                Assert.AreEqual(DifficultyLevelEnum.VeryEasy, game.Difficulty);
                Assert.IsFalse(window.CanGoBack);
                AssertStep(page, "1");
                Confirm(page);
                AssertStep(page, "1");
                Assert.IsFalse(string.IsNullOrEmpty(Status(page)));

                route.Construct(120, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
                Assert.IsTrue(game.Money < initialMoney);
                Confirm(page);
                AssertStep(page, "2");
                Confirm(page);
                AssertStep(page, "2");
                train.Purchase(game, 1);
                if (assignBeforePurchaseConfirmation)
                {
                    // 手順を先に実施して投入済みでも、購入した編成を把握できる。
                    route.SettingComposition(train, 1, route.JudgeSuitableDiagram(1, game.genkaikyoyo), game);
                }
                Confirm(page);
                AssertStep(page, "3");
                if (!assignBeforePurchaseConfirmation)
                {
                    Confirm(page);
                    AssertStep(page, "3");
                    route.SettingComposition(train, 1, route.JudgeSuitableDiagram(1, game.genkaikyoyo), game);
                }
                game.NextWeek();
                Confirm(page);
                AssertStep(page, "4");
                Confirm(page);
                AssertStep(page, "4");
                game.NextWeek();
                Confirm(page);
                Assert.AreEqual("練習完了", ((TextBlock)page.FindName("PracticeStep")).Text);
                Assert.AreEqual(Visibility.Collapsed, ((Button)page.FindName("PracticeConfirm")).Visibility);
            }
            finally { window.Close(); }
        }

        [STATestMethod]
        public void CancellingThenExitingLeavesNoPracticeHistoryAndRestartReadsFreshState()
        {
            using var files = PracticeFiles();
            var title = new MainMenuPage();
            var window = OpenTitle(title);
            try
            {
                var page = StartPractice(window, title, files);
                var game = ReadGame(page);
                game.compositions.Single().Purchase(game, 1);
                var toolbar = (ToolBar)page.FindName("menu");
                var save = toolbar.Items.OfType<Button>().Single(button => Equals(button.Content, "セーブ"));
                Assert.IsFalse(save.Command.CanExecute(null));
                save.Command.Execute(null);

                Exit(page, accept: false);
                Pump(window);
                Assert.AreSame(page, window.Content);
                Exit(page, accept: true);
                Pump(window);
                Assert.IsFalse(window.CanGoBack);
                Assert.IsFalse(window.CanGoForward);
                Assert.IsInstanceOfType<MainMenuPage>(window.Content);
                var newTitle = (MainMenuPage)window.Content;
                var ordinary = ScenarioPresentation.LoadScenario(files.DirectoryPath);
                ordinary.GameInfo.Difficulty = DifficultyLevelEnum.Normal;
                ordinary.GameInfo.StartMode(ordinary.GameInfo.Modes.Single());
                Assert.AreEqual(10, ordinary.GameInfo.compositions.Single().HeldUnits);
                var restarted = ReadGame(StartPractice(window, newTitle, files));
                Assert.AreNotSame(game, restarted);
                Assert.AreEqual(10, restarted.compositions.Single().HeldUnits);
                Assert.AreEqual((1880, 1, 1), (restarted.Year, restarted.Month, restarted.Week));
            }
            finally { window.Close(); }
        }

        [STATestMethod]
        public void InvalidPracticePrerequisitesLeaveTitleAvailable()
        {
            using var files = new ScenarioFiles();
            var title = new MainMenuPage();
            var window = OpenTitle(title);
            try
            {
                Invoke(title, "StartTutorial", files.DirectoryPath);
                Pump(window);
                Assert.AreSame(title, window.Content);
                StringAssert.Contains(((TextBlock)title.FindName("ScenarioStatus")).Text, "練習");
            }
            finally { window.Close(); }
        }

        private static ScenarioFiles PracticeFiles()
        {
            var files = new ScenarioFiles();
            files.ReplaceProperty("steamyear:0", "steamyear:1970");
            files.ReplaceProperty("rpm:0", "rpm:160");
            files.ReplaceProperty("linemc:0", "linemc:120");
            files.ReplaceProperty("money:5000", "money:1000000\ncar:練習用機関車,60,5,8,10,3000,5");
            return files;
        }

        private static NavigationWindow OpenTitle(MainMenuPage title)
        {
            var window = new NavigationWindow { ShowsNavigationUI = false };
            Assert.IsTrue(window.Navigate(title));
            Pump(window);
            Assert.AreSame(title, window.Content);
            return window;
        }

        private static GamePage StartPractice(NavigationWindow window, MainMenuPage title, ScenarioFiles files)
        {
            Assert.IsTrue(((Button)title.FindName("Tutorial")).IsEnabled);
            Invoke(title, "StartTutorial", files.DirectoryPath);
            Pump(window);
            Assert.IsInstanceOfType<GamePage>(window.Content);
            return (GamePage)window.Content;
        }

        private static GameInfo ReadGame(GamePage page) => (GameInfo)page.DataContext.GetType()
            .GetProperty("GameInfo", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(page.DataContext)!;

        private static void Confirm(GamePage page)
            => ((Button)page.FindName("PracticeConfirm")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        private static void AssertStep(GamePage page, string step)
            => Assert.AreEqual($"練習 {step} / 4", ((TextBlock)page.FindName("PracticeStep")).Text);
        private static string Status(GamePage page) => ((TextBlock)page.FindName("PracticeStatus")).Text;
        private static void Exit(GamePage page, bool accept) => Invoke(page, "ConfirmExit", (Func<bool>)(() => accept));
        private static void Invoke(object page, string method, params object[] args)
            => page.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, args);
        private static void Pump(DispatcherObject owner) => owner.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
}
