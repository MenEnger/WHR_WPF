using whr_wpf.Util;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class SavedRandomStateTests
    {
        [TestMethod]
        public void VersionOneKeepsTheFirstBoundedFreightDrawFromSeedZero()
        {
            using var files = FreightScenario();
            var game = StartFreightService(files, initialState: new GameRandomState(1, 0, 90, 90, 90, 90));
            var fixedPrice = StartFreightService(files, new FixedFreightRandom());

            game.NextWeek();
            fixedPrice.NextWeek();

            // SplitMix64のseed 0の初回出力 E220A8397B1DCDAF は、35～45の範囲で36になる。
            Assert.AreEqual(0x9E3779B97F4A7C15UL, game.CaptureRandomState().GeneratorState);
            Assert.IsTrue(game.lines.Single().kamotsuNumLastWeek > 0);
            Assert.AreEqual(fixedPrice.lines.Single().incomeLastWeek, game.lines.Single().incomeLastWeek);
        }

        [TestMethod]
        public void RestoringAfterSeveralWeeksReplaysTheSubsequentAccountsAndPhases()
        {
            using var files = FreightScenario();
            var initial = new GameRandomState(1, 12345, 359.5, 20, 80, 260);
            var original = StartFreightService(files, initialState: initial);
            var continuation = StartFreightService(files, initialState: initial);
            for (int week = 0; week < 3; week++)
            {
                original.NextWeek();
                continuation.NextWeek();
            }

            var saved = original.CaptureRandomState();
            Assert.IsTrue(saved.FortyMonthPhase > 360);
            Assert.AreEqual(original.Money, continuation.Money);
            continuation.RestoreRandomState(initial);
            Assert.AreNotEqual(saved, continuation.CaptureRandomState());
            continuation.RestoreRandomState(saved);
            Assert.AreEqual(saved, continuation.CaptureRandomState());

            for (int week = 0; week < 6; week++)
            {
                CollectionAssert.AreEqual(original.NextWeek(), continuation.NextWeek());
                Assert.AreEqual(original.CaptureRandomState(), continuation.CaptureRandomState());
                Assert.AreEqual((original.Money, original.CalcEconomicIndex(), original.lines.Single().totalBalance),
                    (continuation.Money, continuation.CalcEconomicIndex(), continuation.lines.Single().totalBalance));
            }

            // 保存値はゲームの進行と独立しており、同じ時点の状態として再利用できる。
            Assert.AreNotEqual(saved, continuation.CaptureRandomState());
            continuation.RestoreRandomState(saved);
            Assert.AreEqual(saved, continuation.CaptureRandomState());
        }

        private static ScenarioFiles FreightScenario()
        {
            var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:10000000");
            return files;
        }

        private static GameInfo StartFreightService(ScenarioFiles files, Random? random = null, GameRandomState? initialState = null)
        {
            var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath, null!, random!);
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single());
            // 建設費も景気に依存するため、同条件の路線を敷設する前に位相をそろえる。
            if (initialState.HasValue) game.RestoreRandomState(initialState.Value);
            var line = game.lines.Single();
            line.Distance = 9;
            line.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            game.Kamotu = KamotsuEnum.EverIncrease;
            line.SettingComposition(Stock(game), 10, DiagramType.LimittedExpressPrior, game);
            return game;
        }

        private sealed class FixedFreightRandom : Random
        {
            public override int Next(int minValue, int maxValue) => minValue == 0 ? 90 : 36;
        }
    }
}
