using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class CompositionPurchaseLimitTests
    {
        [TestMethod]
        public void PurchaseCountsDirectAndSharedThroughStockAndCountsAThroughServiceOnce()
        {
            var game = Game();
            var first = Line(game);
            var second = Line(game);
            var through = Through(game, first, second);
            var train = Stock(game);
            first.ApplyServiceSetting(first.PreviewServiceSetting(train, 1, game), game);
            through.ApplyServiceSetting(through.PreviewServiceSetting(train, 1, game), game);
            // 戦時減便のように本数が0でも、未返却の編成は保有数に含む。
            through.runningPerDay = 0;
            var limit = int.MaxValue - train.HeldUnits - first.useCompositionNum - through.useCompositionNum;
            Assert.AreEqual(limit, game.GetCompositionPurchaseLimit(train));
            game.Money = (long)int.MaxValue * train.Price;
            train.Purchase(game, limit);
            var observed = new List<(int Lanes, int Surplus, int Direct, int Through)>();
            first.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(first.LaneNum))
                    observed.Add((first.LaneNum, train.HeldUnits, first.useCompositionNum, through.useCompositionNum));
            };
            first.ReduceOrRemoveLane(game);
            Assert.AreEqual(int.MaxValue, train.HeldUnits);
            Assert.AreEqual((0, 0), (first.useCompositionNum, through.useCompositionNum));
            Assert.AreEqual((1, int.MaxValue, 0, 0), observed.Single());
            second.ReduceOrRemoveLane(game);
            Assert.AreEqual(int.MaxValue, train.HeldUnits);
        }

        [TestMethod]
        public void ManualAndBatchQuotesRejectOnlyTheExcessPurchaseBeforeSpending()
        {
            var game = Game();
            var running = Line(game);
            var target = Line(game);
            var through = Through(game, target);
            var train = Stock(game, 1);
            running.ApplyServiceSetting(running.PreviewServiceSetting(train, 1, game), game);
            // 既存の運行に最大付近の編成を投入した整数境界の状態を用意する。
            running.useCompositionNum = int.MaxValue - 1;
            var direct = target.PreviewServiceSetting(train, 1, game);
            var indirect = through.PreviewServiceSetting(train, 1, game);
            var plan = game.PreviewServicePlan([new(target, train, 1)]);
            Assert.AreEqual((1, 1, 1), (direct.MissingUnits, indirect.MissingUnits, plan.Purchases.Single().Quantity));

            running.useCompositionNum++;
            var before = (game.Money, train.HeldUnits, running.useCompositionNum, target.diagram);
            Assert.ThrowsException<InvalidOperationException>(() => target.PreviewServiceSetting(train, 1, game));
            Assert.ThrowsException<InvalidOperationException>(() => through.PreviewServiceSetting(train, 1, game));
            Assert.ThrowsException<InvalidOperationException>(() => game.PreviewServicePlan([new(target, train, 1)]));
            Assert.ThrowsException<InvalidOperationException>(() => target.ApplyServiceSetting(direct, game));
            Assert.ThrowsException<InvalidOperationException>(() => through.ApplyServiceSetting(indirect, game));
            Assert.ThrowsException<InvalidOperationException>(() => game.ApplyServicePlan(plan));
            Assert.AreEqual(before, (game.Money, train.HeldUnits, running.useCompositionNum, target.diagram));
            Assert.IsNull(target.useComposition);
            Assert.IsNull(through.useComposition);
        }

        [TestMethod]
        public void MixedReturnsAreCheckedAsOneBeforeChangingEquipmentOrSpending()
        {
            var game = Game();
            var line = Line(game);
            var active = Through(game, line);
            var inactive = Through(game, line);
            var train = Stock(game);
            line.ApplyServiceSetting(line.PreviewServiceSetting(train, 1, game), game);
            active.ApplyServiceSetting(active.PreviewServiceSetting(train, 1, game), game);
            // 旧版の不整合を再現するため、割当てを動かさず余剰だけを境界へ置く。
            train.Release(int.MaxValue - 1 - train.HeldUnits);
            var before = (game.Money, line.totalBalance, line.gauge, line.LaneNum, train.HeldUnits,
                line.useCompositionNum, active.useCompositionNum);

            Assert.ThrowsException<InvalidOperationException>(() => line.ExpanseGauge(game));
            Assert.ThrowsException<InvalidOperationException>(() => line.ReduceOrRemoveLane(game));
            Assert.AreEqual(before, (game.Money, line.totalBalance, line.gauge, line.LaneNum, train.HeldUnits,
                line.useCompositionNum, active.useCompositionNum));
            Assert.ThrowsException<InvalidOperationException>(() => train.Release(2));
            Assert.AreEqual(before.HeldUnits, train.HeldUnits);

            train.Use(1);
            line.ExpanseGauge(game);
            Assert.AreEqual((RailGaugeEnum.Regular, int.MaxValue, 0, 0, 0),
                (line.gauge, train.HeldUnits, line.useCompositionNum, active.useCompositionNum, inactive.useCompositionNum));
        }

        [DataTestMethod]
        [DataRow(int.MaxValue - 1, true)]
        [DataRow(int.MaxValue, false)]
        public void InitialModeValidatesHeldAndInitiallyAssignedStock(int surplus, bool succeeds)
        {
            var game = UnstartedGame();
            var line = Line(game);
            var mode = game.Modes.Single();
            var train = new DefautltComposition
            {
                Name = "初期編成", BestSpeed = 60, CarCount = 1, Price = 100, Power = PowerEnum.Steam,
                Type = RailTypeEnum.Iron, Gauge = CarGaugeEnum.Narrow, seat = SeatEnum.Semi
            };
            train.Release(surplus);
            mode.DefautltCompositions.Add(train);
            mode.LineSettings.Add(new Mode.LineDefaultSetting
            {
                IsExist = true, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = false,
                bestSpeed = 60, LaneNum = 1, useComposition = train, runningPerDay = 1
            });

            if (succeeds)
            {
                game.StartMode(mode);
                Assert.AreEqual(0, game.GetCompositionPurchaseLimit(train));
                Assert.AreEqual(1, line.useCompositionNum);
            }
            else
            {
                Assert.ThrowsException<CannotContinueException>(() => game.StartMode(mode));
                Assert.IsFalse(game.HasStarted);
                Assert.AreEqual(0, game.compositions.Count);
            }
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void PurchaseReservesRoomForRunningStockAndSuspensionReturnsExactlyToTheLimit(bool defaultStock)
        {
            var game = Game();
            var line = Line(game);
            line.Construct(60, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1, line.taihisen, game);
            var template = Stock(game, 1);
            IComposition train = defaultStock ? template : new Composition
            {
                Name = "自作編成", BestSpeed = template.BestSpeed, Type = template.Type, Power = template.Power,
                Gauge = template.Gauge, Vehicles = new() { [new Car { money = 100 }] = 1 }
            };
            if (!defaultStock)
            {
                game.compositions.Add(train);
                game.BuyComposition(train, 1);
            }
            line.ApplyServiceSetting(line.PreviewServiceSetting(train, 1, game), game);
            game.Money = (long)int.MaxValue * train.Price;
            var before = (game.Money, train.HeldUnits, line.useCompositionNum, line.runningPerDay);

            Assert.ThrowsException<InvalidOperationException>(() => game.BuyComposition(train, int.MaxValue));
            Assert.AreEqual(before, (game.Money, train.HeldUnits, line.useCompositionNum, line.runningPerDay));
            game.BuyComposition(train, int.MaxValue - 1);
            Assert.AreEqual(int.MaxValue - 1, train.HeldUnits);

            line.ReduceOrRemoveLane(game);
            Assert.AreEqual((int.MaxValue, 0, 0, false, true),
                (train.HeldUnits, line.useCompositionNum, line.runningPerDay, line.IsExist, line.IsSuspended));
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void PurchaseAtStockCeilingSucceedsAndOverflowLeavesFundsAndStockUnchanged(bool defaultStock)
        {
            var game = Game();
            IComposition train = defaultStock ? Stock(game, 0) : new Composition
            {
                Vehicles = new() { [new Car { money = 100 }] = 1 }
            };
            game.Money = (long)int.MaxValue * train.Price + train.Price;
            game.BuyComposition(train, 1);
            long moneyBefore = game.Money;

            Assert.ThrowsException<InvalidOperationException>(() => game.BuyComposition(train, int.MaxValue));
            Assert.AreEqual((1, moneyBefore), (train.HeldUnits, game.Money));

            game.BuyComposition(train, int.MaxValue - 1);
            Assert.AreEqual((int.MaxValue, (long)train.Price), (train.HeldUnits, game.Money));
            Assert.ThrowsException<InvalidOperationException>(() => game.BuyComposition(train, 1));
            Assert.AreEqual((int.MaxValue, (long)train.Price), (train.HeldUnits, game.Money));
        }
    }
}
