using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class HeadlessJourneyTests
    {
        [TestMethod]
        public void ScenarioCanBuildAndOperateThroughYearEndThenSuspendWithoutUi()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:10000000");
            var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath, null!, new Random(73));
            game.Difficulty = DifficultyLevelEnum.Normal;
            game.StartMode(game.Modes.Single());

            var line = game.lines.Single();
            Assert.IsFalse(line.IsExist);
            long moneyBeforeBuilding = game.Money;
            long constructionCost = line.CalcConstructCost(60, 1, RailTypeEnum.Iron,
                RailGaugeEnum.Narrow, false, TaihisenEnum.Every20km, game);
            Assert.IsTrue(constructionCost > 0);
            line.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
            Assert.IsTrue(line.IsExist);
            Assert.AreEqual(constructionCost, moneyBeforeBuilding - game.Money);
            Assert.AreEqual(-constructionCost, line.totalBalance);

            game.DevelopVehicle("試験蒸気車", 40, PowerEnum.Steam, CarGaugeEnum.Narrow, SeatEnum.Semi, CarTiltEnum.None);
            var car = game.vehicles.Single();
            var composition = game.CreateComposition("試験編成", new Dictionary<Car, int> { [car] = 1 });
            Assert.AreSame(composition, game.compositions.Single());
            composition.Purchase(game, 5);
            line.SettingComposition(composition, 3, DiagramType.Regular, game);
            Assert.AreSame(composition, line.useComposition);
            Assert.AreEqual(3, line.runningPerDay);
            Assert.IsTrue(line.useCompositionNum > 0);
            Assert.AreEqual(5, composition.HeldUnits + line.useCompositionNum);

            var populationBefore = game.Ap;
            long moneyBeforeWeek = game.Money;
            long ledgerBeforeWeek = line.totalBalance;
            game.NextWeek();
            Assert.IsTrue(line.passengersLastWeek > 0);
            Assert.AreEqual(line.incomeLastWeek - line.outlayLastWeek, line.totalBalance - ledgerBeforeWeek);
            // シナリオの補助金10は会社の収入に入り、路線の収入には入らない。
            Assert.AreEqual(line.incomeLastWeek + 10, (long)game.income);
            Assert.AreEqual((long)game.income - game.outlay, game.Money - moneyBeforeWeek);

            // 最初の週送り込みで48週。暦を直接書き換えずに年次処理を通す。
            for (int week = 1; week < 48; week++) { game.NextWeek(); }
            Assert.AreEqual((1881, 1, 1), (game.Year, game.Month, game.Week));
            Assert.IsTrue(game.Ap > populationBefore);
            Assert.AreSame(composition, line.useComposition);
            Assert.AreEqual(5, composition.HeldUnits + line.useCompositionNum);

            line.ReduceOrRemoveLane(game);
            Assert.IsTrue(line.IsSuspended);
            Assert.IsNull(line.useComposition);
            Assert.AreEqual(5, composition.HeldUnits);
            game.NextWeek();
            Assert.AreEqual((0, 0, 0L), (line.runningPerDay, line.useCompositionNum, line.incomeLastWeek));
        }
    }
}
