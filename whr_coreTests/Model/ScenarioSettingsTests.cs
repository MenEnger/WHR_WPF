namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ScenarioSettingsTests
    {
        [TestMethod]
        public void ParsedSettingsCanInitializeIndependentGamesWithoutFileAccess()
        {
            var settings = new ScenarioSettings
            {
                Version = 3, BasicYear = 1900, Season = SeasonEnum.Constantly, SteamYear = 1960,
                FarePerKm = 30, Rpm = 150, LineMakeCost = 200, TechCost = 180, MapCount = 2,
                SubsidyStartYear = 1900, SubsidyEndYear = 1920, SubsidyAmount = 300,
                MainMapPath = "利用側が解決する地図",
                InfoPosition = InfoPosiEnum.TopRight, MapInfoPositions = [InfoPosiEnum.TopRight, InfoPosiEnum.BottomLeft],
                WarPeriods = [new(1914, 1918, 125), new(1914, 1918, 150)],
            };
            var first = new GameInfo(new Random(1));
            var second = new GameInfo(new Random(1));
            first.InitializeScenarioSettings(settings);
            second.InitializeScenarioSettings(settings);

            Assert.AreEqual((3, 1900, SeasonEnum.Constantly, 1960, 30, 150, 200, 180),
                (first.ScenerioVersion, first.BasicYear, first.Season, first.SteamYear, first.FarePerKm,
                    first.Rpm, first.LineMakeCost, first.TechCost));
            Assert.AreEqual((1900, 1920, 300, 2, settings.MainMapPath, InfoPosiEnum.TopRight),
                (first.HojoStartYear, first.HojoEndYear, first.HojoAmount, first.Maps, first.MapImagePath, first.InfoPosi));
            CollectionAssert.AreEqual(new[] { (1914, 1918, 125), (1914, 1918, 150) },
                first.warModeList.Select(item => (item.StartYear, item.EndYear, item.kamotsuIndex)).ToArray());
            first.warModeList[0].StartYear = 2000;
            first.MapInfoPositions[0] = InfoPosiEnum.BottomLeft;
            Assert.AreEqual((1914, InfoPosiEnum.TopRight), (second.warModeList[0].StartYear, second.MapInfoPositions[0]));

            Assert.ThrowsException<InvalidOperationException>(() => first.InitializeScenarioSettings(settings with { BasicYear = 1800 }));
            Assert.AreEqual(1900, first.BasicYear);
        }
    }
}
