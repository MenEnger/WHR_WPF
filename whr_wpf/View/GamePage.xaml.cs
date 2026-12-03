using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Shapes;
using whr_wpf.Model;
using whr_wpf.ViewModel;
using whr_wpf.View;

namespace whr_wpf
{
	/// <summary>
	/// GamePage.xaml の相互作用ロジック
	/// </summary>
	public partial class GamePage : Page
	{
		private readonly ScenarioPresentation presentation;
		private readonly Func<string> chooseSaveFile;
		private readonly Action<Exception> reportSaveError;
		private readonly TutorialGuide tutorial;
		private int mapNumber;
		internal bool IsTutorial => tutorial != null;

		public GamePage(GameInfo gameInfo) : this(new ScenarioPresentation(gameInfo))
		{
		}

		public GamePage(ScenarioPresentation presentation) : this(presentation, showStationNames: true, showModeMessage: true)
		{
		}

		internal GamePage(ScenarioPresentation presentation, bool showStationNames, bool showModeMessage,
			Func<string> chooseSaveFile = null, Action<Exception> reportSaveError = null)
			: this(presentation, showStationNames, showModeMessage, chooseSaveFile, reportSaveError, null)
		{
		}

		internal GamePage(ScenarioPresentation presentation, TutorialGuide tutorial)
			: this(presentation, true, false, null, null, tutorial)
		{
		}

		private GamePage(ScenarioPresentation presentation, bool showStationNames, bool showModeMessage,
			Func<string> chooseSaveFile, Action<Exception> reportSaveError, TutorialGuide tutorial)
		{
			InitializeComponent();
			this.presentation = presentation;
			this.tutorial = tutorial;
			this.chooseSaveFile = chooseSaveFile ?? (() => GameSavePresentation.ChooseSavePath(Window.GetWindow(this)));
			this.reportSaveError = reportSaveError ?? (error => GameSavePresentation.ShowError(Window.GetWindow(this), "セーブエラー", error));
			var viewModel = IsTutorial
				? new GamePageViewModel(presentation.GameInfo, this, EndTutorialAfterGameOver)
				: new GamePageViewModel(presentation.GameInfo, this);
			viewModel.ShowStationNames = showStationNames;
			DataContext = viewModel;
			mapNumber = presentation.InitialMapNumber;
			if (presentation.MapImages.Count > 1)
			{
				PreviousMap.IsEnabled = NextMap.IsEnabled = true;
				MapNumberLabel.Visibility = Visibility.Visible;
				UpdateMapView();
			}
			Loaded += (s, e) => { DrawMap(); };
			if (showModeMessage) Loaded += ShowModeMessageAsync;
			if (IsTutorial)
			{
				PracticeGuide.Visibility = Visibility.Visible;
				ShowPracticeStep();
			}
		}

		private void PreviousMap_Click(object sender, RoutedEventArgs e) => ChangeMap(-1);
		private void NextMap_Click(object sender, RoutedEventArgs e) => ChangeMap(1);

		private void ChangeMap(int offset)
		{
			int count = presentation.MapImages.Count;
			if (count < 2) return;
			mapNumber = (mapNumber - 1 + offset + count) % count + 1;
			UpdateMapView();
			DrawMap();
		}

		private void UpdateMapView()
		{
			((GamePageViewModel)DataContext).ShowMap(mapNumber);
			MapNumberLabel.Text = $"{mapNumber}/{presentation.MapImages.Count}";
			System.Windows.Automation.AutomationProperties.SetName(MapNumberLabel,
				$"全{presentation.MapImages.Count}枚中のマップ{mapNumber}");
		}

		private void ShowPracticeStep()
		{
			PracticeStep.Text = tutorial.IsComplete ? "練習完了" : $"練習 {tutorial.Step + 1} / 4";
			PracticeInstructions.Text = tutorial.Instructions;
			PracticeConfirm.Visibility = tutorial.IsComplete ? Visibility.Collapsed : Visibility.Visible;
			PracticeStatus.Text = string.Empty;
		}

		private void PracticeConfirm_Click(object sender, RoutedEventArgs e)
		{
			if (tutorial.ConfirmStep()) ShowPracticeStep();
			else PracticeStatus.Text = "操作結果を確認できませんでした。上の手順を確認してください。";
		}

		internal void ConfirmExit(Func<bool> confirmTutorialExit = null)
		{
			if (!IsTutorial)
			{
				ApplicationUtil.Exit(presentation.GameInfo);
				return;
			}
			confirmTutorialExit ??= () => MessageBox.Show("練習を終了してタイトルに戻りますか？", "練習の終了",
				MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
			if (confirmTutorialExit())
			{
				ReturnFromTutorial();
			}
		}

		private void EndTutorialAfterGameOver(GameOverFailure failure)
		{
			MessageBox.Show(GameFailureFormatter.Format(failure), "練習の終了", MessageBoxButton.OK, MessageBoxImage.Information);
			ReturnFromTutorial();
		}

		private void ReturnFromTutorial() => NavigateWithoutHistory(NavigationService, new MainMenuPage());

		internal static void NavigateWithoutHistory(NavigationService navigation, Page target)
		{
			// 遷移が完了してから履歴を除き、ショートカットでも古い練習画面に戻れないようにする。
			void ForgetPreviousPages(object sender, NavigationEventArgs args)
			{
				navigation.Navigated -= ForgetPreviousPages;
				while (navigation.RemoveBackEntry() != null) { }
			}
			navigation.Navigated += ForgetPreviousPages;
			if (!navigation.Navigate(target)) navigation.Navigated -= ForgetPreviousPages;
		}

		private void ShowModeMessageAsync(object sender, EventArgs e)
		{
			Task.Run(() =>
			{
				MessageBox.Show(presentation.GameInfo.SelectedMode.Message);
			});
		}

		internal void SaveGame(bool showStationNames)
		{
			if (IsTutorial) return;
			try
			{
				string path = chooseSaveFile();
				if (path != null) GameSavePresentation.Write(path, presentation, mapNumber, showStationNames);
			}
			catch (Exception error) when (GameSavePresentation.IsFileOperationFailure(error))
			{
				reportSaveError(error);
			}
		}

		private void MapContextMenu_Opening(object sender, ContextMenuEventArgs e)
		{
			object target = null;
			// キーボードはゲーム画面全体から受け付け、マウスは地図上だけで受け付ける。
			if ((e.CursorLeft != -1 || e.CursorTop != -1)
				&& !TryFindMapTarget(e.OriginalSource as DependencyObject, out target))
			{
				e.Handled = true;
				return;
			}
			MapLineInfo.CommandParameter = target as Model.Line;
			MapTownInfo.CommandParameter = target as Station;
			MapLineInfo.Visibility = target is Model.Line ? Visibility.Visible : Visibility.Collapsed;
			MapTownInfo.Visibility = target is Station ? Visibility.Visible : Visibility.Collapsed;
			MapTargetSeparator.Visibility = target != null ? Visibility.Visible : Visibility.Collapsed;
		}

		private bool TryFindMapTarget(DependencyObject source, out object target)
		{
			target = null;
			for (var element = source; element != null;)
			{
				if (element == DispGrid) return true;
				// 駅名の文字の DataContext は表示文字列の場合があるため、親もたどる。
				if (target == null && element is FrameworkElement { DataContext: Station or Model.Line } mapElement)
					target = mapElement.DataContext;
				element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
			}
			return false;
		}

		//ゲーム画面の描画
		public void DrawMap()
		{
			StationMarkerCanvas.Children.Clear();

			//地図
			MapCanvas.Background = new ImageBrush(presentation.MapImages.Count == 0 ? null : presentation.MapImages[mapNumber - 1]);

			////路線
			//foreach (Model.Line lineRail in info.lines)
			//{
			//	var lineShape = new System.Windows.Shapes.Line();
			//	lineShape.X1 = lineRail.start.X;
			//	lineShape.Y1 = lineRail.start.Y;
			//	lineShape.X2 = lineRail.end.X;
			//	lineShape.Y2 = lineRail.end.Y;
			//	lineShape.Stroke = Brushes.White;
			//	lineShape.StrokeThickness = 1;
			//	lineShape.MouseLeftButtonDown += (sender, e) =>
			//	{
			//		var page = new LineInfoPage(lineRail);
			//		var window = new ToolWindow(page);

			//		window.ShowDialog();
			//	};
			//	MapCanvas.Children.Add(lineShape);
			//}

			// 駅記号を路線の手前に描き、駅名が非表示でも端点から都市情報を開けるようにする。
			foreach (Station station in ((GamePageViewModel)DataContext).Stations)
			{
				var ellipse = new Ellipse();
				ellipse.DataContext = station;
				ellipse.Width = (int)station.Size / 4 * 1.5;
				ellipse.Height = (int)station.Size / 4 * 1.5;
				ellipse.Margin = new Thickness(station.X, station.Y, 0, 0);
				ellipse.Stroke = Brushes.Black;
				ellipse.Fill = Brushes.White;
				ellipse.RenderTransform = new TranslateTransform(-ellipse.Width / 2, -ellipse.Height / 2);
				ellipse.MouseLeftButtonDown += (sender, e) =>
				{
					var vm = new TownViewModel(station);
					var window = new TownWindow(vm, presentation.GameInfo);
					window.ShowDialog();
				};
				StationMarkerCanvas.Children.Add(ellipse);

			}
		}
	}

}
