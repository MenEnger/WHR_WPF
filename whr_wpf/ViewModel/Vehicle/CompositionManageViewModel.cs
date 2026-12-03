using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Input;
using whr_wpf.Model;
using whr_wpf.Util;
using whr_wpf.View;

namespace whr_wpf.ViewModel.Vehicle
{
	/// <summary>
	/// 編成情報/売買VM
	/// </summary>
	class CompositionManageViewModel : ViewModelBase
	{
		public CompositionManageViewModel(GameInfo gameInfo, Window window)
			: this(gameInfo, window,
				message => MessageBox.Show(window, message, "編成定義の削除", MessageBoxButton.YesNo,
					MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes,
				message => MessageBox.Show(window, message, "編成定義の削除", MessageBoxButton.OK, MessageBoxImage.Information))
		{
		}

		public CompositionManageViewModel(GameInfo gameInfo, Window window, Func<string, bool> confirmDeletion, Action<string> showDeletionError)
		{
			this.gameInfo = gameInfo;
			this.window = window;

			Compositions = gameInfo.compositions.ToArray();

			QuantUp = new UpCommand(this);
			QuantDown = new DownCommand(this);
			Buy = new BuyCommand(this);
			Sale = new SaleCommand(this);
			Delete = new DeleteCommand(this, confirmDeletion, showDeletionError);
		}

		GameInfo gameInfo;
		private IComposition composition;
		private int quantity;

		public IReadOnlyList<IComposition> Compositions { get; private set; }
		public IComposition Composition
		{
			get => composition; set
			{
				composition = value;
				OnPropertyChanged(nameof(Composition));
				OnPropertyChanged(nameof(Description));
				OnPropertyChanged(nameof(PriceInfo));
				CommandManager.InvalidateRequerySuggested();
			}
		}

		public string Description
		{
			get
			{
				if (Composition is null) { return ""; }

				StringBuilder builder = new StringBuilder();
				builder.Append($"最高速度　{Composition.BestSpeed}km/h\n");

				if (Composition.Gauge == CarGaugeEnum.Narrow || Composition.Gauge == CarGaugeEnum.Regular)
				{
					builder.Append($"軌道　{Composition.Gauge.ToName()}\n");
				}
				else if (Composition.Gauge == CarGaugeEnum.FreeGauge)
				{
					builder.Append("フリーゲージトレイン\n");
				}

				builder.Append($"動力　{Composition.Power.ToName()}\n");

				switch (Composition.Tilt)
				{
					case CarTiltEnum.Pendulum:
					case CarTiltEnum.SimpleMecha:
						builder.Append("車体傾斜装置\n");
						break;
					case CarTiltEnum.HighMecha:
						builder.Append("高性能車体傾斜装置\n");
						break;
				}

				builder.Append($"編成両数　{Composition.CarCount}両\n");
				builder.Append($"余剰編成数　{Composition.HeldUnits}編成\n");
				builder.Append($"編成価格　{MoneyDisplayFormatter.Format(Composition.Price)}\n");

				return builder.ToString();

			}
		}

		public int Quantity
		{
			get => quantity; set
			{
				quantity = value;
				OnPropertyChanged(nameof(Quantity));
				OnPropertyChanged(nameof(PriceInfo));
			}
		}

		public string PriceInfo
		{
			get
			{
				if (Composition is null) { return ""; }

				StringBuilder builder = new StringBuilder();
				builder.Append($"合計購入価格　{MoneyDisplayFormatter.FormatPurchaseCost(CalcBuyPrice())}\n");
				builder.Append($"合計売却価格　{MoneyDisplayFormatter.Format(CalcSalePrice())}\n");
				return builder.ToString();
			}
		}

		private long CalcBuyPrice() => (long)Composition.Price * Quantity;
		private long CalcSalePrice() => Composition.CalcSalePrice(Quantity);

		public ICommand QuantUp { get; set; }
		public ICommand QuantDown { get; set; }
		public ICommand Buy { get; set; }
		public ICommand Sale { get; set; }
		public ICommand Delete { get; }


		/// <summary>
		/// 数量増加
		/// </summary>
		public class UpCommand : CommandBase
		{
			private CompositionManageViewModel vm;
			private const int increments = 1;

			public UpCommand(CompositionManageViewModel viewModel) => vm = viewModel;
			public override bool CanExecute(object parameter) => vm.Composition != null;
			public override void Execute(object parameter) => vm.Quantity += increments;
		}

		/// <summary>
		/// 数量減少
		/// </summary>
		public class DownCommand : CommandBase
		{
			private CompositionManageViewModel vm;
			private const int diff = 1;

			public DownCommand(CompositionManageViewModel viewModel) => vm = viewModel;
			public override bool CanExecute(object parameter) => (vm.Quantity - diff) >= 0;
			public override void Execute(object parameter) => vm.Quantity -= diff;
		}

		/// <summary>
		/// 購入
		/// </summary>
		public class BuyCommand : CommandBase
		{
			private CompositionManageViewModel vm;
			public BuyCommand(CompositionManageViewModel viewModel) => vm = viewModel;
			public override bool CanExecute(object parameter) => vm.Composition != null && vm.Quantity > 0;

			public override void Execute(object parameter)
			{
				string text = $"編成を購入するには{MoneyDisplayFormatter.FormatPurchaseCost(vm.CalcBuyPrice())}かかります。よろしいですか？";
				ExecuteDelegete exec = new ExecuteDelegete(Buy);
				vm.ExecuteWithMoney(text, exec);
			}

			private void Buy() => vm.Composition.Purchase(vm.gameInfo, vm.Quantity);
		}

		/// <summary>
		/// 売却
		/// </summary>
		public class SaleCommand : CommandBase
		{
			private CompositionManageViewModel vm;
			public SaleCommand(CompositionManageViewModel viewModel) => vm = viewModel;
			public override bool CanExecute(object parameter)
			{
				return vm.Composition is null ? false
					: vm.Quantity == 0 ? false
					: (vm.Composition.HeldUnits - vm.Quantity) >= 0;
			}

			public override void Execute(object parameter)
			{
				string text = $"編成を売却します。よろしいですか？";
				ExecuteDelegete exec = new ExecuteDelegete(Sale);
				vm.ExecuteWithMoney(text, exec);
			}

			private void Sale() => vm.Composition.Sale(vm.gameInfo, vm.Quantity);
		}

		private sealed class DeleteCommand : CommandBase
		{
			private readonly CompositionManageViewModel vm;
			private readonly Func<string, bool> confirm;
			private readonly Action<string> showError;

			public DeleteCommand(CompositionManageViewModel vm, Func<string, bool> confirm, Action<string> showError)
			{
				this.vm = vm;
				this.confirm = confirm;
				this.showError = showError;
			}

			public override bool CanExecute(object parameter) => vm.Composition != null;

			public override void Execute(object parameter)
			{
				var selected = vm.Composition;
				if (selected == null) return;
				var check = vm.gameInfo.CheckCompositionDeletion(selected, out var quote);
				if (check != CompositionDeletionStatus.Allowed)
				{
					showError(DescribeRejection(check));
					return;
				}

				string confirmation = quote.Quantity > 0
					? $"「{selected.Name}」の余剰{quote.Quantity}編成を合計{quote.Proceeds * 10m:N0}万円で売却し、編成定義を削除しますか？"
					: $"「{selected.Name}」の編成定義を削除しますか？";
				if (!confirm(confirmation)) return;

				var result = vm.gameInfo.SellAndDeleteComposition(selected, quote);
				if (result != CompositionDeletionStatus.Allowed)
				{
					showError(DescribeRejection(result));
					return;
				}

				vm.Composition = null;
				vm.Quantity = 0;
				vm.Compositions = vm.gameInfo.compositions.ToArray();
				vm.OnPropertyChanged(nameof(Compositions));
			}

			private static string DescribeRejection(CompositionDeletionStatus status) => status switch
			{
				CompositionDeletionStatus.InUse => "路線または系統に設定されている編成は削除できません。",
				CompositionDeletionStatus.QuoteChanged => "余剰編成数か売却額が変わりました。もう一度確認してください。",
				CompositionDeletionStatus.InvalidSale => "余剰編成数、売却額、または売却後の所持金が有効範囲外です。",
				_ => "この編成の登録状態では削除できません。",
			};
		}
	}
}
