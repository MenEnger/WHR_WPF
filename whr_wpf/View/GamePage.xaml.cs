using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
		private GameInfo gameInfo;
		private readonly BitmapImage mapImage;

		public GamePage(GameInfo gameInfo) : this(new ScenarioPresentation(gameInfo))
		{
		}

		public GamePage(ScenarioPresentation presentation)
		{
			var gameInfo = presentation.GameInfo;
			mapImage = presentation.MapImage;
			InitializeComponent();

			this.gameInfo = gameInfo;
			this.DataContext = new GamePageViewModel(gameInfo, this);
			Loaded += (s, e) => { DrawMap(); };
			Loaded += ShowModeMessageAsync;
		}

		private void ShowModeMessageAsync(object sender, EventArgs e)
		{
			Task.Run(() =>
			{
				MessageBox.Show(gameInfo.SelectedMode.Message);
			});
		}

		private void MapContextMenu_Opening(object sender, ContextMenuEventArgs e)
		{
			// キーボードから開く場合はマップ共通の項目だけを表示する。
			var target = e.CursorLeft == -1 ? null : FindMapTarget(e.OriginalSource as DependencyObject);
			MapLineInfo.CommandParameter = target as Model.Line;
			MapTownInfo.CommandParameter = target as Station;
			MapLineInfo.Visibility = target is Model.Line ? Visibility.Visible : Visibility.Collapsed;
			MapTownInfo.Visibility = target is Station ? Visibility.Visible : Visibility.Collapsed;
			MapTargetSeparator.Visibility = target != null ? Visibility.Visible : Visibility.Collapsed;
		}

		private object FindMapTarget(DependencyObject source)
		{
			for (var element = source; element != null && element != DispGrid;)
			{
				// 駅名の文字の DataContext は表示文字列の場合があるため、親もたどる。
				if (element is FrameworkElement { DataContext: Station or Model.Line } target)
					return target.DataContext;
				element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
			}
			return null;
		}

		//ゲーム画面の描画
		public void DrawMap()
		{
			StationMarkerCanvas.Children.Clear();

			var info = gameInfo;

			//地図
			MapCanvas.Background = new ImageBrush(mapImage);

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
			foreach (Station station in info.stations)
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
					var window = new TownWindow(vm, gameInfo);
					window.ShowDialog();
				};
				StationMarkerCanvas.Children.Add(ellipse);

			}
		}
	}

}
