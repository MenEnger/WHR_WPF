using System;
using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using whr_wpf.Util;
using whr_wpf.View;

namespace whr_wpf
{
	/// <summary>
	/// MainMenuPage.xaml の相互作用ロジック
	/// </summary>
	public partial class MainMenuPage : Page
	{
		private readonly Func<string> chooseScenarioFolder;
		private readonly Action<Exception> reportScenarioReadError;
		private readonly Func<string> chooseLoadFile;
		private readonly Action<Exception> reportSaveReadError;

		public MainMenuPage() : this(null, ShowScenarioReadError)
		{
		}

		internal MainMenuPage(Func<string> chooseScenarioFolder, Action<Exception> reportScenarioReadError)
			: this(chooseScenarioFolder, reportScenarioReadError, null, null)
		{
		}

		internal MainMenuPage(Func<string> chooseScenarioFolder, Action<Exception> reportScenarioReadError,
			Func<string> chooseLoadFile, Action<Exception> reportSaveReadError)
		{
			InitializeComponent();
			this.chooseScenarioFolder = chooseScenarioFolder ?? ChooseScenarioFolder;
			this.reportScenarioReadError = reportScenarioReadError ?? ShowScenarioReadError;
			this.chooseLoadFile = chooseLoadFile ?? (() => GameSavePresentation.ChooseLoadPath(Window.GetWindow(this)));
			this.reportSaveReadError = reportSaveReadError ??
				(error => GameSavePresentation.ShowError(Window.GetWindow(this), "ロードエラー", error));

			Loaded += MainMenuPage_Loaded;
		}

		private void MainMenuPage_Loaded(object sender, RoutedEventArgs e)
		{
			SetVersionInfo();
		}

		private void SetVersionInfo()
		{
			//自分自身のAssemblyを取得
			Assembly asm = Assembly.GetExecutingAssembly();
			//バージョンの取得
			System.Version ver = asm.GetName().Version;
			Version.Content = "ver." + ver.ToString();
		}

		private void Exit_Click(object sender, RoutedEventArgs e)
		{
			ApplicationUtil.ForceExit();
		}

		private void MenuExit_Click(object sender, RoutedEventArgs e)
		{
			ApplicationUtil.ForceExit();
		}

		private void NewStart_Click(object sender, RoutedEventArgs e)
		{
			ScenarioStatus.Text = string.Empty;
			StartScenario(Path.Combine(AppContext.BaseDirectory, "jnr"), exitOnValidationError: true);
		}

		private void JapanStart_Click(object sender, RoutedEventArgs e)
		{
			ScenarioStatus.Text = string.Empty;
			StartScenario(Path.Combine(AppContext.BaseDirectory, "japan"), exitOnValidationError: false);
		}

		private void Tutorial_Click(object sender, RoutedEventArgs e)
			=> StartTutorial(Path.Combine(AppContext.BaseDirectory, "jnr"));

		internal void StartTutorial(string directory)
		{
			ScenarioStatus.Text = string.Empty;
			GamePage page;
			try
			{
				var presentation = ScenarioPresentation.LoadScenario(directory);
				page = new GamePage(presentation, TutorialGuide.Start(presentation.GameInfo));
			}
			catch (InvalidDataException error)
			{
				ScenarioStatus.Text = error.Message;
				return;
			}
			catch (Exception error)
			{
				reportScenarioReadError(error);
				return;
			}
			GamePage.NavigateWithoutHistory(NavigationService, page);
		}

		private void Scenario_Click(object sender, RoutedEventArgs e)
		{
			ScenarioStatus.Text = string.Empty;
			string directory = chooseScenarioFolder();
			if (directory == null)
			{
				ScenarioStatus.Text = "シナリオの選択をキャンセルしました。";
				return;
			}

			StartScenario(directory, exitOnValidationError: false);
		}

		private string ChooseScenarioFolder()
		{
			var dialog = new OpenFolderDialog
			{
				Title = "index.mod があるシナリオフォルダーを選択",
				Multiselect = false,
				AddToRecent = false
			};
			var owner = Window.GetWindow(this);
			var result = owner == null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
			return result == true ? dialog.FolderName : null;
		}

		private void StartScenario(string directory, bool exitOnValidationError)
		{
			ScenarioPresentation presentation;
			try
			{
				// 設定検証・地図確保・CSV解析を従来の順序で実行する。
				presentation = ScenarioPresentation.LoadScenario(directory);
				if (!exitOnValidationError && presentation.GameInfo.Modes.Count == 0)
				{
					throw new ScenarioReadException(ScenarioReadError.MissingValue, ScenarioReadStage.Modes,
						Path.Combine(directory, "index.mod"), propertyName: "#mode");
				}
			}
			catch (Exception ex)
			{
				reportScenarioReadError(ex);
				// 既定シナリオの版・基準年が不正な場合だけ従来どおり終了する。
				if (exitOnValidationError && ex is ScenarioValidationException) { ApplicationUtil.ForceExit(); }
				return;
			}

			// Pageインスタンスを渡して遷移
			var page = new DifficultyLevelSelectPage(presentation);
			NavigationService.Navigate(page);
		}

		private static void ShowScenarioReadError(Exception error)
		{
			if (error is ScenarioValidationException validation)
			{
				MessageBox.Show(ScenarioPresentation.FormatValidationError(validation));
				return;
			}

			var logPath = ScenarioReadDiagnostics.TryWrite(error);
			var message = error is ScenarioReadException readError
				? ScenarioPresentation.FormatReadError(readError)
				: ScenarioPresentation.FormatUnexpectedReadError();
			MessageBox.Show(ScenarioPresentation.WithDiagnosticLog(message, logPath),
				"シナリオ読み込みエラー", MessageBoxButton.OK, MessageBoxImage.Error);
		}

		private void ContinueStart_Click(object sender, RoutedEventArgs e)
		{
			ScenarioStatus.Text = string.Empty;
			GamePage page;
			try
			{
				string path = chooseLoadFile();
				if (path == null) return;
				var saved = GameSaveArchive.Read(path);
				var presentation = ScenarioPresentation.FromSave(saved);
				page = new GamePage(presentation, saved.ShowStationNames, showModeMessage: false);
			}
			catch (Exception error) when (GameSavePresentation.IsFileOperationFailure(error))
			{
				reportSaveReadError(error);
				return;
			}
			NavigationService.Navigate(page);
		}
	}
}
