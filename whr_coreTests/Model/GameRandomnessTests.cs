using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class GameRandomnessTests
    {
        [TestMethod]
        public void DrawsInitialPhasesInOrderAndOnePricePerWeekEvenWithoutFreight()
        {
            var random = new ScriptedRandom(new[] { 0, 90, 180, 359 }.Concat(Enumerable.Repeat(35, 12)));
            var game = UnstartedGame(random);
            CollectionAssert.AreEqual(Enumerable.Repeat((0, 360), 4).ToArray(), random.Ranges.ToArray());
            game.StartMode(game.Modes.Single());
            Assert.AreEqual(4, random.Ranges.Count);
            Assert.AreEqual(107, game.CalcEconomicIndex());

            for (int i = 1; i <= 12; i++)
            {
                game.NextWeek();
                Assert.AreEqual(4 + i, random.Ranges.Count);
                Assert.AreEqual((35, 46), random.Ranges[^1]);
            }

            // 位相ごとに周期が異なるので、週を進めた指数で初期位相の適用順も検査する。
            Assert.AreEqual(104, game.CalcEconomicIndex());
        }

        [TestMethod]
        public void FreightPriceBoundsAffectWeeklyIncomeAndBalance()
        {
            static (GameInfo Game, Line Line, long MoneyBefore) RunWeek(int price)
            {
                var game = Game(new ScriptedRandom(new[] { 90, 90, 90, 90, price }));
                var line = Line(game);
                game.Kamotu = KamotsuEnum.EverIncrease;
                foreach (var town in game.stations) { town.KamotsuKibo = 10; }
                line.SettingComposition(Stock(game), 10, DiagramType.LimittedExpressPrior, game);
                game.longwayList.Add(new Longway { start = line.Start, end = line.End, route = new List<Line> { line } });
                long moneyBefore = game.Money;
                game.NextWeek();
                return (game, line, moneyBefore);
            }

            var low = RunWeek(35);
            var high = RunWeek(45);
            Assert.AreEqual(22, low.Line.kamotsuNumLastWeek);
            Assert.AreEqual(22, high.Line.kamotsuNumLastWeek);
            // 22本・9kmでは最低単価と最高単価の貨物収入が32と41になる。
            Assert.AreEqual(9L, high.Line.incomeLastWeek - low.Line.incomeLastWeek);
            Assert.AreEqual(9L, high.Line.totalBalance - low.Line.totalBalance);
            Assert.AreEqual(9L, (high.Game.Money - high.MoneyBefore) - (low.Game.Money - low.MoneyBefore));
        }

        [TestMethod]
        public void InvalidOrExternallyInjectedStateCannotBeRestored()
        {
            var game = new GameInfo();
            var original = game.CaptureRandomState();
            Assert.AreEqual(1, original.Version);
            Assert.IsTrue(original.FortyMonthPhase is >= 0 and < 360 && original.SixtyYearPhase is >= 0 and < 360);

            Assert.ThrowsException<ArgumentException>(() => game.RestoreRandomState(original with { Version = 2, GeneratorState = 0 }));
            Assert.AreEqual(original, game.CaptureRandomState());
            Assert.ThrowsException<ArgumentException>(() => game.RestoreRandomState(original with
            {
                GeneratorState = original.GeneratorState ^ 1UL,
                FortyMonthPhase = original.FortyMonthPhase + 1,
                TwentyYearPhase = double.NaN,
            }));
            Assert.AreEqual(original, game.CaptureRandomState());

            var injected = new GameInfo(new ScriptedRandom([90, 90, 90, 90]));
            Assert.ThrowsException<NotSupportedException>(() => injected.CaptureRandomState());
            Assert.ThrowsException<NotSupportedException>(() => injected.RestoreRandomState(original));
        }

        private sealed class ScriptedRandom(IEnumerable<int> values) : Random
        {
            private readonly Queue<int> values = new(values);
            public List<(int Min, int Max)> Ranges { get; } = new();

            public override int Next(int minValue, int maxValue)
            {
                Ranges.Add((minValue, maxValue));
                return values.Dequeue();
            }
        }
    }
}
