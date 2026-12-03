using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using whr_wpf.Model;
using whr_wpf.Model.Tests;
using whr_wpf.Util;

namespace whr_wpf.View.Tests
{
    [TestClass]
    public class GameSaveConnectionTests
    {
        [STATestMethod]
        public void GameMenuSavesAndTitleContinuesWithTheRetainedMapAndStationSetting()
        {
            using var source = new ScenarioFiles();
            using var target = new ScenarioFiles();
            var presentation = Start(source);
            var game = presentation.GameInfo;
            game.NextWeek();
            File.Delete(game.MapImagePath);
            File.Delete(Path.Combine(source.DirectoryPath, "index.mod"));
            string path = Path.Combine(target.DirectoryPath, "試験" + GameSaveArchive.Extension);
            string? selection = null;
            var errors = new List<Exception>();
            var gamePage = Create<GamePage>(presentation, true, false, (Func<string?>)(() => selection), (Action<Exception>)errors.Add);
            var toggle = (ToggleButton)gamePage.FindName("StationNameToggle");
            Pump(gamePage);
            Assert.AreEqual(true, toggle.IsChecked);
            var automation = new ToggleButtonAutomationPeer(toggle);
            ((IToggleProvider)automation.GetPattern(PatternInterface.Toggle)).Toggle();
            Pump(gamePage);
            var toolbar = (ToolBar)gamePage.FindName("menu");
            var save = toolbar.Items.OfType<Button>().Single(button => Equals(button.Content, "セーブ"));

            save.Command.Execute(null);
            Assert.IsFalse(File.Exists(path));
            selection = Path.Combine(target.DirectoryPath, "存在しないフォルダー", "試験" + GameSaveArchive.Extension);
            save.Command.Execute(null);
            Assert.IsInstanceOfType<DirectoryNotFoundException>(errors.Single());
            Assert.AreEqual(false, toggle.IsChecked);
            errors.Clear();
            selection = path;
            save.Command.Execute(null);
            Assert.AreEqual(0, errors.Count);
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(GameSaveArchive.Read(path).ShowStationNames);

            var menu = Create<MainMenuPage>(null, null, (Func<string?>)(() => path), (Action<Exception>)errors.Add);
            var frame = OpenMenu(menu);
            ClickContinue(menu);
            Assert.AreEqual(0, errors.Count);
            Assert.IsInstanceOfType<GamePage>(frame.Content);
            var resumedPage = (GamePage)frame.Content;
            Assert.AreEqual(false, ((ToggleButton)resumedPage.FindName("StationNameToggle")).IsChecked);
            var vm = resumedPage.DataContext;
            Assert.AreEqual("1880年1月2週目", vm.GetType().GetProperty("Date")!.GetValue(vm));
            resumedPage.DrawMap();
            var map = (BitmapSource)((ImageBrush)((Canvas)resumedPage.FindName("MapCanvas")).Background).ImageSource;
            Assert.IsTrue(map.IsFrozen);
            Assert.AreEqual((1, 1), (map.PixelWidth, map.PixelHeight));
            var pixel = new byte[3];
            new FormatConvertedBitmap(map, PixelFormats.Bgr24, null, 0).CopyPixels(pixel, 3, 0);
            CollectionAssert.AreEqual(new byte[] { 0, 0, 255 }, pixel);
        }

        [STATestMethod]
        public void CancelOrUndecodableMapLeavesTheTitleReadyToRetry()
        {
            using var files = new ScenarioFiles();
            var presentation = Start(files);
            string broken = Path.Combine(files.DirectoryPath, "壊れた画像" + GameSaveArchive.Extension);
            string actual = Path.Combine(files.DirectoryPath, "正常" + GameSaveArchive.Extension);
            byte[] pngSignatureOnly = [137, 80, 78, 71, 13, 10, 26, 10];
            GameSaveArchive.Write(broken, presentation.GameInfo, [pngSignatureOnly], 1, showStationNames: true);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(presentation.MapImage));
            using var png = new MemoryStream();
            encoder.Save(png);
            GameSaveArchive.Write(actual, presentation.GameInfo, [png.ToArray()], 1, showStationNames: true);
            string? selection = null;
            var errors = new List<Exception>();
            var menu = Create<MainMenuPage>(null, null, (Func<string?>)(() => selection), (Action<Exception>)errors.Add);
            var frame = OpenMenu(menu);

            ClickContinue(menu);
            Assert.AreSame(menu, frame.Content);
            Assert.AreEqual(0, errors.Count);
            selection = broken;
            ClickContinue(menu);
            Assert.AreSame(menu, frame.Content);
            Assert.IsInstanceOfType<InvalidDataException>(errors.Single());
            StringAssert.Contains(errors[0].Message, "地図");

            selection = actual;
            ClickContinue(menu);
            Assert.IsInstanceOfType<GamePage>(frame.Content);
            Assert.AreEqual(1, errors.Count);
        }

        [STATestMethod]
        public void SwitchingAndContinuingSelectsTheMatchingImageAndTargetsAfterOriginalMapsAreDeleted()
        {
            using var source = new ScenarioFiles();
            using var target = new ScenarioFiles();
            source.ReplaceProperty("version:3", "version:3\nmap:2");
            source.ReplaceProperty("infoh:0", "infoh:1,4");
            string firstMapPath = Path.Combine(source.DirectoryPath, "map.bmp");
            string secondMapPath = Path.Combine(source.DirectoryPath, "map2.bmp");
            byte[] blue = File.ReadAllBytes(firstMapPath);
            blue[54] = 255;
            blue[56] = 0;
            File.WriteAllBytes(secondMapPath, blue);
            File.WriteAllText(Path.Combine(source.DirectoryPath, "town.csv"),
                "駅A,1,1,10,20,1000,10\n駅B,1,1,30,40,2000,20\n"
                + "駅C,2,1,10,20,1500,10\n駅D,2,1,30,40,1800,20\n共通,0,1,50,60,1000,10\n");
            File.WriteAllText(Path.Combine(source.DirectoryPath, "line.csv"),
                "第一,0,1,1,50,0\n第二,2,3,1,50,0\n連絡,1,2,1,50,0\n");
            var presentation = Start(source);
            var directPage = new GamePage(presentation.GameInfo);
            directPage.DrawMap();
            AssertMap(directPage, 1, ["駅A", "駅B", "共通"], "第一", [0, 0, 255]);
            Click(directPage, "NextMap");
            AssertMap(directPage, 2, ["駅C", "駅D", "共通"], "第二", [255, 0, 0]);
            File.Delete(firstMapPath);
            File.Delete(secondMapPath);
            string path = Path.Combine(target.DirectoryPath, "複数" + GameSaveArchive.Extension);
            var errors = new List<Exception>();
            var page = Create<GamePage>(presentation, true, false, (Func<string?>)(() => path), (Action<Exception>)errors.Add);
            page.DrawMap();
            AssertMap(page, 1, ["駅A", "駅B", "共通"], "第一", [0, 0, 255]);
            Click(page, "PreviousMap");
            AssertMap(page, 2, ["駅C", "駅D", "共通"], "第二", [255, 0, 0]);
            Click(page, "NextMap");
            AssertMap(page, 1, ["駅A", "駅B", "共通"], "第一", [0, 0, 255]);
            Click(page, "NextMap");
            Pump(page);
            var toolbar = (ToolBar)page.FindName("menu");
            toolbar.Items.OfType<Button>().Single(button => Equals(button.Content, "セーブ")).Command.Execute(null);
            Assert.AreEqual(0, errors.Count);
            var menu = Create<MainMenuPage>(null, null, (Func<string?>)(() => path), (Action<Exception>)errors.Add);
            var frame = OpenMenu(menu);
            ClickContinue(menu);
            Assert.AreEqual(0, errors.Count);
            Assert.IsInstanceOfType<GamePage>(frame.Content);
            var resumed = (GamePage)frame.Content;
            resumed.DrawMap();
            AssertMap(resumed, 2, ["駅C", "駅D", "共通"], "第二", [255, 0, 0]);
        }

        private static void AssertMap(GamePage page, int mapNumber, string[] stations, string line, byte[] expectedPixel)
        {
            Pump(page);
            Assert.AreEqual($"{mapNumber}/2", ((TextBlock)page.FindName("MapNumberLabel")).Text);
            var info = (StackPanel)page.FindName("MapInfoPanel");
            Assert.AreEqual(mapNumber == 1 ? HorizontalAlignment.Left : HorizontalAlignment.Right, info.HorizontalAlignment);
            Assert.AreEqual(mapNumber == 1 ? VerticalAlignment.Top : VerticalAlignment.Bottom, info.VerticalAlignment);
            var markers = (Canvas)page.FindName("StationMarkerCanvas");
            CollectionAssert.AreEqual(stations, markers.Children.OfType<FrameworkElement>()
                .Select(element => ((Station)element.DataContext).Name).ToArray());
            var visibleLines = (IEnumerable<Model.Line>)page.DataContext.GetType().GetProperty("Lines")!.GetValue(page.DataContext)!;
            Assert.AreEqual(line, visibleLines.Single().Name);
            var image = (BitmapSource)((ImageBrush)((Canvas)page.FindName("MapCanvas")).Background).ImageSource;
            var actual = new byte[3];
            new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0).CopyPixels(actual, 3, 0);
            CollectionAssert.AreEqual(expectedPixel, actual);
        }

        private static void Click(GamePage page, string name)
            => ((Button)page.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        private static ScenarioPresentation Start(ScenarioFiles files)
        {
            var presentation = ScenarioPresentation.LoadScenario(files.DirectoryPath);
            presentation.GameInfo.Difficulty = DifficultyLevelEnum.Normal;
            presentation.GameInfo.StartMode(presentation.GameInfo.Modes.Single());
            return presentation;
        }

        private static Frame OpenMenu(MainMenuPage menu)
        {
            var frame = new Frame();
            Assert.IsTrue(frame.Navigate(menu));
            Pump(menu);
            Assert.AreSame(menu, frame.Content);
            return frame;
        }

        private static void ClickContinue(MainMenuPage menu)
        {
            ((Button)menu.FindName("ContinueStart")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump(menu);
        }

        private static void Pump(DispatcherObject element)
            => element.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        private static T Create<T>(params object?[] arguments) => (T)Activator.CreateInstance(typeof(T),
            BindingFlags.Instance | BindingFlags.NonPublic, null, arguments, null)!;
    }
}
