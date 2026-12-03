using System;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using whr_wpf.Model;
using whr_wpf.View;

namespace whr_wpf.ViewModel
{
	/// <summary>
	/// VMのベース
	/// </summary>
	abstract public class ViewModelBase : INotifyPropertyChanged
	{
		public Window window;
		public event PropertyChangedEventHandler PropertyChanged;

		protected delegate void ExecuteDelegete();

		protected void OnPropertyChanged(string propertyName)
		{
			this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
		}

		/// <summary>設備工事を確認する。承認後は適用結果にかかわらず入力画面を開いたままにする。</summary>
		protected bool ConfirmEquipmentChange(string message, Action apply, Func<string, bool> confirm, Action<string> report)
		{
			const string title = "輸送力の増強";
			confirm ??= text => MessageBox.Show(window, text, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
			report ??= text => MessageBox.Show(window, text, title, MessageBoxButton.OK, MessageBoxImage.Information);
			if (!confirm(message)) return false;

			try { apply(); }
			catch (MoneyShortException error) { report(GameFailureFormatter.Format(error.Failure)); }
			catch (LineEquipmentRejectedException error) { report(LineEquipmentFailureFormatter.Format(error.Failure)); }
			return true;
		}

		/// <summary>
		/// 実行
		/// 資金消費をする場合の例外ハンドリングも含む
		/// </summary>
		/// <param name="executeDelegete">実行するメソッド</param>
		protected void ExecuteWithMoney(ExecuteDelegete executeDelegete) => ExecuteWithMoney(null, executeDelegete, false);

		/// <summary>
		/// 確認して実行
		/// 資金消費をする場合の例外ハンドリングも含む
		/// </summary>
		/// <param name="message">確認メッセージ</param>
		/// <param name="execDelegete">実行するメソッド</param>
		protected void ExecuteWithMoney(string message, ExecuteDelegete executeDelegete) => ExecuteWithMoney(message, executeDelegete, true);

		/// <summary>
		/// 確認して実行
		/// 資金消費をする場合の例外ハンドリングも含む
		/// </summary>
		/// <param name="message">確認メッセージ</param>
		/// <param name="execDelegete">実行するメソッド</param>
		/// <param name="isShowMessage">確認メッセージを表示するか</param>
		private void ExecuteWithMoney(string message, ExecuteDelegete execDelegete, bool isShowMessage)
		{
			if (isShowMessage)
			{
				MessageBoxResult constructConfirm = MessageBox.Show(message, "", MessageBoxButton.YesNo);

				if (constructConfirm == MessageBoxResult.Yes)
				{
					Execute(execDelegete);
				}
			}
			else
			{
				Execute(execDelegete);
			}

			window.Close();

			//コマンド実行と例外ハンドラ
			static void Execute(ExecuteDelegete execDelegete)
			{
				try
				{
					execDelegete();
				}
				catch (MoneyShortException e)
				{
					MessageBox.Show(GameFailureFormatter.Format(e.Failure));
				}
				catch (VehicleDevelopmentRejectedException e)
				{
					MessageBox.Show(CreationValidationFormatter.Format(e), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (CompositionCreationRejectedException e)
				{
					MessageBox.Show(CreationValidationFormatter.Format(e), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (CompositionNotAppliedException e)
				{
					MessageBox.Show(CompositionCompatibilityFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (LineEquipmentRejectedException e)
				{
					MessageBox.Show(LineEquipmentFailureFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (StockShortageException e)
				{
					MessageBox.Show(StockShortageFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (ServiceSettingRejectedException e)
				{
					MessageBox.Show(ServiceSettingFailureFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (LineConstructionRejectedException e)
				{
					MessageBox.Show(LineConstructionFailureFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (InvalidOperationException e)
				{
					MessageBox.Show(e.Message, "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
				catch (GameOverException e)
				{
					MessageBox.Show(GameFailureFormatter.Format(e.Failure), "エラー", MessageBoxButton.OK, MessageBoxImage.Information);
				}
			}
		}

		/// <summary>
		/// 各プロパティ情報のイベントを発火させ、UIを更新させる
		/// </summary>
		protected void InvokeAllNotify()
		{
			PropertyInfo[] infoArray = this.GetType().GetProperties();

			foreach (PropertyInfo info in infoArray)
			{
				this.OnPropertyChanged(info.Name);
			}
		}
	}
}
