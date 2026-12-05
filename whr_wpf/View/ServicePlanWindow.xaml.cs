using System;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using whr_wpf.Model;

namespace whr_wpf.View
{
    internal partial class ServicePlanWindow : Window
    {
        private readonly GameInfo game;
        private readonly ServiceRow[] rows;
        private readonly bool automatic;
        private ServicePlanQuote quote;

        internal ServicePlanWindow(GameInfo game) : this(game, false) { }

        internal ServicePlanWindow(GameInfo game, bool automatic)
        {
            this.game = game;
            this.automatic = automatic;
            rows = automatic ? [] : game.diagrams.Where(item => item.route is { Count: > 0 } && item.IsExist)
                .Select(item => new ServiceRow(item)).Concat(game.lines.Where(item => item.IsExist)
                    .Select(item => new ServiceRow(item))).ToArray();
            InitializeComponent();
            if (automatic)
            {
                Title = "自動ダイヤ設定";
                BackButton.Content = "見積もりをやり直す";
                PreviewAutomatically();
                return;
            }
            Compositions.ItemsSource = game.compositions;
            Targets.ItemsSource = rows;
            Targets.SelectedIndex = 0;
            TargetEditor.IsEnabled = rows.Length > 0;
            PreviewButton.IsEnabled = false;
        }

        private ServicePlanChange[] Changes => rows.Select(row => row.Draft).OfType<ServicePlanChange>().ToArray();
        private ServiceRow Selected => Targets.SelectedItem as ServiceRow;

        private void TargetChanged(object sender, SelectionChangedEventArgs e) => UpdateEditor();

        private void UpdateEditor()
        {
            if (Selected is not { } row) return;
            Compositions.SelectedItem = row.Draft?.Composition ?? row.CurrentComposition ?? game.compositions.FirstOrDefault();
            Frequency.Text = (row.Draft?.RunningPerDay ?? row.CurrentFrequency).ToString();
            CurrentService.Text = $"{row.Title}\n現在 {row.CurrentFrequency}本/日";
            Feedback.Text = string.Empty;
        }

        private void Recommend_Click(object sender, RoutedEventArgs e) => WithFeedback(() =>
        {
            if (Selected is not { } row || Compositions.SelectedItem is not IComposition composition)
            {
                Feedback.Text = "編成を選択してください。";
                return;
            }
            int? suggested = row.Line is not null
                ? game.RecommendServiceFrequency(row.Line, composition, Changes)
                : game.RecommendServiceFrequency(row.Through, composition, Changes);
            if (suggested is int frequency) Frequency.Text = frequency.ToString();
            else Feedback.Text = "この運行を増やさなくても予想需要を満たせます。";
        });

        private void SetService_Click(object sender, RoutedEventArgs e)
        {
            if (Selected is not { } row) return;
            if (Compositions.SelectedItem is not IComposition composition
                || !int.TryParse(Frequency.Text, out var frequency) || frequency <= 0)
            {
                Feedback.Text = "編成を選び、運行本数を1本以上で入力してください。";
                return;
            }
            SetDraft(row, row.Line is not null ? new(row.Line, composition, frequency)
                : new(row.Through, composition, frequency));
        }

        private void Suspend_Click(object sender, RoutedEventArgs e)
        {
            if (Selected is { } row)
                SetDraft(row, row.Line is not null ? ServicePlanChange.Suspend(row.Line) : ServicePlanChange.Suspend(row.Through));
        }

        private void Keep_Click(object sender, RoutedEventArgs e)
        {
            if (Selected is { } row)
                SetDraft(row, null);
        }

        private void SetDraft(ServiceRow row, ServicePlanChange draft)
        {
            row.Draft = draft;
            quote = null;
            PreviewButton.IsEnabled = rows.Any(item => item.Draft is not null);
            UpdateEditor();
        }

        private void Preview_Click(object sender, RoutedEventArgs e) => WithFeedback(() =>
        {
            var changes = Changes;
            if (changes.Length == 0) return;
            ShowReview(game.PreviewServicePlan(changes));
        });

        private void PreviewAutomatically()
        {
            quote = null;
            Summary.Text = string.Empty;
            ApplyButton.IsEnabled = false;
            Editor.Visibility = Visibility.Collapsed;
            Review.Visibility = Visibility.Visible;
            WithFeedback(() => ShowReview(game.PreviewAutomaticServicePlan()));
        }

        private void ShowReview(ServicePlanQuote plan)
        {
            quote = plan;
            Summary.Text = FormatSummary(plan);
            Editor.Visibility = Visibility.Collapsed;
            Review.Visibility = Visibility.Visible;
            ApplyButton.IsEnabled = plan.Assignments.Length > 0;
            if (!ApplyButton.IsEnabled) Feedback.Text = "切り替える運行はありません。";
            ApplyButton.Focus();
        }

        private void Apply_Click(object sender, RoutedEventArgs e) => WithFeedback(() =>
        {
            if (quote is null) return;
            game.ApplyServicePlan(quote);
            Close();
        });

        private void Back_Click(object sender, RoutedEventArgs e)
        {
            if (automatic)
            {
                PreviewAutomatically();
                return;
            }
            quote = null;
            Review.Visibility = Visibility.Collapsed;
            Editor.Visibility = Visibility.Visible;
            Feedback.Text = string.Empty;
            PreviewButton.Focus();
        }

        private void WithFeedback(Action action)
        {
            Feedback.Text = string.Empty;
            try { action(); }
            catch (MoneyShortException error) { Feedback.Text = GameFailureFormatter.Format(error.Failure); }
            catch (CompositionNotAppliedException error) { Feedback.Text = CompositionCompatibilityFormatter.Format(error.Failure); }
            catch (ServiceSettingRejectedException error)
            {
                Feedback.Text = $"{error.Failure.TargetName}　{ServiceSettingFailureFormatter.Format(error.Failure)}";
            }
            catch (OverflowException) { Feedback.Text = "費用または編成数が計算できる範囲を超えています。"; }
            catch (InvalidOperationException error) { Feedback.Text = error.Message; }
            catch (ArgumentException error) { Feedback.Text = error.Message; }
        }

        private static string FormatSummary(ServicePlanQuote plan)
        {
            var text = new StringBuilder($"追加購入の総費用　{MoneyDisplayFormatter.FormatPurchaseCost(plan.Cost)}\n");
            foreach (var purchase in plan.Purchases)
                text.AppendLine($"{purchase.Composition.Name}　{purchase.Quantity}編成　{MoneyDisplayFormatter.FormatPurchaseCost(purchase.Cost)}");

            if (plan.SkippedThroughServices.Length > 0)
            {
                text.AppendLine().AppendLine("経路全体に合う編成候補がないため、次の系統は変更しません。");
                foreach (var item in plan.SkippedThroughServices)
                    text.AppendLine($"系統　{item.TargetName}");
            }

            var suspended = plan.Assignments.Where(assignment => assignment.Change.Composition is null).ToArray();
            if (suspended.Length > 0)
            {
                text.AppendLine().AppendLine($"警告　運休にする運行（{suspended.Length}件）");
                foreach (var item in suspended)
                    text.AppendLine($"{TitleFor(item.Change.Line, item.Name)}　{item.PreviousTrips}本/日 → 0本/日");
            }

            var scheduled = plan.Assignments.Where(assignment => assignment.Change.Composition is not null).ToArray();
            if (scheduled.Length > 0)
            {
                text.AppendLine().AppendLine("切り替える運行");
                foreach (var item in scheduled)
                    text.AppendLine($"{TitleFor(item.Change.Line, item.Name)}　{item.PreviousTrips} → {item.Change.RunningPerDay}本/日　{item.Change.Composition.Name} {item.RequiredUnits}編成");
            }
            return text.ToString();
        }

        private static string TitleFor(Model.Line line, string name) => line is null ? $"系統　{name}" : $"直接　{name}";

        private sealed class ServiceRow : INotifyPropertyChanged
        {
            private ServicePlanChange draft;

            internal ServiceRow(Model.Line line) => Line = line;
            internal ServiceRow(KeitoDiagram through) => Through = through;
            internal Model.Line Line { get; }
            internal KeitoDiagram Through { get; }
            internal IComposition CurrentComposition => Line is not null ? Line.useComposition : Through.useComposition;
            internal int CurrentFrequency => Line is not null ? Line.runningPerDay : Through.runningPerDay;
            internal string Title => TitleFor(Line, Line is not null ? Line.Name : Through.Name);

            public string Caption => Draft is null ? Title : Draft.Composition is null ? $"{Title}　運休予定"
                : $"{Title}　{Draft.RunningPerDay}本/日に変更";

            internal ServicePlanChange Draft
            {
                get => draft;
                set
                {
                    draft = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
                }
            }

            public event PropertyChangedEventHandler PropertyChanged;
        }
    }
}
