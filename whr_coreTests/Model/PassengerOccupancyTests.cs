using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class PassengerOccupancyTests
    {
        [DataTestMethod]
        [DataRow(429_496, 255_652)]
        [DataRow(429_497, 255_652)]
        [DataRow(500_000, 297_619)]
        [DataRow(1_000_000, 595_238)]
        [DataRow(1_000_001, 591_667)]
        public void ActualAndPredictedOccupancyPreserveTheIntegerFormula(int passengers, int expected)
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            line.SettingComposition(train, 1, DiagramType.Regular, game);
            line.passengersLastWeek = passengers;

            Assert.AreEqual(expected, line.Josharitsu);
            Assert.AreEqual(expected, line.PredicateJosharitsu(train, 1));
            Assert.AreEqual(0, line.PredicateJosharitsu(null!, 1));
            Assert.AreEqual(passengers, line.passengersLastWeek);
        }

        [TestMethod]
        public void DirectAndThroughCapacityCanTogetherExceedIntMaxValue()
        {
            var game = Game();
            var line = Line(game);
            var through = Through(game, line);
            var second = Through(game, line);
            var train = Stock(game);
            train.CarCount = 1_000_000;
            line.SettingComposition(train, 6, DiagramType.Regular, game);
            through.SettingComposition(train, 6, game);
            second.SettingComposition(train, 6, game);
            line.passengersLastWeek = int.MaxValue;

            Assert.AreEqual(564, line.Josharitsu);
            Assert.AreEqual(564, line.PredicateJosharitsu(train, 6));
            Assert.AreEqual(564, through.PredicateJosharitsu(train, 6)[line]);
            Assert.AreEqual(6, through.runningPerDay);

            // 乗客数の上限を検証するため、運賃をこの件と独立した安全な値にする。
            line.propertyType = LinePropertyType.Outskirts;
            game.FarePerKm = 0;
            line.CalcAndReflectIncome(game);
            Assert.AreEqual(int.MaxValue, line.passengersLastWeek);
        }

        [TestMethod]
        public void RetentionUsesTheExactOccupancyWhenThePublicPercentageIsSaturated()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            train.CarCount = 1;
            train.seat = SeatEnum.Rich;
            line.SettingComposition(train, 1, DiagramType.Regular, game);
            line.passengersLastWeek = int.MaxValue;
            Assert.AreEqual(int.MaxValue, line.Josharitsu);

            line.AdjustRetentionRate();

            Assert.AreEqual((10, 9996), (line.passengersLastWeek, line.retentionRate));
        }

        [DataTestMethod]
        [DataRow(336, 200, 336)]
        [DataRow(338, 201, 2400)]
        public void IncomeKeepsItsStrictlyAboveTwoHundredPercentThreshold(int passengers, int occupancy, int expected)
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            line.SettingComposition(train, 1, DiagramType.Regular, game);
            line.passengersLastWeek = passengers;
            Assert.AreEqual(occupancy, line.Josharitsu);

            line.CalcAndReflectIncome(game);

            Assert.AreEqual(expected, line.passengersLastWeek);
        }
    }
}
