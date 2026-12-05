using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using whr_wpf.Util;
using whr_wpf.View;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ScenarioPresentationTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ScenarioButtonPassesBothModesFromTheSelectedFolder(bool shiftJis)
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles(shiftJis);
                var encoding = shiftJis ? Encoding.GetEncoding(932) : new UTF8Encoding(false);
                File.AppendAllText(Path.Combine(files.DirectoryPath, "index.mod"),
                    "\n#mode:二番目\nyear:1900\nmoney:6000\nmessage:説明\nmyear:1950\n#end\n", encoding);
                var errors = new List<Exception>();
                var menu = CreateScenarioMenu(() => files.DirectoryPath, errors);
                var frame = NavigateToMenu(menu);
                Click(frame, menu, "Scenario");

                var difficulty = frame.Content as DifficultyLevelSelectPage;
                Assert.IsNotNull(difficulty);
                File.Delete(Path.Combine(files.DirectoryPath, "map.bmp"));
                Click(frame, difficulty, "Medium");
                var modes = frame.Content as ModeSelectPage;
                Assert.IsNotNull(modes);
                modes.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                var first = (Button)modes.FindName("mode0");
                var second = (Button)modes.FindName("mode1");
                Assert.IsTrue(first.IsEnabled && second.IsEnabled);
                Assert.AreEqual("検証", first.Content);
                Assert.AreEqual("二番目", second.Content);
                Assert.AreEqual(0, errors.Count);
            });
        }

        [TestMethod]
        public void PublicJapanButtonOpensAllBundledModes()
        {
            OnStaThread(() =>
            {
                var errors = new List<Exception>();
                var menu = CreateScenarioMenu(() => throw new AssertFailedException("同梱シナリオはフォルダー選択を使いません。"), errors);
                var frame = NavigateToMenu(menu);
                Click(frame, menu, "JapanStart");
                Assert.AreEqual(0, errors.Count);

                var difficulty = frame.Content as DifficultyLevelSelectPage;
                Assert.IsNotNull(difficulty);
                Click(frame, difficulty, "Medium");
                var modes = frame.Content as ModeSelectPage;
                Assert.IsNotNull(modes);
                modes.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Assert.AreEqual("新幹線の時代", ((Button)modes.FindName("mode0")).Content);
                Assert.AreEqual("高速網と路線整理", ((Button)modes.FindName("mode1")).Content);
                var meiji = (Button)modes.FindName("mode2");
                Assert.IsTrue(meiji.IsEnabled);
                Assert.AreEqual("明治日本の鉄道開発", meiji.Content);
            });
        }

        [TestMethod]
        public void CancellingScenarioSelectionKeepsTheMenuOpen()
        {
            OnStaThread(() =>
            {
                var errors = new List<Exception>();
                var menu = CreateScenarioMenu(() => null, errors);
                var frame = NavigateToMenu(menu);
                Click(frame, menu, "Scenario");

                Assert.AreSame(menu, frame.Content);
                Assert.AreEqual(0, errors.Count);
                StringAssert.Contains(((TextBlock)menu.FindName("ScenarioStatus")).Text, "キャンセル");
            });
        }

        [DataTestMethod]
        [DataRow("missing")]
        [DataRow("version")]
        [DataRow("mode")]
        public void InvalidSelectedFolderReportsTheFailureAndAllowsRetry(string invalidInput)
        {
            OnStaThread(() =>
            {
                using var invalid = new ScenarioFiles();
                using var valid = new ScenarioFiles();
                var indexPath = Path.Combine(invalid.DirectoryPath, "index.mod");
                if (invalidInput == "version") { invalid.ReplaceProperty("version:3", "version:0"); }
                else if (invalidInput == "mode")
                {
                    var lines = File.ReadAllLines(indexPath);
                    File.WriteAllLines(indexPath, lines.TakeWhile(line => !line.StartsWith("#mode:", StringComparison.Ordinal)));
                }
                else { File.Delete(indexPath); }
                var errors = new List<Exception>();
                var selections = new Queue<string?>(new[] { invalid.DirectoryPath, valid.DirectoryPath });
                var menu = CreateScenarioMenu(selections.Dequeue, errors);
                var frame = NavigateToMenu(menu);
                Click(frame, menu, "Scenario");

                Assert.AreSame(menu, frame.Content);
                if (invalidInput == "version")
                {
                    Assert.AreEqual(ScenarioValidationError.InvalidVersion, ((ScenarioValidationException)errors.Single()).Error);
                }
                else
                {
                    var error = (ScenarioReadException)errors.Single();
                    var expected = invalidInput == "mode"
                        ? (ScenarioReadStage.Modes, ScenarioReadError.MissingValue, "#mode")
                        : (ScenarioReadStage.Settings, ScenarioReadError.FileNotFound, (string?)null);
                    Assert.AreEqual(expected, (error.Stage, error.Error, error.PropertyName));
                    Assert.AreEqual(indexPath, error.FilePath);
                }
                Click(frame, menu, "Scenario");
                Assert.IsInstanceOfType<DifficultyLevelSelectPage>(frame.Content);
                Assert.AreEqual(1, errors.Count);
            });
        }

        private static MainMenuPage CreateScenarioMenu(Func<string?> chooseFolder, List<Exception> errors)
            => (MainMenuPage)Activator.CreateInstance(typeof(MainMenuPage), BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { chooseFolder, (Action<Exception>)errors.Add }, null)!;

        private static Frame NavigateToMenu(MainMenuPage menu)
        {
            var frame = new Frame();
            Assert.IsTrue(frame.Navigate(menu));
            frame.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert.AreSame(menu, frame.Content);
            return frame;
        }

        private static void Click(Frame frame, Page page, string name)
        {
            var button = (Button)page.FindName(name);
            Assert.IsTrue(button.IsEnabled);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            frame.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }

        [TestMethod]
        public void ModeSelectionReloadCannotOfferAnotherStartForTheSameGame()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                var presentation = ScenarioPresentation.LoadScenario(files.DirectoryPath);
                var page = new ModeSelectPage(presentation);
                var modeButton = (Button)page.FindName("mode0");
                var backButton = (Button)page.FindName("Back");
                page.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.FrameworkElement.LoadedEvent));
                Assert.IsTrue(modeButton.IsEnabled);

                presentation.GameInfo.StartMode(presentation.GameInfo.Modes.Single());
                page.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.FrameworkElement.LoadedEvent));
                Assert.IsFalse(modeButton.IsEnabled);
                Assert.IsTrue(backButton.IsEnabled);
            });
        }

        [TestMethod]
        public void OverLimitInitialFleetShowsErrorAndLeavesScenarioReselectionAvailable()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                files.ReplaceProperty("#end", "car:上限試験編成,60,5,1,2147483647,100,1\nltn:1\nlbs:60\nlas:1\nulc:1\nulcr:1\n#end");
                var presentation = ScenarioPresentation.LoadScenario(files.DirectoryPath);
                var page = new ModeSelectPage(presentation);
                var frame = new Frame();
                Assert.IsTrue(frame.Navigate(page));
                frame.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Click(frame, page, "mode0");

                var message = (TextBlock)page.FindName("ModeStartError");
                StringAssert.Contains(message.Text, "上限試験編成");
                Assert.AreEqual(Visibility.Visible, message.Visibility);
                Assert.IsFalse(presentation.GameInfo.HasStarted);
                Assert.IsFalse(((Button)page.FindName("mode0")).IsEnabled);
                Click(frame, page, "Back");
                Assert.IsInstanceOfType<MainMenuPage>(frame.Content);
            });
        }

        [TestMethod]
        public void MapRenderingReusesUiImageAndReleasesTheSourceFile()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath);
                game.SelectedMode = game.Modes.Single();
                var page = new GamePage(game);
                page.DrawMap();
                var canvas = (Canvas)page.FindName("MapCanvas");
                var image = ((ImageBrush)canvas.Background).ImageSource;
                Assert.IsTrue(image.IsFrozen);
                Assert.AreEqual(1d, image.Width);
                // 画像を表示したまま元ファイルを消せる。再描画で再読込しない。
                File.Delete(game.MapImagePath);
                page.DrawMap();
                Assert.AreSame(image, ((ImageBrush)canvas.Background).ImageSource);
            });
        }

        [TestMethod]
        public void LoadedImageSurvivesSourceDeletionBeforeGameStarts()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath);
                var presentation = new ScenarioPresentation(game);
                // メニュー相当の読込後、選択画面からゲームへ進む前に消しても表示できる。
                File.Delete(game.MapImagePath);
                _ = new DifficultyLevelSelectPage(presentation);
                _ = new ModeSelectPage(presentation);
                game.SelectedMode = game.Modes.Single();
                var page = new GamePage(presentation);
                page.DrawMap();
                var canvas = (Canvas)page.FindName("MapCanvas");
                Assert.AreSame(presentation.MapImage, ((ImageBrush)canvas.Background).ImageSource);
                page.DrawMap();
                Assert.AreSame(presentation.MapImage, ((ImageBrush)canvas.Background).ImageSource);
                Assert.AreEqual((1880, 1920, 5000L), (game.Year, game.MYear, game.Money));
            });
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ImageSnapshotSurvivesSourceChangeBeforeCsvParsing(bool replace)
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                System.Windows.Media.Imaging.BitmapImage? snapshot = null;
                var readCount = 0;
                var presentation = ScenarioPresentation.LoadScenario(files.DirectoryPath, path =>
                {
                    readCount++;
                    snapshot = ScenarioPresentation.LoadMap(path);
                    // 画像確保とCSV解析の間の変更を、並行処理のタイミングに依存せず再現する。
                    if (replace) File.WriteAllText(path, "置換された画像");
                    else File.Delete(path);
                    return snapshot;
                });
                Assert.AreEqual(1, readCount);
                Assert.AreSame(snapshot, presentation.MapImage);
                Assert.AreEqual(2, presentation.GameInfo.stations.Count);
                presentation.GameInfo.SelectedMode = presentation.GameInfo.Modes.Single();
                var page = new GamePage(presentation);
                page.DrawMap();
                Assert.AreSame(snapshot, ((ImageBrush)((Canvas)page.FindName("MapCanvas")).Background).ImageSource);
            });
        }

        [TestMethod]
        public void MapFailurePrecedesCsvFailure()
        {
            using var files = new ScenarioFiles();
            var mapPath = Path.Combine(files.DirectoryPath, "map.bmp");
            File.Delete(mapPath);
            File.Delete(Path.Combine(files.DirectoryPath, "town.csv"));
            var error = Assert.ThrowsException<FileNotFoundException>(() => ScenarioPresentation.LoadScenario(files.DirectoryPath));
            Assert.AreEqual(mapPath, error.FileName);
        }

        [TestMethod]
        public void MultipleMapImagesArePreparedInOrderBeforeCsvAndIndependentlyOfTheSourceFiles()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                files.ReplaceProperty("version:3", "version:3\nmap:2");
                files.ReplaceProperty("infoh:0", "infoh:3");
                var primary = Path.Combine(files.DirectoryPath, "map.bmp");
                var numberedFirst = Path.Combine(files.DirectoryPath, "map1.bmp");
                var second = Path.Combine(files.DirectoryPath, "map2.bmp");
                File.Copy(primary, numberedFirst);
                File.Move(primary, second);
                var stations = Path.Combine(files.DirectoryPath, "town.csv");
                File.WriteAllText(stations, "京都,1,1,10,20,1000,10\n大阪,2,1,30,40,2000,20\n");
                var paths = new List<string>();
                var presentation = ScenarioPresentation.LoadScenario(files.DirectoryPath, path =>
                {
                    paths.Add(path);
                    var image = ScenarioPresentation.LoadMap(path);
                    File.Delete(path);
                    return image;
                });
                CollectionAssert.AreEqual(new[] { numberedFirst, second }, paths);
                Assert.AreEqual(2, presentation.GameInfo.Maps);
                CollectionAssert.AreEqual(new[] { InfoPosiEnum.TopRight, InfoPosiEnum.TopRight }, presentation.GameInfo.MapInfoPositions);
                CollectionAssert.AreEqual(new[] { 1, 2 }, presentation.GameInfo.stations.Select(station => station.MapNumber).ToArray());
                Assert.AreSame(presentation.GameInfo.stations[1], presentation.GameInfo.lines.Single().End);
                Assert.IsTrue(presentation.MapImage.IsFrozen);
                Assert.IsFalse(File.Exists(numberedFirst));
                Assert.IsFalse(File.Exists(second));
            });
        }

        [TestMethod]
        public void MissingSecondMapPrecedesMissingStationCsv()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                files.ReplaceProperty("version:3", "version:3\nmap:2");
                File.Delete(Path.Combine(files.DirectoryPath, "town.csv"));
                var error = Assert.ThrowsException<FileNotFoundException>(() => ScenarioPresentation.LoadScenario(files.DirectoryPath));
                Assert.AreEqual(Path.Combine(files.DirectoryPath, "map2.bmp"), error.FileName);
            });
        }

        [TestMethod]
        public void InvalidSettingsPrecedeMapPreparation()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("version:3", "version:0");
            var readCount = 0;
            Assert.ThrowsException<ScenarioValidationException>(() => ScenarioPresentation.LoadScenario(files.DirectoryPath, path =>
            {
                readCount++;
                throw new AssertFailedException("不正な設定の後に画像を読んではいけない");
            }));
            Assert.AreEqual(0, readCount);
        }

        [TestMethod]
        public void CsvFailureDoesNotReturnPartialPresentation()
        {
            using var files = new ScenarioFiles();
            var townPath = Path.Combine(files.DirectoryPath, "town.csv");
            File.Delete(townPath);
            var readCount = 0;
            var error = Assert.ThrowsException<ScenarioReadException>(() => ScenarioPresentation.LoadScenario(files.DirectoryPath, path =>
            {
                readCount++;
                return ScenarioPresentation.LoadMap(path);
            }));
            Assert.AreEqual(1, readCount);
            Assert.AreEqual(townPath, error.FilePath);
            Assert.AreEqual(ScenarioReadError.FileNotFound, error.Error);
            Assert.IsInstanceOfType<FileNotFoundException>(error.InnerException);
            // CSV失敗時にも、先に確保した画像の元ファイルは開いたままにしない。
            File.Delete(Path.Combine(files.DirectoryPath, "map.bmp"));
        }

        [TestMethod]
        public void MissingMapIsRejectedByPresentation()
        {
            using var files = new ScenarioFiles();
            var path = Path.Combine(files.DirectoryPath, "map.bmp");
            File.Delete(path);
            Assert.ThrowsException<FileNotFoundException>(() => ScenarioPresentation.LoadMap(path));
        }

        [TestMethod]
        public void CorruptMapIsRejectedByPresentation()
        {
            OnStaThread(() =>
            {
                using var files = new ScenarioFiles();
                var path = Path.Combine(files.DirectoryPath, "map.bmp");
                File.WriteAllText(path, "画像ではない");
                Assert.ThrowsException<NotSupportedException>(() => ScenarioPresentation.LoadMap(path));
            });
        }

        [DataTestMethod]
        [DataRow(ScenarioValidationError.InvalidVersion, "シナリオバージョンの数値が異常です")]
        [DataRow(ScenarioValidationError.InvalidBasicYear, "基礎とする年の値が異常です")]
        public void ValidationMessagesAreFormattedByPresentation(ScenarioValidationError reason, string message)
        {
            var error = new ScenarioValidationException(reason, "index.mod", "property", -1);
            Assert.AreEqual(message, ScenarioPresentation.FormatValidationError(error));
        }

        private static void OnStaThread(Action action)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
