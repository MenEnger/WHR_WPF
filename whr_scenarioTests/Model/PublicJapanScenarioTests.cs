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
            Assert.AreEqual(36, game.stations.Count);
            Assert.AreEqual(44, game.lines.Count);
            AssertConnectedNetwork(game);
            Assert.AreEqual(2, game.Modes.Count);
            Assert.AreEqual(8, game.longwayList.Count);
            Assert.AreEqual(4, game.diagrams.Count);
            foreach (var demand in game.longwayList) AssertRoute(demand.start, demand.end, demand.route);
            foreach (var diagram in game.diagrams) AssertRoute(diagram.start, diagram.end, diagram.route);

            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single(mode => mode.Name == modeName));
            Assert.AreEqual((year, 1, 1), (game.Year, game.Month, game.Week));
            Assert.AreEqual(operatingLines, game.lines.Count(line => line.IsExist && line.runningPerDay > 0));
            var branch = game.lines.Single(line => line.Name == "首都東線");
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
