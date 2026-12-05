using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class AutomaticServicePlanTests
    {
        [TestMethod]
        public void NewLineGetsAnOfferWithoutWritingForecastIntoLastWeeksResults()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game, 0);
            long balance = game.Money;
            var quote = game.PreviewAutomaticServicePlan();
            var proposal = quote.Assignments.Single();
            Assert.AreSame(line, proposal.Change.Line);
            Assert.AreSame(train, proposal.Change.Composition);
            // 9km・平均54km/hなので、一編成が540分に54本走る。
            Assert.AreEqual(54, proposal.Change.RunningPerDay);
            Assert.AreEqual((1, 100L), (quote.Purchases.Single().Quantity, quote.Cost));
            Assert.AreEqual((0, 0, 0, balance), (line.passengersLastWeek, line.runningPerDay, train.HeldUnits, game.Money));

            game.Money = quote.Cost - 1;
            Assert.ThrowsException<MoneyShortException>(() => game.ApplyServicePlan(quote));
            Assert.AreEqual((0, 0, 0, 99L), (line.passengersLastWeek, line.runningPerDay, train.HeldUnits, game.Money));
            game.Money = quote.Cost;
            game.ApplyServicePlan(quote);
            Assert.AreEqual((0, proposal.Change.RunningPerDay, 1, 0L),
                (line.passengersLastWeek, line.runningPerDay, line.useCompositionNum, game.Money));
        }

        [TestMethod]
        public void SharedDemandIsCoveredByThroughServiceBeforeProposingDirectTrips()
        {
            var game = Game();
            var line = Line(game);
            var service = Through(game, line);
            var older = Stock(game);
            var newer = Stock(game);
            var quote = game.PreviewAutomaticServicePlan();
            Assert.AreSame(service, quote.Assignments.Single().Change.Through);
            Assert.AreSame(newer, quote.Assignments.Single().Change.Composition);
            Assert.AreEqual((0, 0, 10, 10), (line.runningPerDay, service.runningPerDay, older.HeldUnits, newer.HeldUnits));
        }

        [TestMethod]
        public void MissingCompatibleTrainRejectsTheWholeProposalWithoutClearingOriginalService()
        {
            var game = Game();
            var existing = Line(game);
            var unsupported = Line(game);
            unsupported.Type = RailTypeEnum.LinearMotor;
            var train = Stock(game, 4);
            existing.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            long balance = game.Money;
            var rejected = Assert.ThrowsException<ServiceSettingRejectedException>(() => game.PreviewAutomaticServicePlan());
            Assert.AreEqual(ServiceSettingRejectionReason.NoCompatibleComposition, rejected.Failure.Reason);
            Assert.AreSame(train, existing.useComposition);
            Assert.AreEqual((60, 2, 0, balance), (existing.runningPerDay, train.HeldUnits, unsupported.runningPerDay, game.Money));
        }

        [TestMethod]
        public void SkippedRunningThroughServiceKeepsItsStockAndTripsAfterSteamExpires()
        {
            var game = Game();
            var narrow = Line(game);
            var regular = Line(game);
            var through = Through(game, narrow, regular);
            var steam = Stock(game);
            steam.Gauge = null;
            through.ApplyServiceSetting(through.PreviewServiceSetting(steam, 2, game), game);
            var narrowDiesel = Stock(game);
            narrowDiesel.Power = PowerEnum.Diesel;
            var regularDiesel = Stock(game);
            regularDiesel.Power = PowerEnum.Diesel;
            regularDiesel.Gauge = CarGaugeEnum.Regular;

            game.Year = game.SteamYear;
            var impact = regular.ConstructWithServiceSuspensions(60, RailTypeEnum.Iron, false, RailGaugeEnum.Regular, 2, regular.taihisen, game);
            Assert.AreEqual(0, impact.SuspendedThroughNames.Length);
            var previous = (through.runningPerDay, through.useCompositionNum, steam.HeldUnits);

            var quote = game.PreviewAutomaticServicePlan();
            Assert.AreEqual(through.Name, quote.SkippedThroughServices.Single().TargetName);
            Assert.IsTrue(quote.Assignments.Length > 0);
            game.ApplyServicePlan(quote);

            Assert.AreSame(steam, through.useComposition);
            Assert.AreEqual(previous, (through.runningPerDay, through.useCompositionNum, steam.HeldUnits));
        }

        [TestMethod]
        public void ZeroDemandKeepsAnExistingServiceAndAnUnlaidLineOutOfTheProposal()
        {
            var game = Game();
            var existing = Line(game);
            var unlaid = Line(game, false);
            existing.retentionRate = 0;
            var train = Stock(game);
            existing.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            game.ApplyServicePlan(game.PreviewAutomaticServicePlan());
            Assert.AreSame(train, existing.useComposition);
            Assert.AreEqual((60, 0, 8), (existing.runningPerDay, unlaid.runningPerDay, train.HeldUnits));
        }

        [TestMethod]
        public void LongRouteFindsTheFirstPositiveFrequencyEvenWhenOneTrainCannotRunIt()
        {
            var game = Game();
            var line = Line(game);
            line.Distance = 1500;
            var train = Stock(game);
            var quote = game.PreviewAutomaticServicePlan();
            var proposal = quote.Assignments.Single();
            Assert.AreSame(train, proposal.Change.Composition);
            Assert.IsTrue(proposal.Change.RunningPerDay > 0);
            Assert.IsTrue(proposal.RequiredUnits > 1);
        }

        [TestMethod]
        public void AtEightyPercentThirdPassRestoresTheTrainRemovedInTheSecondPass()
        {
            var game = Game();
            var line = Line(game);
            game.genkaikyoyo = 0;
            var train = Stock(game);
            long supply = train.PassengerCapacity * 3L * 54;
            int firstAtEighty = Enumerable.Range(1, 100_000).First(demand => demand * 5000L / 7 / supply == 80);
            line.passengersLastWeek = firstAtEighty - 1;
            var lower = game.PreviewAutomaticServicePlan().Assignments.Single();
            Assert.AreEqual((54, 1), (lower.Change.RunningPerDay, lower.RequiredUnits));
            line.passengersLastWeek++;
            var higher = game.PreviewAutomaticServicePlan().Assignments.Single();
            Assert.AreEqual((100, 2), (higher.Change.RunningPerDay, higher.RequiredUnits));
            Assert.AreEqual(0, line.runningPerDay);
        }

        [TestMethod]
        public void SharedTrackUsesFinalLayoutToReserveStockForBothThroughServices()
        {
            var game = Game();
            var line = Line(game);
            game.genkaikyoyo = 0;
            var first = Through(game, line);
            var second = Through(game, line);
            var train = Stock(game, 20);
            second.SettingComposition(train, 5, game);
            line.passengersLastWeek = 25_000;
            var quote = game.PreviewAutomaticServicePlan();
            CollectionAssert.AreEqual(new[] { first, second }, quote.Assignments.Select(item => item.Change.Through).ToArray());
            Assert.AreEqual((0, 5, DiagramType.LimittedExpressPrior), (first.runningPerDay, second.runningPerDay, line.diagram));

            game.ApplyServicePlan(quote);
            Assert.AreEqual(DiagramType.Parallel, line.diagram);
            Assert.IsTrue(line.Josharitsu < 80);
            foreach (var assignment in quote.Assignments)
            {
                var through = assignment.Change.Through;
                Assert.AreEqual(line.CalcUseCompositionNum(train, through.runningPerDay, line.diagram), through.useCompositionNum);
                Assert.AreEqual(assignment.RequiredUnits, through.useCompositionNum);
            }
            Assert.AreEqual(20, train.HeldUnits + first.useCompositionNum + second.useCompositionNum);
        }

        [TestMethod]
        public void BusyThroughServiceLeavesCapacityForTheExistingDirectService()
        {
            var game = Game();
            var line = Line(game);
            game.genkaikyoyo = 0;
            line.passengersLastWeek = 100_000;
            line.kamotsuNumLastWeek = 10;
            var through = Through(game, line);
            var train = Stock(game, 30);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            long balance = game.Money;

            var quote = game.PreviewAutomaticServicePlan();
            Assert.AreEqual((60, 0, 28, balance), (line.runningPerDay, through.runningPerDay, train.HeldUnits, game.Money));
            Assert.AreEqual(2, quote.Assignments.Length);
            game.ApplyServicePlan(quote);

            Assert.IsTrue(line.runningPerDay > 0);
            Assert.IsTrue(through.runningPerDay > 0);
            Assert.AreEqual(line.CalcGenkaiHonsuu(DiagramType.Parallel, 0),
                line.runningPerDay + through.runningPerDay + line.kamotsuNumLastWeek);
            Assert.AreEqual(30, train.HeldUnits + line.useCompositionNum + through.useCompositionNum);
            Assert.AreEqual(balance, game.Money);
        }

        [TestMethod]
        public void ExistingLowDemandServiceStillGetsAFullTrainsFrequencyWhenCapacityAllows()
        {
            var game = Game();
            var line = Line(game);
            line.passengersLastWeek = 1;
            var train = Stock(game, 3);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            var change = game.PreviewAutomaticServicePlan().Assignments.Single();
            Assert.AreEqual((54, 1, 60), (change.Change.RunningPerDay, change.RequiredUnits, line.runningPerDay));
        }

        [DataTestMethod]
        [DataRow(9, 240, DiagramType.Parallel)]
        [DataRow(10, 95, DiagramType.OverCrowded)]
        public void RetainedDirectServiceAndFreightConstrainThroughServiceAtPreviewAndApproval(int distance,
            int expectedFrequency, DiagramType expectedDiagram)
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var retained = Line(game);
            retained.Distance = distance;
            var busy = Line(game);
            retained.retentionRate = 0;
            retained.kamotsuNumLastWeek = 10;
            busy.passengersLastWeek = 100_000;
            var route = Through(game, retained, busy);
            var train = Stock(game, 40);
            retained.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            var quote = game.PreviewAutomaticServicePlan();
            var change = quote.Assignments.Single(item => ReferenceEquals(item.Change.Through, route));
            Assert.IsFalse(quote.Assignments.Any(item => ReferenceEquals(item.Change.Line, retained)));
            Assert.AreEqual(expectedFrequency, change.Change.RunningPerDay);
            retained.kamotsuNumLastWeek++;
            Assert.ThrowsException<ServiceSettingRejectedException>(() => game.ApplyServicePlan(quote));
            Assert.AreEqual((60, 0), (retained.runningPerDay, route.runningPerDay));
            retained.kamotsuNumLastWeek--;
            game.ApplyServicePlan(quote);
            Assert.AreEqual(expectedDiagram, retained.diagram);
            Assert.AreEqual(2, retained.useCompositionNum);
            Assert.AreEqual(retained.CalcGenkaiHonsuu(expectedDiagram, 0),
                retained.runningPerDay + route.runningPerDay + retained.kamotsuNumLastWeek);
        }

        [TestMethod]
        public void LaterServiceCannotSlowAnEarlierOnePastItsUnitLimit()
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var line = Line(game);
            line.Distance = 3100;
            line.passengersLastWeek = 100_000;
            var route = Through(game, line);
            var train = Stock(game, 2000);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);

            var quote = game.PreviewAutomaticServicePlan();
            Assert.AreEqual(2, quote.Assignments.Length);
            Assert.AreEqual((60, 0, DiagramType.LimittedExpressPrior), (line.runningPerDay, route.runningPerDay, line.diagram));
            game.ApplyServicePlan(quote);
            Assert.IsTrue(route.runningPerDay > 0 && route.useCompositionNum <= 1024);
            Assert.IsTrue(line.runningPerDay > 0 && line.useCompositionNum <= 500);
            Assert.IsTrue(line.runningPerDay + route.runningPerDay <= line.CalcGenkaiHonsuu(line.diagram, 0));
            Assert.AreEqual(2000, train.HeldUnits + line.useCompositionNum + route.useCompositionNum);
        }
    }
}
