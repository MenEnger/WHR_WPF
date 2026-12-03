using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ServicePlanTests
    {
        [TestMethod]
        public void ExplicitStopReusesReturnedStockWithoutClosingTheLineOrStoppingTheOtherService()
        {
            var game = Game();
            var line = Line(game);
            var target = Through(game, line);
            var unchanged = Through(game, line);
            var train = Stock(game, 2);
            var otherTrain = Stock(game, 1);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            unchanged.SettingComposition(otherTrain, 1, game);
            var quote = game.PreviewServicePlan([
                ServicePlanChange.Suspend(line), new ServicePlanChange(target, train, 60)
            ]);
            Assert.AreEqual(0L, quote.Cost);
            Assert.AreEqual(0, quote.Purchases.Length);
            Assert.AreSame(target, quote.Assignments[0].Change.Through);
            Assert.AreSame(line, quote.Assignments[1].Change.Line);
            Assert.AreEqual((60, 2), (quote.Assignments[1].PreviousTrips, quote.Assignments[1].PreviousUnits));
            Assert.AreEqual((60, 0, 1, 0), (line.runningPerDay, target.runningPerDay, unchanged.runningPerDay, train.HeldUnits));

            game.ApplyServicePlan(quote);
            Assert.AreEqual((0, 0, 60, 2, 1, 0), (line.runningPerDay, line.useCompositionNum,
                target.runningPerDay, target.useCompositionNum, unchanged.runningPerDay, train.HeldUnits));
            Assert.IsNull(line.useComposition);
            Assert.IsTrue(line.IsExist);
            Assert.IsFalse(line.IsSuspended);
            Assert.AreSame(otherTrain, unchanged.useComposition);
            Assert.AreEqual(DiagramType.LimittedExpressPrior, line.diagram);
        }

        [TestMethod]
        public void SharedSectionsAndPurchasesAreValidatedAsAWhole()
        {
            var game = Game();
            var shared = Line(game);
            var second = Line(game);
            var firstService = Through(game, shared);
            var secondService = Through(game, shared, second);
            var firstTrain = Stock(game, 1);
            var secondTrain = Stock(game, 0);
            game.genkaikyoyo = 0;
            var ordered = new ServicePlanChange[]
            {
                new(secondService, secondTrain, 60), new(firstService, firstTrain, 60)
            };
            var quote = game.PreviewServicePlan(ordered);
            Assert.AreEqual(2, quote.Purchases.Length);
            Assert.AreEqual(quote.Purchases.Sum(item => item.Cost), quote.Cost);
            Assert.IsTrue(quote.Cost > 0);
            game.Money = quote.Cost - 1;
            var previous = Snapshot();
            Assert.ThrowsException<MoneyShortException>(() => game.ApplyServicePlan(quote));
            Assert.AreEqual(previous, Snapshot());
            game.Money = quote.Cost;
            game.ApplyServicePlan(quote);

            Assert.AreEqual((60, 60, 0, 0, DiagramType.Regular, DiagramType.LimittedExpressPrior, 0L), Snapshot());

            (int, int, int, int, DiagramType, DiagramType, long) Snapshot() =>
                (firstService.runningPerDay, secondService.runningPerDay, firstTrain.HeldUnits, secondTrain.HeldUnits,
                    shared.diagram, second.diagram, game.Money);
        }

        [TestMethod]
        public void ChangingSharedLayoutCannotLeaveAnUneditedServiceShortOfItsAssignedUnits()
        {
            var game = Game();
            var line = Line(game);
            line.Distance = 45;
            var direct = Stock(game);
            var through = Through(game, line);
            var replacement = Stock(game);
            line.SettingComposition(direct, 60, DiagramType.LimittedExpressPrior, game);
            var before = (line.runningPerDay, line.useCompositionNum, line.diagram, direct.HeldUnits, game.Money);

            var error = Assert.ThrowsException<ServiceSettingRejectedException>(() =>
                game.PreviewServicePlan([new ServicePlanChange(through, replacement, 60)]));
            Assert.AreEqual(ServiceSettingRejectionReason.StockUnavailable, error.Failure.Reason);
            Assert.AreEqual(ServiceSettingTarget.Direct, error.Failure.Target);
            Assert.AreEqual(before, (line.runningPerDay, line.useCompositionNum, line.diagram, direct.HeldUnits, game.Money));
            Assert.IsNull(through.useComposition);
        }

        [TestMethod]
        public void StaleSuspensionCannotStopAReplacementServiceAtTheSameFrequency()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            var replacement = Stock(game);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            var quote = game.PreviewServicePlan([ServicePlanChange.Suspend(line)]);
            line.SettingComposition(replacement, 60, DiagramType.LimittedExpressPrior, game);
            var previous = (train.HeldUnits, replacement.HeldUnits, game.Money);

            Assert.ThrowsException<InvalidOperationException>(() => game.ApplyServicePlan(quote));
            Assert.AreSame(replacement, line.useComposition);
            Assert.AreEqual(60, line.runningPerDay);
            Assert.AreEqual(previous, (train.HeldUnits, replacement.HeldUnits, game.Money));
        }

        [TestMethod]
        public void FreightConsumesDirectCapacityButDoesNotPreventSuspendingAnExistingService()
        {
            var game = Game();
            var line = Line(game);
            var train = Stock(game);
            game.genkaikyoyo = 0;
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            line.kamotsuNumLastWeek = 500;
            var error = Assert.ThrowsException<ServiceSettingRejectedException>(() =>
                game.PreviewServicePlan([new ServicePlanChange(line, train, 60)]));
            Assert.AreEqual(ServiceSettingRejectionReason.FrequencyExceeded, error.Failure.Reason);
            Assert.AreEqual(60, line.runningPerDay);

            game.ApplyServicePlan(game.PreviewServicePlan([ServicePlanChange.Suspend(line)]));
            Assert.AreEqual((0, 10, 500, DiagramType.LimittedExpressPrior),
                (line.runningPerDay, train.HeldUnits, line.kamotsuNumLastWeek, line.diagram));
        }

        [TestMethod]
        public void RejectsDuplicateAndUnavailableTargetsBeforeMakingChanges()
        {
            var game = Game();
            var line = Line(game);
            var unavailable = Line(game, false);
            var train = Stock(game);
            var change = new ServicePlanChange(line, train, 60);
            Assert.ThrowsException<ArgumentException>(() => game.PreviewServicePlan([change, change]));
            var error = Assert.ThrowsException<ServiceSettingRejectedException>(() =>
                game.PreviewServicePlan([change, new ServicePlanChange(unavailable, train, 60)]));
            Assert.AreEqual(ServiceSettingRejectionReason.Unavailable, error.Failure.Reason);
            Assert.AreEqual((0, 0, 10), (line.runningPerDay, unavailable.runningPerDay, train.HeldUnits));
        }

        [TestMethod]
        public void RejectsThroughServiceWithZeroAverageSpeedBeforeAllocatingStock()
        {
            var game = Game();
            var line = Line(game);
            var through = Through(game, line);
            var train = Stock(game);
            train.BestSpeed = 1;
            var error = Assert.ThrowsException<ServiceSettingRejectedException>(() =>
                game.PreviewServicePlan([new ServicePlanChange(through, train, 2)]));
            Assert.AreEqual(ServiceSettingRejectionReason.Unavailable, error.Failure.Reason);
            Assert.AreEqual((0, 10, DiagramType.LimittedExpressPrior), (through.runningPerDay, train.HeldUnits, line.diagram));
        }
    }
}
