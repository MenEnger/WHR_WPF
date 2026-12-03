using System.Windows;
using whr_wpf.ViewModel;
using System;

namespace whr_wpf.View.Line
{
	/// <summary>
	/// KeitoDiagramSettingWindow.xaml の相互作用ロジック
	/// </summary>
	public partial class KeitoDiagramSettingWindow : Window
	{
		public KeitoDiagramSettingWindow(Model.KeitoDiagram keitoDiagram, Model.GameInfo gameInfo)
			: this(keitoDiagram, gameInfo, null, null)
		{
		}

		internal KeitoDiagramSettingWindow(Model.KeitoDiagram keitoDiagram, Model.GameInfo gameInfo,
			Func<string, bool> confirmCapacityUpgrade, Action<string> showCapacityUpgradeError)
		{
			InitializeComponent();
			var vm = new KeitoDiagramSettingViewModel(gameInfo, keitoDiagram, this, confirmCapacityUpgrade, showCapacityUpgradeError);
			this.DataContext = vm;
		}
	}
}
