using System;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.Util;
using whr_wpf.View;
using whr_wpf.View.Technology;

namespace whr_wpf.ViewModel.Technology
{
	/// <summary>
	/// 技術開発VM
	/// </summary>
	class TechnologyDevelopViewModel : ViewModelBase
	{
		public TechnologyDevelopViewModel(GameInfo gameInfo, TechnologyDevelopWindow window)
		{
			this.gameInfo = gameInfo;
			this.window = window;

			listener = new PropertyChangedEventListener(gameInfo, PropertyChangedInGameInfo);
			window.Closed += (sender, eventArgs) => { listener.Dispose(); };

			this.Cancel = new CancelCommand(this);
		}

		private IDisposable listener;

		private void PropertyChangedInGameInfo(object sender, PropertyChangedEventArgs e)
		{
			switch (e.PropertyName)
			{
				case nameof(GameInfo.AccumulatedInvest):
				case nameof(GameInfo.weeklyInvestment):
					InvokeAllNotify();
					break;
			}
		}

		private void SetInvestment(Action setting)
		{
			try { setting(); }
			catch (TechnologyInvestmentRejectedException)
			{
				// bindingの書込後に、保持された額と既存の投資不可表示へ戻す。
				window.Dispatcher.BeginInvoke(DispatcherPriority.DataBind, new Action(InvokeAllNotify));
			}
		}

		/// <summary>
		/// 投資額リスト
		/// </summary>
		public static ImmutableDictionary<InvestmentAmountEnum, string> InvestAmountList =>
			typeof(InvestmentAmountEnum)
			.GetEnumValues()
			.Cast<InvestmentAmountEnum>()
			.ToImmutableDictionary(investEnum => investEnum, investEnum => investEnum.ToName());

		/// <summary>
		/// リニア投資額リスト
		/// </summary>
		public static ImmutableDictionary<InvestmentAmountLinearEnum, string> InvestAmountLinearList =>
			typeof(InvestmentAmountLinearEnum)
			.GetEnumValues()
			.Cast<InvestmentAmountLinearEnum>()
			.ToImmutableDictionary(investEnum => investEnum, investEnum => investEnum.ToName());

		private GameInfo gameInfo;
		public ICommand Cancel { get; set; }


		/// <summary>
		/// 蒸気機関週次投資額
		/// </summary>
		public InvestmentAmountEnum SteamInvest
		{
			get => gameInfo.weeklyInvestment.steam; set
			{
				SetInvestment(() => gameInfo.SetSteamInvestment(value));
			}
		}

		/// <summary>
		/// 蒸気機関に投資可能か
		/// </summary>
		public bool CanSteamInvest => gameInfo.CanSteamDevelop();

		/// <summary>
		/// 蒸気機関累計投資額
		/// </summary>
		public string SteamAccumuInvestment => MoneyDisplayFormatter.Format(gameInfo.PaidTechnologyInvestment.steam);


		/// <summary>
		/// 電気モーター週次投資額
		/// </summary>
		public InvestmentAmountEnum ElectricInvest
		{
			get => gameInfo.weeklyInvestment.electricMotor; set
			{
				SetInvestment(() => gameInfo.SetElectricInvestment(value));
			}
		}

		/// <summary>
		/// 電気モーターに投資可能か
		/// </summary>
		public bool CanElectricInvest => gameInfo.CanElectricMotorDevelop();

		/// <summary>
		/// 電気モーター累計投資額
		/// </summary>
		public string ElectricAccumuInvestment => MoneyDisplayFormatter.Format(gameInfo.PaidTechnologyInvestment.electricMotor);


		/// <summary>
		/// ディーゼル週次投資額
		/// </summary>
		public InvestmentAmountEnum DieselInvest
		{
			get => gameInfo.weeklyInvestment.diesel; set
			{
				SetInvestment(() => gameInfo.SetDieselInvestment(value));
			}
		}

		/// <summary>
		/// ディーゼル投資可能か
		/// </summary>
		public bool CanDieselInvest => gameInfo.CanDieselDevelop();

		/// <summary>
		/// ディーゼル累計投資額
		/// </summary>
		public string DieselAccumuInvestment => MoneyDisplayFormatter.Format(gameInfo.PaidTechnologyInvestment.diesel);


		/// <summary>
		/// リニアモーター週次投資額
		/// </summary>
		public InvestmentAmountLinearEnum LinearInvest
		{
			get => gameInfo.weeklyInvestment.linearMotor; set
			{
				SetInvestment(() => gameInfo.SetLinearInvestment(value));
			}
		}

		/// <summary>
		/// リニア投資可能か
		/// </summary>
		public bool CanLinearInvest => gameInfo.CanLinearMotorDevelop();

		/// <summary>
		/// リニアモーター累計投資額
		/// </summary>
		public string LinearAccumuInvestment => MoneyDisplayFormatter.Format(gameInfo.PaidTechnologyInvestment.linearMotor);


		/// <summary>
		/// 新企画週次投資額
		/// </summary>
		public InvestmentAmountEnum NewPlanInvest
		{
			get => gameInfo.weeklyInvestment.newPlan; set
			{
				SetInvestment(() => gameInfo.SetNewPlanInvestment(value));
			}
		}

		/// <summary>
		/// 新企画投資できるか
		/// </summary>
		public bool CanNewPlanInvest => gameInfo.CanNewPlanDevelop();

		/// <summary>
		/// 新企画累計投資額
		/// </summary>
		public string NewPlanAccumuInvestment => MoneyDisplayFormatter.Format(gameInfo.PaidTechnologyInvestment.newPlan);

		/// <summary>
		/// 閉じるコマンド
		/// </summary>
		class CancelCommand : CommandBase
		{
			TechnologyDevelopViewModel vm;
			public CancelCommand(TechnologyDevelopViewModel vm) => this.vm = vm;
			public override bool CanExecute(object parameter) => true;
			public override void Execute(object parameter) => vm.window.Close();
		}
	}
}
