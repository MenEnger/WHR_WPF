using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class LineCapacityUpgradeTests
    {
        [TestMethod]
        public void PassingLoopUpgradeUsesCurrentCostsAndPreservesBothServiceAllocations()
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var line = Line(game);
            line.LaneNum = 1;
            line.taihisen = TaihisenEnum.None;
            var train = Stock(game, 100);
            line.SettingComposition(train, 4, DiagramType.Regular, game);
            var through = Through(game, line);
            through.SettingComposition(train, 2, game);
            line.kamotsuNumLastWeek = 3;
            var service = (line.runningPerDay, line.useCompositionNum, through.runningPerDay, through.useCompositionNum, train.HeldUnits);
            long money = game.Money;
            long balance = line.totalBalance;

            var quote = line.PreviewCapacityUpgrade(game);
            Assert.AreEqual(new LineCapacityUpgrade(LineCapacityUpgradeKind.PassingLoops, 1, TaihisenEnum.Every5km,
                line.CalcTaihisenChangeCost(TaihisenEnum.Every5km, game), 5, 105), quote);
            Assert.AreEqual((TaihisenEnum.None, money, balance), (line.taihisen, game.Money, line.totalBalance));
            line.IncreaseCapacity(game, quote);

            Assert.AreEqual(quote.After, line.GetDirectServiceLimit(game));
            Assert.AreEqual(TaihisenEnum.Every5km, line.taihisen);
            Assert.AreEqual((money - quote.Cost, balance - quote.Cost), (game.Money, line.totalBalance));
            Assert.AreEqual(service, (line.runningPerDay, line.useCompositionNum, through.runningPerDay, through.useCompositionNum, train.HeldUnits));
            Assert.AreSame(train, line.useComposition);
            Assert.AreSame(train, through.useComposition);
        }

        [DataTestMethod]
        [DataRow(TaihisenEnum.None)]
        [DataRow(TaihisenEnum.Every20km)]
        public void DoubleTrackAddsTracksWhenPassingLoopsDoNotHelpOrAreAlreadyDense(TaihisenEnum loops)
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var line = Line(game);
            line.taihisen = loops;
            var quote = line.PreviewCapacityUpgrade(game);
            Assert.AreEqual(new LineCapacityUpgrade(LineCapacityUpgradeKind.AdditionalTracks, 4,
                TaihisenEnum.None, line.CalcAddLaneCost(game), 310, 620), quote);

            line.IncreaseCapacity(game, quote);
            Assert.AreEqual((4, TaihisenEnum.None, DiagramType.Parallel, 620),
                (line.LaneNum, line.taihisen, line.diagram, line.GetDirectServiceLimit(game)));
        }

        [TestMethod]
        public void ChangedQuoteShortageAndMissingLineLeaveTheCurrentEquipmentAndFundsIntact()
        {
            var game = Game();
            var line = Line(game);
            var quote = line.PreviewCapacityUpgrade(game);
            line.kamotsuNumLastWeek++;
            long money = game.Money;

            var expired = Assert.ThrowsException<LineEquipmentRejectedException>(() => line.IncreaseCapacity(game, quote));
            Assert.AreEqual(LineEquipmentRejectionReason.CapacityUpgradeUnavailable, expired.Failure.Reason);
            Assert.AreEqual((2, TaihisenEnum.Every20km, money, 0L), (line.LaneNum, line.taihisen, game.Money, line.totalBalance));

            game.Money = 0;
            Assert.ThrowsException<MoneyShortException>(() => line.IncreaseCapacity(game, line.PreviewCapacityUpgrade(game)));
            Assert.AreEqual((2, TaihisenEnum.Every20km, 0L, 0L), (line.LaneNum, line.taihisen, game.Money, line.totalBalance));
            line.IsExist = false;
            Assert.IsNull(line.PreviewCapacityUpgrade(game));
            Assert.AreEqual(0, line.GetDirectServiceLimit(game));
        }
    }
}
