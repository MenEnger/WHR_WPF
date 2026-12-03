using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using whr_wpf.Model;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class MultiWeekAdvanceWindowTests
    {
        [STATestMethod]
        public void FinishingTwoWeeksAdvancesTheDateAndShowsTheCompletionResult()
        {
            var game = Game();
            var window = new MultiWeekAdvanceWindow(game);
            ((TextBox)window.FindName("WeekLimitBox")).Text = "2";
            Click((Button)window.FindName("StartButton"));
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.AreEqual(WeekAdvanceStopReason.WeekLimit, window.Advance.StopReason);
            Assert.AreEqual(2, window.Advance.CompletedWeeks);
            Assert.AreEqual((1880, 1, 3), (game.Year, game.Month, game.Week));
            var status = (TextBlock)window.FindName("StatusText");
            StringAssert.Contains(status.Text, "2週完了");
            StringAssert.Contains(status.Text, "指定週数に達しました");
            var close = (Button)window.FindName("CancelButton");
            Assert.IsTrue(close.IsEnabled);
            Assert.AreEqual("閉じる", close.Content);
            var closed = false;
            window.Closed += (_, _) => closed = true;
            Click(close);
            Assert.IsTrue(closed);
        }

        [STATestMethod]
        public void ValidatesInputAndUsesHundredMillionYenUnits()
        {
            var game = Game();
            game.Money = 1000;
            var window = new MultiWeekAdvanceWindow(game);
            var start = (Button)window.FindName("StartButton");
            var week = (TextBox)window.FindName("WeekLimitBox");
            var funds = (TextBox)window.FindName("TargetFundsBox");

            Click(start);
            Assert.IsNull(window.Advance);
            week.Text = "1000";
            Click(start);
            Assert.IsNull(window.Advance);
            week.Clear();
            funds.Text = "9223372036854775807";
            Click(start);
            Assert.IsNull(window.Advance);

            funds.Text = "1";
            Click(start);
            Assert.AreEqual(WeekAdvanceStopReason.TargetFunds, window.Advance.StopReason);
            Assert.AreEqual(0, window.Advance.CompletedWeeks);
            Assert.AreEqual((1, 1000L), (game.Week, game.Money));
        }

        [STATestMethod]
        public void CancelBetweenDispatcherStepsLeavesAnOperableDialog()
        {
            var game = Game();
            var window = new MultiWeekAdvanceWindow(game);
            ((TextBox)window.FindName("WeekLimitBox")).Text = "3";
            var start = (Button)window.FindName("StartButton");
            var cancel = (Button)window.FindName("CancelButton");

            Click(start);
            Assert.IsFalse(start.IsEnabled);
            var advance = window.Advance;
            Click(start);
            Assert.AreSame(advance, window.Advance);
            Click(cancel);
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Assert.AreEqual(WeekAdvanceStopReason.Cancelled, advance.StopReason);
            Assert.AreEqual(0, advance.CompletedWeeks);
            Assert.AreEqual(1, game.Week);
            Assert.IsTrue(cancel.IsEnabled);
            Assert.AreEqual("閉じる", cancel.Content);
        }

        [STATestMethod]
        public void AnUnexpectedWeekErrorLeavesTheResultClosable()
        {
            var game = Game();
            // 不整合な入力で週処理が失敗する状態を作り、UIが自動再試行しないことを確認する。
            game.lines.Add(null!);
            var window = new MultiWeekAdvanceWindow(game);
            ((TextBox)window.FindName("WeekLimitBox")).Text = "3";

            Click((Button)window.FindName("StartButton"));
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            StringAssert.Contains(((TextBlock)window.FindName("StatusText")).Text, "週送り中にエラーが発生しました。");
            Assert.AreEqual(0, window.Advance.CompletedWeeks);
            Assert.AreEqual(1, game.Week);
            var close = (Button)window.FindName("CancelButton");
            Assert.IsTrue(close.IsEnabled);
            Assert.AreEqual("閉じる", close.Content);
        }

        [STATestMethod]
        public void ClosingDuringAdvanceKeepsCompletedWeekAndItsNotice()
        {
            var game = Game();
            game.SelectedMode.goalMoney = 1;
            var window = new MultiWeekAdvanceWindow(game);
            ((TextBox)window.FindName("WeekLimitBox")).Text = "3";
            var status = (TextBlock)window.FindName("StatusText");
            string? progressBeforeClose = null;

            Click((Button)window.FindName("StartButton"));
            // 最初の週を先に処理し、同じ優先度で次の週より先に閉じる操作を渡す。
            window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                progressBeforeClose = status.Text;
                window.Close();
            }));
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            StringAssert.Contains(progressBeforeClose, "1週完了");
            Assert.AreEqual(WeekAdvanceStopReason.Cancelled, window.Advance.StopReason);
            Assert.AreEqual(1, window.Advance.CompletedWeeks);
            Assert.AreEqual(2, game.Week);
            var notices = (TextBox)window.FindName("EventSummary");
            Assert.AreEqual(Visibility.Visible, notices.Visibility);
            StringAssert.Contains(notices.Text, "目標を達成しました。");
            Assert.IsTrue(((Button)window.FindName("CancelButton")).IsEnabled);
            window.Close();
        }

        private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}
