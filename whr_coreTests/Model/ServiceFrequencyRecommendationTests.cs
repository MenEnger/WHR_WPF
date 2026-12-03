using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ServiceFrequencyRecommendationTests
    {
        [TestMethod]
        public void DirectRecommendationUsesTheSameIntegerEightyPercentBoundaryAsTheLine()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            int supply = train.PassengerCapacity * 3;
            int firstOver = Enumerable.Range(1, 10000).First(demand => demand * 5000 / 7 / supply > 80);
            line.passengersLastWeek = firstOver - 1;
            Assert.AreEqual(80, line.PredicateJosharitsu(train, 1));
            Assert.AreEqual(1, game.RecommendServiceFrequency(line, train, []));

            line.passengersLastWeek++;
            Assert.AreEqual(81, line.PredicateJosharitsu(train, 1));
            Assert.AreEqual(2, game.RecommendServiceFrequency(line, train, []));
            Assert.AreEqual((0, 10), (line.runningPerDay, train.HeldUnits));
        }

        [TestMethod]
        public void ThroughRecommendationUsesTheMostDemandingSectionAndOtherDraftSupply()
        {
            var game = Game();
            var first = Line(game);
            var second = Line(game);
            var through = Through(game, first, second);
            var train = Stock(game);
            int supply = train.PassengerCapacity * 3;
            first.passengersLastWeek = 1;
            second.passengersLastWeek = Enumerable.Range(1, 10000).First(demand => demand * 5000 / 7 / (2 * supply) > 80);
            Assert.AreEqual(4, game.RecommendServiceFrequency(through, train, []));

            var otherDraft = new ServicePlanChange(second, train, 2);
            var ownDraft = new ServicePlanChange(through, train, 40);
            Assert.AreEqual(2, game.RecommendServiceFrequency(through, train, [otherDraft, ownDraft]));
            Assert.IsNull(game.RecommendServiceFrequency(second, train, [ownDraft]));
            Assert.AreEqual((0, 0, 10), (second.runningPerDay, through.runningPerDay, train.HeldUnits));
        }

        [TestMethod]
        public void NoDemandAndInfeasibleDemandHaveDistinctOutcomes()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            Assert.IsNull(game.RecommendServiceFrequency(line, train, []));

            line.passengersLastWeek = int.MaxValue;
            var error = Assert.ThrowsException<ServiceSettingRejectedException>(() => game.RecommendServiceFrequency(line, train, []));
            Assert.AreEqual(ServiceSettingRejectionReason.FrequencyExceeded, error.Failure.Reason);
            Assert.AreEqual(0, line.runningPerDay);
        }

        [DataTestMethod]
        [DataRow(500_000, 4)]
        [DataRow(1_000_000, 7)]
        [DataRow(1_000_001, 6)]
        public void RecommendationUsesLongArithmeticForHighDemand(int demand, int expected)
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            train.CarCount = 9_780;
            line.passengersLastWeek = demand;
            Assert.AreEqual(expected, game.RecommendServiceFrequency(line, train, []));
        }
    }
}
