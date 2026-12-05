using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ServiceSettingQuoteTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ExistingStockCanSwitchWithoutSpendingEvenWithNoFunds(bool through)
        {
            var game = Game();
            var line = Line(game);
            var keito = Through(game, line);
            var train = Stock(game, 2);
            game.Money = 0;
            var quote = through ? keito.PreviewServiceSetting(train, 60, game)
                : line.PreviewServiceSetting(train, 60, game);
            Assert.AreEqual((2, 0, 0L), (quote.RequiredUnits, quote.MissingUnits, quote.Cost));
            if (through) keito.ApplyServiceSetting(quote, game);
            else line.ApplyServiceSetting(quote, game);
            Assert.AreSame(train, through ? keito.useComposition : line.useComposition);
            Assert.AreEqual((0L, 0, 2), (game.Money, train.HeldUnits, through ? keito.useCompositionNum : line.useCompositionNum));
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void OnlyConfirmedApplicationBuysMissingUnitsAndChangesService(bool through)
        {
            var game = Game();
            var line = Line(game);
            var keito = Through(game, line);
            var old = Stock(game, 2);
            var replacement = Stock(game, 1);
            if (through) keito.SettingComposition(old, 60, game);
            else line.SettingComposition(old, 60, DiagramType.LimittedExpressPrior, game);
            var quote = through ? keito.PreviewServiceSetting(replacement, 110, game)
                : line.PreviewServiceSetting(replacement, 110, game);
            Assert.AreEqual((3, 2, 200L), (quote.RequiredUnits, quote.MissingUnits, quote.Cost));
            game.SpendMoney(game.Money - quote.Cost + 1);
            var previous = Snapshot();
            Assert.AreEqual((old, 2, 60, 0, 1, DiagramType.LimittedExpressPrior, 199L), previous);
            void Apply()
            {
                if (through) keito.ApplyServiceSetting(quote, game);
                else line.ApplyServiceSetting(quote, game);
            }
            var failure = Assert.ThrowsException<MoneyShortException>(Apply);
            Assert.AreEqual((200L, 199L), (failure.Failure.RequestedAmount, failure.Failure.AvailableMoney));
            Assert.AreEqual(previous, Snapshot());

            game.Money++;
            Apply();
            Assert.AreEqual((replacement, 3, 110, 2, 0, DiagramType.Regular, 0L), Snapshot());

            (IComposition Stock, int Used, int Frequency, int HeldOld, int HeldNew, DiagramType Diagram, long Money) Snapshot()
                => (through ? keito.useComposition : line.useComposition,
                    through ? keito.useCompositionNum : line.useCompositionNum,
                    through ? keito.runningPerDay : line.runningPerDay,
                    old.HeldUnits, replacement.HeldUnits, line.diagram, game.Money);
        }

        [TestMethod]
        public void ChangedPriceOrRouteOrderRejectsApprovalBeforeDebiting()
        {
            var game = Game();
            var first = Line(game);
            var second = Line(game);
            var keito = Through(game, first, second);
            var old = Stock(game);
            var replacement = Stock(game, 0);
            keito.SettingComposition(old, 60, game);
            var quote = keito.PreviewServiceSetting(replacement, 110, game);
            var previous = (game.Money, old.HeldUnits, replacement.HeldUnits, first.diagram, second.diagram, keito.runningPerDay);

            replacement.Price++;
            Assert.ThrowsException<InvalidOperationException>(() => keito.ApplyServiceSetting(quote, game));
            replacement.Price--;
            keito.route.Reverse();
            Assert.ThrowsException<InvalidOperationException>(() => keito.ApplyServiceSetting(quote, game));
            Assert.AreSame(old, keito.useComposition);
            Assert.AreEqual(previous, (game.Money, old.HeldUnits, replacement.HeldUnits, first.diagram, second.diagram, keito.runningPerDay));

            var revised = keito.PreviewServiceSetting(replacement, 110, game);
            keito.ApplyServiceSetting(revised, game);
            Assert.AreSame(replacement, keito.useComposition);
            Assert.AreEqual((DiagramType.Regular, DiagramType.Regular), (first.diagram, second.diagram));
        }

        [TestMethod]
        public void ThroughChangeRejectsWhenNewDiagramWouldLeaveAnExistingDirectServiceShort()
        {
            var game = Game();
            var line = Line(game);
            line.Distance = 45;
            var through = Through(game, line);
            var train = Stock(game);
            var replacement = Stock(game, 0);
            var approval = through.PreviewServiceSetting(replacement, 60, game);
            line.SettingComposition(train, 60, DiagramType.LimittedExpressPrior, game);
            var before = (game.Money, train.HeldUnits, replacement.HeldUnits, line.diagram, line.useCompositionNum);

            var midChange = Assert.ThrowsException<ServiceSettingRejectedException>(() => through.ApplyServiceSetting(approval, game));
            var preview = Assert.ThrowsException<ServiceSettingRejectedException>(() => through.PreviewServiceSetting(replacement, 60, game));
            Assert.AreEqual(midChange.Failure, preview.Failure);
            Assert.AreEqual(ServiceSettingTarget.Direct, preview.Failure.Target);
            Assert.AreEqual(ServiceSettingRejectionReason.StockUnavailable, preview.Failure.Reason);
            Assert.AreEqual(before, (game.Money, train.HeldUnits, replacement.HeldUnits, line.diagram, line.useCompositionNum));
            Assert.AreEqual(0, through.runningPerDay);

            var together = game.PreviewServicePlan([new(through, replacement, 60), new(line, train, 60)]);
            game.ApplyServicePlan(together);
            Assert.AreEqual(60, through.runningPerDay);
            Assert.AreEqual(line.CalcUseCompositionNum(train, 60, line.diagram), line.useCompositionNum);
        }

        [TestMethod]
        public void DirectChangeRejectsWhenNewDiagramWouldLeaveAnExistingThroughServiceShort()
        {
            var game = Game();
            var line = Line(game);
            line.Distance = 45;
            var through = Through(game, line);
            var train = Stock(game);
            var replacement = Stock(game);
            through.SettingComposition(train, 60, game);
            var before = (game.Money, train.HeldUnits, replacement.HeldUnits, line.diagram, through.useCompositionNum);

            var rejected = Assert.ThrowsException<ServiceSettingRejectedException>(() => line.PreviewServiceSetting(replacement, 60, game));
            Assert.AreEqual(ServiceSettingTarget.Through, rejected.Failure.Target);
            Assert.AreEqual(ServiceSettingRejectionReason.StockUnavailable, rejected.Failure.Reason);
            Assert.AreEqual(before, (game.Money, train.HeldUnits, replacement.HeldUnits, line.diagram, through.useCompositionNum));
            Assert.AreEqual(0, line.runningPerDay);
            var smaller = line.PreviewServiceSetting(replacement, 1, game);
            line.ApplyServiceSetting(smaller, game);
            Assert.AreEqual(1, line.runningPerDay);
            Assert.AreEqual(before.Item5, through.useCompositionNum);
        }

        [TestMethod]
        public void TwoThroughServicesSharingAnUpgradedDiagramCheckTheUneditedAllocation()
        {
            var game = Game();
            var line = Line(game);
            line.Distance = 45;
            var retained = Through(game, line);
            retained.Name = "既存系統";
            var edited = Through(game, line);
            var first = Stock(game);
            var second = Stock(game);
            retained.SettingComposition(first, 60, game);
            var before = (game.Money, first.HeldUnits, second.HeldUnits, line.diagram, retained.useCompositionNum);

            var rejected = Assert.ThrowsException<ServiceSettingRejectedException>(() => edited.SettingComposition(second, 60, game));
            Assert.AreEqual("既存系統", rejected.Failure.TargetName);
            Assert.AreEqual(ServiceSettingTarget.Through, rejected.Failure.Target);
            Assert.AreEqual(ServiceSettingRejectionReason.StockUnavailable, rejected.Failure.Reason);
            Assert.AreEqual(before, (game.Money, first.HeldUnits, second.HeldUnits, line.diagram, retained.useCompositionNum));
            Assert.AreEqual(0, edited.runningPerDay);
        }

        [TestMethod]
        public void ThroughCapacityRejectionLeavesEarlierCandidateChangesUnapplied()
        {
            var game = Game();
            var first = Line(game);
            var second = Line(game);
            second.diagram = DiagramType.Parallel;
            var keito = Through(game, first, second);
            var train = Stock(game);
            var failure = Assert.ThrowsException<ServiceSettingRejectedException>(() => keito.PreviewServiceSetting(train, 1000, game));
            Assert.AreEqual(ServiceSettingRejectionReason.FrequencyExceeded, failure.Failure.Reason);
            Assert.AreEqual((DiagramType.LimittedExpressPrior, DiagramType.Parallel), (first.diagram, second.diagram));
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void QuotedPurchaseUsesFullLongPriceForBothBuiltInCompositionTypes(bool defaultStock)
        {
            var game = Game();
            var route = Line(game);
            var steam = Stock(game, 0);
            steam.Price = 1_500_000_000;
            IComposition train = defaultStock ? steam : new Composition
            {
                Vehicles = new() { [new Car { money = steam.Price }] = 1 },
                BestSpeed = steam.BestSpeed, Type = steam.Type, Power = steam.Power, Gauge = steam.Gauge
            };
            var quote = route.PreviewServiceSetting(train, 60, game);
            Assert.AreEqual(3_000_000_000L, quote.Cost);
            game.Money += quote.Cost;
            route.ApplyServiceSetting(quote, game);
            Assert.AreEqual((1_000_000L, 2, 0), (game.Money, route.useCompositionNum, train.HeldUnits));
        }
    }
}
