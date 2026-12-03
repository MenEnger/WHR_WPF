using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using whr_wpf.Model;
using whr_wpf.Util;
using whr_wpf.View;
using whr_wpf.View.Info;
using whr_wpf.View.Line;
using whr_wpf.View.Technology;
using whr_wpf.View.Vehicle;

namespace whr_wpf.ViewModel
{
	/// <summary>
	/// ゲームページVM
	/// </summary>
	class GamePageViewModel : ViewModelBase, IDisposable
	{
		IDisposable listener;

		private GameInfo GameInfo { get; set; }
		private GamePage page;
		private readonly Action<GameOverFailure> handleGameOver;
		public ICommand KeitoDaiya { get; set; }
		public ICommand AdvanceWeeks { get; }
		public ICommand NextWeek { get; set; }
		public ICommand NextMonth { get; set; }
		public ICommand Line { get; set; }
		public ICommand SemiautomaticService { get; }
		public ICommand AutomaticService { get; }
		public ICommand TechDevelop { get; set; }
		public ICommand Vehicle { get; set; }
		public ICommand LineFinancialOverview { get; }
		public ICommand InfoDiag { get; set; }
		public ICommand Save { get; set; }
		public ICommand Exit { get; set; }

		public ICommand LineInfo { get; set; }
		public ICommand Town { get; set; }

		public ObservableCollection<Line> Lines { get; set; }
		public ObservableCollection<Station> Stations { get; set; }

		private bool showStationNames = true;
		public bool ShowStationNames
		{
			get => showStationNames;
			set
			{
				if (showStationNames == value) return;
				showStationNames = value;
				OnPropertyChanged(nameof(ShowStationNames));
			}
		}

		private int mapNumber = 1;
		private InfoPosiEnum InfoPosition => GameInfo.MapInfoPositions.Length >= mapNumber
			? GameInfo.MapInfoPositions[mapNumber - 1] : GameInfo.InfoPosi;
		public HorizontalAlignment InfoPosiX
			=> InfoPosition == InfoPosiEnum.TopLeft || InfoPosition == InfoPosiEnum.BottomLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
		public VerticalAlignment InfoPosiY
			=> InfoPosition == InfoPosiEnum.TopLeft || InfoPosition == InfoPosiEnum.TopRight ? VerticalAlignment.Top : VerticalAlignment.Bottom;
		public string Date => $"{GameInfo.Year}年{GameInfo.Month}月{GameInfo.Week}週目";
		public string Money => $"所持金   {MoneyDisplayFormatter.Format(GameInfo.Money)}";
		public Brush MoneyColor => GameInfo.Money >= 0 ? Brushes.White : Brushes.Red;
		public string Income => $"前週収入   {MoneyDisplayFormatter.Format(GameInfo.income)}";
		public string Outlay => $"前週支出   {MoneyDisplayFormatter.Format(GameInfo.outlay)}";
		public string Benefit => $"収支合計   {MoneyDisplayFormatter.Format(GameInfo.income - GameInfo.outlay)}";
		public Brush BenefitColor => GameInfo.income - GameInfo.outlay >= 0 ? Brushes.White : Brushes.Red;


		private void PropertyChangedInGameInfo(object sender, PropertyChangedEventArgs e)
		{
			switch (e.PropertyName)
			{
				case nameof(GameInfo.Money):
					OnPropertyChanged(nameof(Money));
					OnPropertyChanged(nameof(MoneyColor));
					break;
				case nameof(GameInfo.Year):
				case nameof(GameInfo.Month):
				case nameof(GameInfo.Week):
					OnPropertyChanged(nameof(Date));
					break;
				case nameof(GameInfo.income):
					OnPropertyChanged(nameof(Income));
					OnPropertyChanged(nameof(Benefit));
					OnPropertyChanged(nameof(BenefitColor));
					break;
				case nameof(GameInfo.outlay):
					OnPropertyChanged(nameof(Outlay));
					OnPropertyChanged(nameof(Benefit));
					OnPropertyChanged(nameof(BenefitColor));
					break;
			}
		}

		bool inProcessing = false;

		public GamePageViewModel(GameInfo gameInfo, GamePage page)
			: this(gameInfo, page, ShowGameOver)
		{
		}

		public GamePageViewModel(GameInfo gameInfo, GamePage page, Action<GameOverFailure> handleGameOver)
		{
			this.GameInfo = gameInfo;
			this.page = page;
			this.handleGameOver = handleGameOver;

			KeitoDaiya = new KeitoDaiyaCommand(this);
			AdvanceWeeks = new AdvanceWeeksCommand(this);
			NextWeek = new NextWeekCommand(this);
			NextMonth = new NextMonthCommand(this);
			Line = new LineCommand(this);
			SemiautomaticService = new ServicePlanCommand(this, automatic: false);
			AutomaticService = new ServicePlanCommand(this, automatic: true);
			TechDevelop = new TechDevCommand(this);
			Vehicle = new VehicleCommand(this);
			LineFinancialOverview = new LineFinancialOverviewCommand(this);
			InfoDiag = new InfoDiagCommand(this);
			Save = new SaveCommand(this);
			Exit = new ExitCommand(this);

			LineInfo = new LineInfoCommand(this);
			Town = new TownCommand(this);

			listener = new PropertyChangedEventListener(this.GameInfo, PropertyChangedInGameInfo);

			Lines = new ObservableCollection<Line>(gameInfo.lines);
			Stations = new ObservableCollection<Station>(gameInfo.stations);
		}

		internal void ShowMap(int number)
		{
			mapNumber = number;
			Stations.Clear();
			foreach (var station in GameInfo.stations.Where(station => station.MapNumber == 0 || station.MapNumber == number))
				Stations.Add(station);
			Lines.Clear();
			foreach (var line in GameInfo.lines.Where(line => line.Start.MapNumber == line.End.MapNumber
				&& (line.Start.MapNumber == 0 || line.Start.MapNumber == number)))
				Lines.Add(line);
			OnPropertyChanged(nameof(InfoPosiX));
			OnPropertyChanged(nameof(InfoPosiY));
		}

		public void Dispose()
		{
			listener?.Dispose();
		}

		private void DoNextWeek()
		{
			try
			{
				List<GameEvent> events = GameInfo.NextWeek();
				if (events.Count > 0)
				{
					MessageBox.Show(WeeklyEventFormatter.FormatMany(events));
				}
			}
			catch (GameOverException e)
			{
				handleGameOver(e.Failure);
			}
		}

		private void DoNextMonth()
		{
			List<GameEvent> events = new List<GameEvent>();
			try
			{
				for (int i = 0; i < 4; i++)
				{
					events.AddRange(GameInfo.NextWeek());
					InvokeAllNotify();
				}
				if (events.Count > 0)
				{
					MessageBox.Show(WeeklyEventFormatter.FormatMany(events));
				}
			}
			catch (GameOverException e)
			{
				handleGameOver(e.Failure);
			}
		}

		private static void ShowGameOver(GameOverFailure failure)
		{
			MessageBox.Show(GameFailureFormatter.Format(failure), "ゲームオーバー", MessageBoxButton.OK, MessageBoxImage.Information);
			ApplicationUtil.ForceExit();
		}

		//上部メニューで使うコマンド

		class KeitoDaiyaCommand : CommandBase
		{
			GamePageViewModel vm;
			public KeitoDaiyaCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing && vm.GameInfo.diagrams.Count > 0;
			public override void Execute(object parameter)
			{
				if (!CanExecute(parameter)) return;
				var page = new DiagramInfoPage(vm.GameInfo.lastSeenKeito ?? vm.GameInfo.diagrams[0], vm.GameInfo);
				var window = new ToolWindow(page);
				window.ShowDialog();
			}
		}

		private sealed class ServicePlanCommand(GamePageViewModel vm, bool automatic) : CommandBase
		{
			public override bool CanExecute(object parameter) => !vm.inProcessing && vm.GameInfo.lines.Any(line => line.IsExist);

			public override void Execute(object parameter)
			{
				if (!CanExecute(parameter)) return;
				new ServicePlanWindow(vm.GameInfo, automatic) { Owner = Window.GetWindow(vm.page) }.ShowDialog();
			}
		}

		class AdvanceWeeksCommand : CommandBase
		{
			private readonly GamePageViewModel vm;
			public AdvanceWeeksCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;

			public override void Execute(object parameter)
			{
				if (!CanExecute(parameter)) return;
				var window = new MultiWeekAdvanceWindow(vm.GameInfo);
				vm.inProcessing = true;
				try
				{
					window.ShowDialog();
				}
				finally
				{
					vm.inProcessing = false;
					vm.InvokeAllNotify();
				}

				if (window.Advance?.Failure is GameOverFailure failure) vm.handleGameOver(failure);
			}
		}

		class NextWeekCommand : CommandBase
		{
			GamePageViewModel vm;
			public NextWeekCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;

			public override void Execute(object parameter)
			{
				vm.inProcessing = true;
				vm.InvokeAllNotify();
				vm.DoNextWeek();
				vm.inProcessing = false;
				vm.InvokeAllNotify();
			}
		}

		class NextMonthCommand : CommandBase
		{
			GamePageViewModel vm;
			public NextMonthCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;

			public override void Execute(object parameter)
			{
				vm.inProcessing = true;
				vm.InvokeAllNotify();
				vm.DoNextMonth();
				vm.inProcessing = false;
				vm.InvokeAllNotify();
			}
		}

		class LineCommand : CommandBase
		{
			GamePageViewModel viewModel;
			public LineCommand(GamePageViewModel vm) => this.viewModel = vm;
			public override bool CanExecute(object parameter) => !viewModel.inProcessing && viewModel.GameInfo.lines.Count > 0;
			public override void Execute(object parameter)
			{
				if (!CanExecute(parameter)) return;
				var page = new LineInfoPage(viewModel.GameInfo.lastSeenLine ?? viewModel.GameInfo.lines[0], viewModel.GameInfo);
				var window = new ToolWindow(page);
				window.ShowDialog();
			}
		}

		class TechDevCommand : CommandBase
		{
			GamePageViewModel vm;
			public TechDevCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter)
			{
				var window = new TechnologyDevelopWindow(vm.GameInfo);
				if (vm.page.IsTutorial) window.ShowDialog();
				else window.Show();
			}
		}

		class VehicleCommand : CommandBase
		{
			GamePageViewModel vm;
			public VehicleCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter) => new VehicleActionListWindow(vm.GameInfo).ShowDialog();
		}

		class InfoDiagCommand : CommandBase
		{
			GamePageViewModel vm;
			public InfoDiagCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter) => new InfoWindow(vm.GameInfo).ShowDialog();
		}

		class LineFinancialOverviewCommand : CommandBase
		{
			private readonly GamePageViewModel vm;
			public LineFinancialOverviewCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter)
			{
				var window = new LineFinancialOverviewWindow(vm.GameInfo.lines, line => vm.LineInfo.Execute(line));
				window.ShowDialog();
			}
		}

		class SaveCommand : CommandBase
		{
			GamePageViewModel vm;
			public SaveCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing && !vm.page.IsTutorial;
			public override void Execute(object parameter) => vm.page.SaveGame(vm.ShowStationNames);
		}

		class ExitCommand : CommandBase
		{
			GamePageViewModel vm;
			public ExitCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter) => vm.page.ConfirmExit();
		}

		//canvas内要素で使うコマンド

		class LineInfoCommand : CommandBase
		{
			GamePageViewModel vm;
			public LineInfoCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter)
			{
				var page = new LineInfoPage((Line)parameter, vm.GameInfo);
				var window = new ToolWindow(page);

				window.ShowDialog();
			}
		}

		class TownCommand : CommandBase
		{
			GamePageViewModel vm;
			public TownCommand(GamePageViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => !vm.inProcessing;
			public override void Execute(object parameter)
			{
				var vm = new TownViewModel((Station)parameter);
				var window = new TownWindow(vm, this.vm.GameInfo);
				window.ShowDialog();
			}
		}
	}
}
