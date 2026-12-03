using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class HeadlessJourneyTests
    {
        [TestMethod]
        public void ScheduledOperationsReplaySharedStockAndReturnItOnSuspension()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("money:5000", "money:10000000\nmmoney:1");
            (int Week, Action<GameInfo> Apply)[] operations =
            {
                (1, game =>
                {
                    game.lines.Single().Construct(60, RailTypeEnum.Iron, false,
                        RailGaugeEnum.Narrow, 1, TaihisenEnum.Every20km, game);
                    game.DevelopVehicle("蒸気車", 40, PowerEnum.Steam, CarGaugeEnum.Narrow, SeatEnum.Semi, CarTiltEnum.None);
                    var stock = game.CreateComposition("共用編成", new Dictionary<Car, int> { [game.vehicles.Single()] = 1 });
                    stock.Purchase(game, 5);
                }),
                (1, game =>
                {
                    var line = game.lines.Single();
                    var through = game.diagrams.Single();
                    var stock = game.compositions.Single();
                    Assert.AreSame(line, through.route.Single());
                    Assert.AreSame(through, line.belongingKeitoDiagrams.Single());
                    long before = game.Money;
                    var directQuote = line.PreviewServiceSetting(stock, 3, game);
                    Assert.AreEqual((0, 0L), (directQuote.MissingUnits, directQuote.Cost));
                    line.ApplyServiceSetting(directQuote, game);
                    var throughQuote = through.PreviewServiceSetting(stock, 2, game);
                    Assert.AreEqual((0, 0L), (throughQuote.MissingUnits, throughQuote.Cost));
                    through.ApplyServiceSetting(throughQuote, game);
                    Assert.AreEqual(before, game.Money);
                    Assert.AreSame(stock, line.useComposition);
                    Assert.AreSame(stock, through.useComposition);
                    Assert.IsTrue(line.useCompositionNum > 0 && through.useCompositionNum > 0);
                    Assert.AreEqual(5, stock.HeldUnits + line.useCompositionNum + through.useCompositionNum);
                }),
                (2, game =>
                {
                    Assert.AreEqual((1880, 1, 2), (game.Year, game.Month, game.Week));
                    var line = game.lines.Single();
                    Assert.IsTrue(line.incomeLastWeek > 0);
                    line.ReduceOrRemoveLane(game);
                }),
            };

            var first = ScenarioOperationRunner.Run(files.DirectoryPath, 0, DifficultyLevelEnum.Normal, new Random(73), 2, operations);
            var second = ScenarioOperationRunner.Run(files.DirectoryPath, 0, DifficultyLevelEnum.Normal, new Random(73), 2, operations);

            Assert.AreEqual(2, first.WeeklyEvents.Count);
            Assert.AreEqual(new GoalsAchievedEvent(1920, 2300), first.WeeklyEvents[0].Single());
            Assert.AreEqual(0, first.WeeklyEvents[1].Count);
            Assert.AreEqual(first.WeeklyEvents.Count, second.WeeklyEvents.Count);
            for (int i = 0; i < first.WeeklyEvents.Count; i++)
            {
                CollectionAssert.AreEqual(first.WeeklyEvents[i].ToArray(), second.WeeklyEvents[i].ToArray());
            }

            var line = first.Game.lines.Single();
            var through = first.Game.diagrams.Single();
            Assert.AreEqual((1880, 1, 3), (first.Game.Year, first.Game.Month, first.Game.Week));
            Assert.IsTrue(line.IsSuspended);
            Assert.AreSame(line, through.route.Single());
            Assert.IsNull(line.useComposition);
            Assert.IsNull(through.useComposition);
            Assert.AreEqual((0, 0, 0, 0, 0L), (line.runningPerDay, line.useCompositionNum,
                through.runningPerDay, through.useCompositionNum, line.incomeLastWeek));
            Assert.AreEqual(5, first.Game.compositions.Single().HeldUnits);
            Assert.AreEqual(
                (first.Game.Money, line.totalBalance, first.Game.compositions.Single().HeldUnits),
                (second.Game.Money, second.Game.lines.Single().totalBalance, second.Game.compositions.Single().HeldUnits));
        }

        [TestMethod]
        public void ScenarioEmitsTechnologyGoalAndWartimeEventsAcrossTwoYears()
        {
            using var files = new ScenarioFiles();
            files.ReplaceProperty("steamyear:0", "steamyear:1881");
            files.ReplaceProperty("#mode:検証", "warmode:1881,1882,120\n#mode:検証");
            files.ReplaceProperty("myear:1920", "myear:1880\nmtec:1,45");
            var game = ScenerioLoadUtil.LoadFile(files.DirectoryPath, null!, new Random(73));
            game.Difficulty = DifficultyLevelEnum.Normal;
            var mode = game.Modes.Single();
            game.StartMode(mode);

            // 最初の週に蒸気を45まで開発して目標を達成し、元の期限を越えて遊べる。
            long initialMoney = game.Money;
            game.SetSteamInvestment(InvestmentAmountEnum.OK5);
            CollectionAssert.AreEqual(new GameEvent[]
            {
                new EngineDevelopedEvent(PowerEnum.Steam, EngineDevelopmentKind.SpeedImproved, 40, 45),
                new GoalsAchievedEvent(1880, 2300),
            }, game.NextWeek());
            Assert.AreEqual((45, 2300), (game.genkaiJoki, game.MYear));
            Assert.AreEqual(initialMoney + 10 - (int)InvestmentAmountEnum.OK5, game.Money);
            game.SetSteamInvestment(InvestmentAmountEnum.Nothing);

            AdvanceWeeksWithoutEvents(game, 46);
            Assert.AreEqual((1880, 12, 4), (game.Year, game.Month, game.Week));
            Assert.IsNull(game.modss);
            CollectionAssert.AreEqual(new GameEvent[]
            {
                new SteamAvailabilityEndedEvent(1881),
                new WarStartedEvent(1881, 1882, 120),
            }, game.NextWeek());
            Assert.AreEqual((1881, 1, 1), (game.Year, game.Month, game.Week));
            Assert.AreSame(game.warModeList.Single(), game.modss);
            Assert.IsFalse(game.IsSteamAvailable());

            AdvanceWeeksWithoutEvents(game, 47);
            Assert.AreEqual((1881, 12, 4), (game.Year, game.Month, game.Week));
            Assert.AreSame(game.warModeList.Single(), game.modss);
            CollectionAssert.AreEqual(new GameEvent[] { new WarEndedEvent(1881, 1882, 120) }, game.NextWeek());
            Assert.AreEqual((1882, 1, 1), (game.Year, game.Month, game.Week));
            Assert.IsNull(game.modss);
        }

        private static void AdvanceWeeksWithoutEvents(GameInfo game, int weeks)
        {
            for (int i = 0; i < weeks; i++)
            {
                Assert.AreEqual(0, game.NextWeek().Count, $"{game.Year}年{game.Month}月第{game.Week}週");
            }
        }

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
