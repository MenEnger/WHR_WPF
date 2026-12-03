namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ScenarioNetworkTests
    {
        private static ScenarioNetwork Network => new(
            [new("始点", 0, StationSize.Other, 10, 20, 100, 5), new("終点", 0, StationSize.Other, 30, 40, 200, 6)],
            [new("環状", 0, 0, LineGrade.Main, 10, default), new("連絡", 0, 1, LineGrade.Main, 20, default)],
            [new(0, 1, [1, 0, 1], false)],
            [new("順路", 0, 1, [1, 0, 1]), new("続行", 0, 1, [1])]);

        [TestMethod]
        public void BuildsIndependentGraphsAndPreservesRepeatedSectionsAndReverseLinks()
        {
            var first = new GameInfo();
            var second = new GameInfo();
            first.InitializeScenarioNetwork(Network);
            second.InitializeScenarioNetwork(Network);
            var loop = first.lines[0];
            var connection = first.lines[1];
            var service = first.diagrams[0];
            var other = first.diagrams[1];
            Assert.AreSame(first.stations[0], loop.Start);
            Assert.AreSame(loop.Start, loop.End);
            CollectionAssert.AreEqual(new[] { loop, loop, connection }, first.stations[0].BelongingLines);
            CollectionAssert.AreEqual(new[] { connection, loop, connection }, first.longwayList.Single().route);
            CollectionAssert.AreEqual(new[] { connection, loop, connection }, service.route);
            CollectionAssert.AreEqual(new[] { service, service, other }, connection.belongingKeitoDiagrams);
            Assert.IsFalse(first.longwayList.Single().isKamotuOperated);
            Assert.AreNotSame(connection, second.lines[1]);
            first.stations[0].Population = 0;
            Assert.AreEqual(100, second.stations[0].Population);
            Assert.ThrowsException<InvalidOperationException>(() => first.InitializeScenarioNetwork(Network));
            Assert.AreSame(loop, first.lines[0]);
        }

        [TestMethod]
        public void RejectsLastInvalidReferenceBeforeReplacingAnyLiveCollectionAndAllowsRetry()
        {
            var game = new GameInfo();
            var original = (game.stations, game.lines, game.longwayList, game.diagrams);
            var invalid = Network with { ThroughServices = [.. Network.ThroughServices, new("不正", 0, 1, [2])] };
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => game.InitializeScenarioNetwork(invalid));
            Assert.AreEqual(original, (game.stations, game.lines, game.longwayList, game.diagrams));
            game.InitializeScenarioNetwork(Network);
            Assert.AreEqual(2, game.diagrams.Count);
        }
    }
}
