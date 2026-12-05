using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class PublicJapanScenarioTests
    {
        [DataTestMethod]
        [DataRow("港と幹線の復興", 1955, 6)]
        [DataRow("列島物流の再編", 1985, 13)]
        public void PublishedScenarioSupportsConstructionServiceAndWeeklyRevenue(string modeName, int year, int operatingLines)
        {
            var game = ScenerioLoadUtil.LoadFile(Path.Combine(AppContext.BaseDirectory, "japan"),
                map => Assert.IsTrue(File.Exists(map)), new Random(73));
            Assert.AreEqual(41, game.stations.Count);
            Assert.AreEqual(56, game.lines.Count);
            AssertConnectedNetwork(game);
            Assert.AreEqual(3, game.Modes.Count);
            Assert.AreEqual(8, game.longwayList.Count);
            Assert.AreEqual(4, game.diagrams.Count);
            foreach (var demand in game.longwayList) AssertRoute(demand.start, demand.end, demand.route);
            foreach (var diagram in game.diagrams) AssertRoute(diagram.start, diagram.end, diagram.route);

            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single(mode => mode.Name == modeName));
            Assert.AreEqual((year, 1, 1), (game.Year, game.Month, game.Week));
            Assert.AreEqual(1955, game.BasicYear);
            Assert.AreEqual(operatingLines, game.lines.Count(line => line.IsExist && line.runningPerDay > 0));
            AssertPlannedConnections(game, "高崎", "東京", "新潟", "長野");
            AssertPlannedConnections(game, "宮崎", "大分", "鹿児島");
            AssertPlannedConnections(game, "益田", "鳥取", "下関");
            Assert.AreEqual("山陰本線", game.lines.Single(line => line.Start.Name == "益田" && line.End.Name == "下関").Name);
            Assert.IsTrue(game.lines.Any(line => line.Start.Name == "下関" && line.End.Name == "小倉"));
            AssertPlannedConnections(game, "新宮", "大阪", "名古屋");
            AssertPlannedConnections(game, "網走", "旭川", "釧路");
            Assert.AreEqual("釧網本線", game.lines.Single(line => line.Start.Name == "釧路" && line.End.Name == "網走").Name);
            var branch = game.lines.Single(line => line.Start.Name == "千葉" && line.End.Name == "東京");
            Assert.AreEqual("総武本線", branch.Name);
            Assert.IsFalse(branch.IsExist);
            long budget = game.Money;
            branch.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsTrue(game.Money < budget);
            var stock = game.compositions.Single(composition => composition.Name == (year == 1955 ? "予備客車" : "地域気動車"));
            var service = branch.PreviewServiceSetting(stock, 2, game);
            Assert.AreEqual(0, service.MissingUnits);
            branch.ApplyServiceSetting(service, game);

            var through = game.diagrams.Single(diagram => diagram.Name == "太平洋連絡急行");
            var throughStock = game.compositions.Single(composition => composition.Name == (year == 1955 ? "復興形客車" : "沿岸交流形"));
            var throughService = through.PreviewServiceSetting(throughStock, 1, game);
            Assert.AreEqual(0, throughService.MissingUnits);
            through.ApplyServiceSetting(throughService, game);

            game.NextWeek();
            Assert.AreEqual((year, 1, 2), (game.Year, game.Month, game.Week));
            Assert.AreEqual(2, branch.runningPerDay);
            Assert.IsTrue(branch.incomeLastWeek > 0);
            Assert.AreEqual(1, through.runningPerDay);

            var mountainLink = game.lines.Single(line => line.Start.Name == "甲府" && line.End.Name == "名古屋");
            Assert.AreEqual("中央本線", mountainLink.Name);
            Assert.IsFalse(mountainLink.IsExist);
            Assert.AreEqual(LinePropertyType.Alpine, mountainLink.propertyType);
            mountainLink.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsTrue(mountainLink.IsExist);
            Assert.IsTrue(game.lines.Any(line => line.Start.Name == "甲府" && line.End.Name == "長野"));
            Assert.IsFalse(game.lines.Any(line => (line.Start.Name == "長野" && line.End.Name == "名古屋") ||
                (line.Start.Name == "名古屋" && line.End.Name == "長野")));

            var hokurikuLink = game.lines.Single(line => line.Start.Name == "金沢" && line.End.Name == "長野");
            Assert.AreEqual("北陸新幹線", hokurikuLink.Name);
            Assert.IsFalse(hokurikuLink.IsExist);
            Assert.AreEqual(LinePropertyType.Alpine, hokurikuLink.propertyType);
            Assert.IsTrue(game.lines.Any(line => line.Start.Name == "新潟" && line.End.Name == "金沢"));
            Assert.IsTrue(game.lines.Any(line => line.Start.Name == "長野" && line.End.Name == "新潟"));
        }

        [TestMethod]
        public void MeijiStartsWithSteamAndCanExpandAndResume()
        {
            var game = StartMeiji();
            Assert.AreEqual((1880, 1880, 1912), (game.Year, game.BasicYear, game.MYear));
            CollectionAssert.AreEquivalent(new[] { ("東京", "横浜"), ("京都", "大阪") },
                game.lines.Where(line => line.IsExist).Select(line => (line.Start.Name, line.End.Name)).ToArray());
            Assert.IsTrue(game.lines.Where(line => line.IsExist).All(line =>
                !line.IsElectrified.GetValueOrDefault() && line.useComposition.Power == PowerEnum.Steam && line.runningPerDay > 0));
            var branch = game.lines.Single(line => line.Start.Name == "千葉" && line.End.Name == "東京");
            branch.Construct(45, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            var service = branch.PreviewServiceSetting(game.compositions.Single(), 2, game);
            Assert.AreEqual(0, service.MissingUnits);
            branch.ApplyServiceSetting(service, game);
            game.NextWeek();
            Assert.IsTrue(branch.incomeLastWeek > 0);

            var restored = GameInfo.RestoreSaveSnapshot(game.CaptureSaveSnapshot());
            Assert.AreEqual((1880, 1880, 1, 2, 1912), (restored.BasicYear, restored.Year, restored.Month, restored.Week, restored.MYear));
            Assert.AreEqual(2, restored.lines.Single(line => line.Name == "総武本線").runningPerDay);
        }

        [TestMethod]
        public void MeijiGoalMovesToFreeModeAndUnmetTargetStillExpires()
        {
            var reached = StartMeiji();
            reached.Money = reached.SelectedMode.goalMoney!.Value + 10000;
            Assert.IsTrue(reached.NextWeek().OfType<GoalsAchievedEvent>().Any());
            Assert.AreEqual(2300, reached.MYear);
            Assert.AreEqual(1880, GameInfo.RestoreSaveSnapshot(reached.CaptureSaveSnapshot()).BasicYear);

            var expired = StartMeiji();
            expired.Year = 1912;
            expired.Month = 12;
            expired.Week = 4;
            var error = Assert.ThrowsException<GameOverException>(() => expired.NextWeek());
            Assert.AreEqual(new GameOverFailure(GameOverReason.DeadlineExceeded, 1913, 1912), error.Failure);
        }

        private static GameInfo StartMeiji()
        {
            var game = ScenerioLoadUtil.LoadFile(Path.Combine(AppContext.BaseDirectory, "japan"));
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single(mode => mode.Name == "明治日本の鉄道開発"));
            return game;
        }

        private static void AssertPlannedConnections(GameInfo game, string stationName, params string[] expected)
        {
            var station = game.stations.Single(item => item.Name == stationName);
            var connections = game.lines.Where(line => line.Start == station || line.End == station).ToArray();
            Assert.IsTrue(connections.All(line => !line.IsExist));
            CollectionAssert.AreEquivalent(expected, connections.Select(line =>
                (line.Start == station ? line.End : line.Start).Name).ToArray());
        }

        private static void AssertConnectedNetwork(GameInfo game)
        {
            var first = game.stations.First();
            var reached = new HashSet<Station> { first };
            var pending = new Queue<Station>();
            pending.Enqueue(first);
            while (pending.TryDequeue(out var current))
            {
                foreach (var edge in game.lines.Where(line => line.Start == current || line.End == current))
                {
                    var neighbor = edge.Start == current ? edge.End : edge.Start;
                    if (reached.Add(neighbor)) pending.Enqueue(neighbor);
                }
            }
            CollectionAssert.AreEquivalent(game.stations.ToArray(), reached.ToArray());
        }

        private static void AssertRoute(Station start, Station end, IEnumerable<Line> route)
        {
            var current = start;
            foreach (var edge in route)
            {
                Assert.IsTrue(edge.Start == current || edge.End == current);
                current = edge.Start == current ? edge.End : edge.Start;
            }
            Assert.AreSame(end, current);
        }
    }
}
