using System.Windows;
using whr_wpf.ViewModel;
using System;

namespace whr_wpf.View.Line
{
	/// <summary>
	/// LineDiagramSettingWindow.xaml の相互作用ロジック
	/// </summary>
	public partial class LineDiagramSettingWindow : Window
	{
		public LineDiagramSettingWindow(Model.Line line, Model.GameInfo gameInfo)
			: this(line, gameInfo, null, null)
		{
		}

		internal LineDiagramSettingWindow(Model.Line line, Model.GameInfo gameInfo,
			Func<string, bool> confirmCapacityUpgrade, Action<string> showCapacityUpgradeError)
		{
			InitializeComponent();
			var vm = new LineDiagramSettingViewModel(gameInfo, line, this, confirmCapacityUpgrade, showCapacityUpgradeError);
			this.DataContext = vm;
		}
	}
}
