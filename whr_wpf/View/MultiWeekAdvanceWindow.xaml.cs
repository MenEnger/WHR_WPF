using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using whr_wpf.Model;

namespace whr_wpf.View
{
    public partial class MultiWeekAdvanceWindow : Window
    {
        private readonly GameInfo game;
        private bool running;

        public MultiWeekAdvanceWindow(GameInfo game)
        {
            InitializeComponent();
            this.game = game;
        }

        public MultiWeekAdvance Advance { get; private set; }

        private async void Start_Click(object sender, RoutedEventArgs e)
        {
            if (running || Advance != null) return;

            try
            {
                Advance = new MultiWeekAdvance(game, ReadOptions());
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                StatusText.Text = error.Message;
                return;
            }

            running = true;
            StartButton.IsEnabled = false;
            SettingsPanel.IsEnabled = false;
            CancelButton.Content = "中断";
            StatusText.Text = "週送りを実行中です。";
            string errorMessage = null;

            try
            {
                while (!Advance.StopReason.HasValue)
                {
                    // 入力を処理できるように、同じUIスレッドで週と週の間だけ制御を戻す。
                    await Dispatcher.Yield(DispatcherPriority.Background);
                    Advance.AdvanceOneWeek();
                    StatusText.Text = $"{Advance.CompletedWeeks}週完了（{game.Year}年{game.Month}月{game.Week}週目）";
                }
            }
            catch (Exception error)
            {
                errorMessage = $"週送り中にエラーが発生しました。\n{error.Message}";
            }
            finally
            {
                running = false;
            }

            SettingsPanel.Visibility = Visibility.Collapsed;
            StartButton.Visibility = Visibility.Collapsed;
            CancelButton.IsEnabled = true;
            CancelButton.Content = "閉じる";
            StatusText.Text = $"{Advance.CompletedWeeks}週完了。{errorMessage ?? StopMessage(Advance.StopReason.Value)}";
            if (Advance.Events.Count > 0)
            {
                EventSummary.Text = WeeklyEventFormatter.FormatMany(Advance.Events);
                EventSummary.Visibility = Visibility.Visible;
            }
            CancelButton.Focus();
        }

        private WeekAdvanceOptions ReadOptions()
        {
            int? weekLimit = null;
            if (!string.IsNullOrWhiteSpace(WeekLimitBox.Text))
            {
                if (!int.TryParse(WeekLimitBox.Text, out int weeks) || weeks is < 1 or > MultiWeekAdvance.MaximumWeekLimit)
                    throw new FormatException("週数は1〜999週で指定してください。");
                weekLimit = weeks;
            }

            long? targetFunds = null;
            if (!string.IsNullOrWhiteSpace(TargetFundsBox.Text))
            {
                const long unitsPerHundredMillionYen = 1000;
                if (!long.TryParse(TargetFundsBox.Text, out long funds) || funds < 0 || funds > long.MaxValue / unitsPerHundredMillionYen)
                    throw new FormatException("目標資金は入力範囲内の0以上の整数で指定してください。");
                targetFunds = funds * unitsPerHundredMillionYen;
            }

            if (weekLimit == null && targetFunds == null && NewYearBox.IsChecked != true && TechnologyBox.IsChecked != true)
                throw new FormatException("停止条件を1つ以上指定してください。");

            return new WeekAdvanceOptions(weekLimit, targetFunds, NewYearBox.IsChecked == true, TechnologyBox.IsChecked == true);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            if (running)
            {
                Advance.Cancel();
                CancelButton.IsEnabled = false;
                return;
            }

            Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (running)
            {
                Advance.Cancel();
                e.Cancel = true;
            }
            base.OnClosing(e);
        }

        private static string StopMessage(WeekAdvanceStopReason reason) => reason switch
        {
            WeekAdvanceStopReason.TargetFunds => "目標資金に達しました。",
            WeekAdvanceStopReason.WeekLimit => "指定週数に達しました。",
            WeekAdvanceStopReason.NewYear => "年を越しました。",
            WeekAdvanceStopReason.TechnologyDevelopment => "技術開発・改良が完了しました。",
            WeekAdvanceStopReason.Cancelled => "週送りを中断しました。",
            WeekAdvanceStopReason.GameOver => "ゲームの終了条件に達しました。",
            _ => throw new ArgumentOutOfRangeException(nameof(reason)),
        };
    }
}
