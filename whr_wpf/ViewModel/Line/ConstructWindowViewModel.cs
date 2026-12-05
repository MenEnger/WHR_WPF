using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Windows;
using System.Windows.Input;
using System.Linq;
using whr_wpf.Model;
using whr_wpf.View;
using whr_wpf.Util;
using whr_wpf.ViewModel.Component;

namespace whr_wpf.ViewModel
{

	public partial class ConstructWindowViewModel : ViewModelBase
	{
		//選択肢の内容
		public static List<LaneNumViewModel> LaneSuList => new List<LaneNumViewModel>
		{
			new LaneNumViewModel { Caption = "単線", LaneSu = 1 },
			new LaneNumViewModel { Caption = "複線", LaneSu = 2 },
			new LaneNumViewModel { Caption = "複々線", LaneSu = 4 }
		};
		public static List<RailTypeViewModel> RailTypeList => new List<RailTypeViewModel>
		{
			new RailTypeViewModel
			{
				Caption = "非電化狭軌",
				IsElectrified = false,
				RailGauge = Model.RailGaugeEnum.Narrow,
				RailType = Model.RailTypeEnum.Iron
			},
			new RailTypeViewModel
			{
				Caption = "非電化標準軌",
				IsElectrified = false,
				RailGauge = Model.RailGaugeEnum.Regular,
				RailType = Model.RailTypeEnum.Iron
			},
			new RailTypeViewModel
			{
				Caption = "電化狭軌",
				IsElectrified = true,
				RailGauge = Model.RailGaugeEnum.Narrow,
				RailType = Model.RailTypeEnum.Iron
			},
			new RailTypeViewModel
			{
				Caption = "電化標準軌",
				IsElectrified = true,
				RailGauge = Model.RailGaugeEnum.Regular,
				RailType = Model.RailTypeEnum.Iron
			},
			new RailTypeViewModel
			{
				Caption = "リニアレール",
				IsElectrified = true,
				RailType = Model.RailTypeEnum.LinearMotor
			},
		};
		public static List<TaihiViewComponent> TaihiList
		{
			get
			{
				return TaihiViewComponent.CreateViewList();
			}
		}

		//プロパティ
		public ICommand SpeedUp { get; set; }
		public ICommand SpeedDown { get; set; }
		public ICommand Kettei { get; set; }
		public ICommand Cancel { get; set; }

		private GameInfo gameInfo;
		public ConstructWindow Window { get; set; }

		private int _bestSpeed = 120;
		private LaneNumViewModel laneSu;
		private RailTypeViewModel railType;
		private TaihiViewComponent taihisen;

		public int BestSpeed
		{
			get { return _bestSpeed; }
			set
			{
				if (value < Line.MinSpeedOfLine)
				{
					MessageBox.Show($"{Line.MinSpeedOfLine}km/h以上のスピードを指定してください");
					return;
				}
				if (railType.RailType == RailTypeEnum.Iron && railType.RailGauge == RailGaugeEnum.Narrow && value > Line.MaxSpeedNarrowGauge)
				{
					MessageBox.Show($"狭軌で出せる速度は{Line.MaxSpeedNarrowGauge}km/h以内です");
					return;
				}
				if (railType.RailType == RailTypeEnum.Iron && value > Line.MaxSpeedRegularGauge)
				{
					MessageBox.Show($"鉄軌道で出せる速度は{Line.MaxSpeedRegularGauge}km/h以内です");
					return;
				}
				if (railType.RailType == RailTypeEnum.LinearMotor && value > Line.MaxSpeedLinear)
				{
					MessageBox.Show($"リニア軌道で出せる速度は{Line.MaxSpeedLinear}km/h以内です");
					return;
				}

				_bestSpeed = value;
				this.OnPropertyChanged(nameof(BestSpeed));
				this.OnPropertyChanged(nameof(EstimatedCost));
			}
		}

		public LaneNumViewModel LaneSu
		{
			get => laneSu; set
			{
				laneSu = value;
				this.OnPropertyChanged(nameof(LaneSu));
				this.OnPropertyChanged(nameof(EstimatedCost));
			}
		}
		public RailTypeViewModel RailType
		{
			get => railType;
			set
			{
				railType = value;
				this.OnPropertyChanged(nameof(RailType));
				this.OnPropertyChanged(nameof(EstimatedCost));
			}
		}
		public TaihiViewComponent Taihisen
		{
			get => taihisen; set
			{
				taihisen = value;
				this.OnPropertyChanged(nameof(Taihisen));
				this.OnPropertyChanged(nameof(EstimatedCost));
			}
		}
		public string EstimatedCost
		{
			get
			{
				return $"見積もり {MoneyDisplayFormatter.Format(CalcCost())}";
			}
		}

		public Line Line { get; set; }
		public string ConstructionTitle => Line.IsSuspended ? "休止路線の再建" : "路線建造";

		public long CalcCost()
		{
			if (LaneSu is null) { return 0; }
			return Line.CalcConstructCost(BestSpeed,
									LaneSu.LaneSu,
									RailType.RailType,
									RailType.RailGauge,
									RailType.IsElectrified,
									Taihisen.Enum,
									gameInfo);
		}

		public void Construct() => ConstructWithServiceSuspensions();

		private LineConstructionServiceImpact ConstructWithServiceSuspensions()
		{
			return Line.ConstructWithServiceSuspensions(
						BestSpeed,
						RailType.RailType,
						RailType.IsElectrified,
						RailType.RailGauge,
						LaneSu.LaneSu,
						Taihisen.Enum,
						gameInfo);
		}

		//コンストラクタ
		public ConstructWindowViewModel(Line line, GameInfo gameInfo, ConstructWindow window)
		{
			this.Window = window;
			this.Line = line;
			this.SpeedUp = new SpeedUpCommand(this);
			this.SpeedDown = new SpeedDownCommand(this);
			this.Kettei = new KetteiCommand(this);
			this.Cancel = new CancelCommand(this);
			this.gameInfo = gameInfo;

			laneSu = LaneSuList[1];
			railType = RailTypeList[2];
			taihisen = TaihiList[3];
			if (line.IsSuspended)
			{
				_bestSpeed = line.bestSpeed;
				laneSu = LaneSuList.FirstOrDefault(item => item.LaneSu == line.LaneNum)
					?? new LaneNumViewModel { Caption = $"{line.LaneNum}線", LaneSu = line.LaneNum };
				railType = RailTypeList.First(item => item.RailType == line.Type
					&& (line.Type == RailTypeEnum.LinearMotor || item.RailGauge == line.gauge && item.IsElectrified == line.IsElectrified));
				taihisen = TaihiList.First(item => item.Enum == line.taihisen);
			}
			InvokeAllNotify();
		}

		/// <summary>
		/// 路線数を表すモデル(Combobox用)
		/// </summary>
		public class LaneNumViewModel : IEquatable<LaneNumViewModel>
		{
			public string Caption { get; set; }
			public int LaneSu { get; set; }

			public override bool Equals(object obj) => obj is LaneNumViewModel other && Equals(other);

			public override int GetHashCode() => LaneSu.GetHashCode();

			public bool Equals([AllowNull] LaneNumViewModel other)
			{
				return other switch
				{
					null => false,
					_ => LaneSu == other.LaneSu
				};
			}
		}

		/// <summary>
		/// 路線規格を表すモデル(Combobox用)
		/// </summary>
		public class RailTypeViewModel : IEquatable<RailTypeViewModel>
		{
			public string Caption { get; set; }
			public RailTypeEnum RailType { get; set; }
			public RailGaugeEnum? RailGauge { get; set; }
			public bool IsElectrified { get; set; }

			public override bool Equals(object obj) => obj is RailTypeViewModel other && Equals(other);

			public override int GetHashCode() => HashCode.Combine(RailType, RailGauge, IsElectrified);

			public bool Equals([AllowNull] RailTypeViewModel other)
			{
				return other switch
				{
					null => false,
					_ => RailType == other.RailType
					&& RailGauge == other.RailGauge
					&& IsElectrified == other.IsElectrified
				};
			}
		}

		/// <summary>
		/// 路線速度増加時コマンド
		/// </summary>
		public class SpeedUpCommand : CommandBase
		{
			private ConstructWindowViewModel vm;
			private const int increments = 10;

			public SpeedUpCommand(ConstructWindowViewModel viewModel)
			{
				vm = viewModel;
			}

			override public bool CanExecute(object parameter)
			{
				return (vm.BestSpeed + increments) <= 990;
			}

			override public void Execute(object parameter)
			{
				vm.BestSpeed += increments;
			}
		}

		/// <summary>
		/// 路線速度減少時コマンド
		/// </summary>
		public class SpeedDownCommand : CommandBase
		{
			private ConstructWindowViewModel vm;
			private const int diff = 10;

			public SpeedDownCommand(ConstructWindowViewModel viewModel)
			{
				vm = viewModel;
			}

			override public bool CanExecute(object parameter)
			{
				return (vm.BestSpeed - diff) >= 0;
			}

			override public void Execute(object parameter)
			{
				vm.BestSpeed -= diff;
			}
		}

		//決定時のコマンド
		public class KetteiCommand : CommandBase
		{
			private ConstructWindowViewModel vm;

			public KetteiCommand(ConstructWindowViewModel viewModel)
			{
				vm = viewModel;
			}

			override public bool CanExecute(object parameter)
			{
				return vm.LaneSu != null && vm.RailType != null && vm.Taihisen != null
					&& vm.Line.CanConstruct(
						vm.BestSpeed,
						vm.RailType.RailType,
						vm.RailType.IsElectrified,
						vm.RailType.RailGauge,
						vm.LaneSu.LaneSu);
			}

			override public void Execute(object parameter)
			{
				//確認
				var confirmation = $"{MoneyDisplayFormatter.Format(vm.CalcCost())}の資金が必要です。建造しますか？";
				if (vm.Line.IsExist) confirmation += "\n新しい設備に合わない運行は運休し、編成を返却します。";
				MessageBoxResult constructConfirm = MessageBox.Show(confirmation, "路線建造", MessageBoxButton.YesNo);
				if (constructConfirm == MessageBoxResult.Yes)
				{
					try
					{
						var impact = vm.ConstructWithServiceSuspensions();
						if (impact.DirectSuspended || impact.SuspendedThroughNames.Length > 0)
						{
							var suspended = impact.SuspendedThroughNames.Select(name => $"系統「{name}」");
							if (impact.DirectSuspended) suspended = suspended.Prepend("この区間の直接運行");
							MessageBox.Show($"設備との不一致で、{string.Join("、", suspended)}を運休し、編成を返却しました。");
						}
					}
					catch (MoneyShortException e)
					{
						MessageBox.Show(GameFailureFormatter.Format(e.Failure));
					}
					catch (Exception failure) when (failure is InvalidOperationException or OverflowException)
					{
						MessageBox.Show("現在の条件では工事できません。設備と編成の在庫を確認してください。");
					}
					vm.Window.Close();
				}
			}
		}

		//キャンセル
		public class CancelCommand : CommandBase
		{
			private ConstructWindowViewModel vm;

			public CancelCommand(ConstructWindowViewModel viewModel)
			{
				vm = viewModel;
			}

			override public bool CanExecute(object parameter)
			{
				return true;
			}

			override public void Execute(object parameter)
			{
				vm.Window.Close();
			}
		}
	}
}
