using static whr_wpf.Model.Tests.CurrentBehaviorFixture;
using static whr_wpf.Model.Tests.WeeklyEventFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class MultiWeekAdvanceTests
    {
        [TestMethod]
        public void ThreeWeeksMatchManualAdvanceAcrossNewYearAndGoal()
        {
            static GameInfo Prepare()
            {
                var game = Game(new Random(73));
                var line = Line(game);
                line.SettingComposition(Stock(game), 3, DiagramType.Regular, game);
                game.Month = 12;
                game.Week = 3;
                game.SelectedMode.goalMoney = 1;
                game.SteamYear = 1881;
                return game;
            }

            var manual = Prepare();
            var expected = Enumerable.Range(0, 3).SelectMany(_ => manual.NextWeek()).ToArray();
            var game = Prepare();
            var advance = new MultiWeekAdvance(game, new(3, null, false, false));

            for (int week = 0; week < 4; week++) advance.AdvanceOneWeek();
            advance.Cancel();

            Assert.AreEqual(WeekAdvanceStopReason.WeekLimit, advance.StopReason);
            Assert.AreEqual(3, advance.CompletedWeeks);
            CollectionAssert.AreEqual(expected, advance.Events.ToArray());
            Assert.AreEqual(1, advance.Events.OfType<GoalsAchievedEvent>().Count());
            Assert.AreEqual((manual.Year, manual.Month, manual.Week, manual.Money, manual.MYear),
                (game.Year, game.Month, game.Week, game.Money, game.MYear));
            CollectionAssert.AreEqual(manual.stations.Select(station => station.Population).ToArray(),
                game.stations.Select(station => station.Population).ToArray());
            var expectedLine = manual.lines.Single();
            var actualLine = game.lines.Single();
            Assert.AreEqual((expectedLine.totalBalance, expectedLine.runningPerDay, expectedLine.useCompositionNum),
                (actualLine.totalBalance, actualLine.runningPerDay, actualLine.useCompositionNum));
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        public void ReachingTheExactFundsTargetStopsAtTheFirstMatchingBoundary(int weeks)
        {
            var game = Game();
            game.HojoStartYear = game.Year;
            game.HojoEndYear = game.Year;
            game.HojoAmount = 100;
            long target = game.Money + weeks * game.HojoAmount;
            var advance = new MultiWeekAdvance(game, new(1, target, false, false));

            advance.AdvanceOneWeek();

            // 資金と週数が同時に成立する場合は資金を終了理由にする。
            Assert.AreEqual(WeekAdvanceStopReason.TargetFunds, advance.StopReason);
            Assert.AreEqual(weeks, advance.CompletedWeeks);
            Assert.AreEqual(target, game.Money);
        }

        [TestMethod]
        public void NewYearAndTechnologyConditionsRetainAllEventsFromTheStoppingWeek()
        {
            var yearGame = SimultaneousEvents();
            var year = new MultiWeekAdvance(yearGame, new(null, null, true, true));
            var technology = new MultiWeekAdvance(SimultaneousEvents(), new(null, null, false, true));

            year.AdvanceOneWeek();
            technology.AdvanceOneWeek();

            Assert.AreEqual(WeekAdvanceStopReason.NewYear, year.StopReason);
            Assert.AreEqual((1881, 1, 1), (yearGame.Year, yearGame.Month, yearGame.Week));
            Assert.AreEqual(WeekAdvanceStopReason.TechnologyDevelopment, technology.StopReason);
            CollectionAssert.AreEqual(ExpectedEvents, year.Events.ToArray());
            CollectionAssert.AreEqual(ExpectedEvents, technology.Events.ToArray());
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        public void CancelPreservesOnlyCompletedWeeks(int weeks)
        {
            var game = Game();
            var advance = new MultiWeekAdvance(game, new(3, null, false, false));
            if (weeks == 1) advance.AdvanceOneWeek();

            advance.Cancel();
            advance.AdvanceOneWeek();

            Assert.AreEqual(WeekAdvanceStopReason.Cancelled, advance.StopReason);
            Assert.AreEqual(weeks, advance.CompletedWeeks);
            Assert.AreEqual(weeks + 1, game.Week);
        }

        [TestMethod]
        public void DeadlineKeepsCompletedNotificationsAndTheFailedWeeksPartialState()
        {
            var game = Game();
            game.Month = 12;
            game.Week = 3;
            game.MYear = 1880;
            game.SteamYear = 1881;
            game.weeklyInvestment.steam = InvestmentAmountEnum.MN2000;
            game.AccumulatedInvest.steam = 5000;
            var advance = new MultiWeekAdvance(game, new(6, null, false, false));

            for (int week = 0; week < 3; week++) advance.AdvanceOneWeek();
            advance.Cancel();

            CollectionAssert.AreEqual(new GameEvent[]
            {
                new EngineDevelopedEvent(PowerEnum.Steam, EngineDevelopmentKind.SpeedImproved, 40, 45),
            }, advance.Events.ToArray());
            Assert.AreEqual(1, advance.CompletedWeeks);
            Assert.AreEqual(WeekAdvanceStopReason.GameOver, advance.StopReason);
            Assert.AreEqual(new GameOverFailure(GameOverReason.DeadlineExceeded, 1881, 1880), advance.Failure);
            Assert.AreEqual((1881, 1, 1), (game.Year, game.Month, game.Week));
        }
    }
}
