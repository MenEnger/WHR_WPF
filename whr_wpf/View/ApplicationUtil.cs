using System.Windows;
using whr_wpf.Model;

namespace whr_wpf
{
	/// <summary>
	/// ゲーム画面からの終了確認を扱う。
	/// </summary>
	public class ApplicationUtil
	{
		/// <summary>
		/// 保存せず終了することを確認する。
		/// </summary>
		/// <param name="info"></param>
		public static void Exit(GameInfo info)
		{
			MessageBoxResult x = MessageBox.Show("保存せずに終了しますか？", "終了確認", MessageBoxButton.YesNo, MessageBoxImage.Warning);
			if (x != MessageBoxResult.Yes) { return; }

			Application.Current.Shutdown();
		}

		/// <summary>
		/// セーブせず終了
		/// </summary>
		public static void ForceExit()
		{
			Application.Current.Shutdown();
		}
	}
}
