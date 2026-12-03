using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class KeitoSpeedUpgradeTests
    {
        [TestMethod]
        public void BatchChargesTheExactTotalOnceAndUsesTheQuotedSpeedAtTheTrackLimit()
        {
            var game = Game();
            var narrow = Line(game);
            narrow.bestSpeed = 299;
            var ordinary = Line(game);
            ordinary.bestSpeed = 200;
            var capped = Line(game);
            capped.bestSpeed = 300;
            var usedUp = Line(game);
            usedUp.bestSpeedUpKaisu = 6;
            var keito = Through(game, narrow, ordinary, capped, usedUp, narrow);
            var train = Stock(game);
            keito.useComposition = train;
            keito.runningPerDay = 3;
            keito.useCompositionNum = 2;

            var quote = keito.PreviewSpeedUpgrade(game);
            CollectionAssert.AreEqual(new[] { narrow, ordinary }, quote.Sections.Select(section => section.Line).ToArray());
            CollectionAssert.AreEqual(new[] { 300, 220 }, quote.Sections.Select(section => section.After).ToArray());
            var priceReference = Line(game);
            priceReference.bestSpeed = 280;
            Assert.AreEqual(300, priceReference.GetSpeedUppedBestSpeed());
            Assert.AreEqual(priceReference.CalcSpeedUpCost(game), quote.Sections[0].Cost);
            Assert.AreEqual((299, 200), (narrow.bestSpeed, ordinary.bestSpeed));
            game.Money = quote.Cost;
            int payments = 0;
            game.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(GameInfo.Money)) payments++; };
            int held = train.HeldUnits;

            keito.IncreaseSpeed(game, quote);

            Assert.AreEqual((0L, 1), (game.Money, payments));
            Assert.AreEqual((300, 1, -quote.Sections[0].Cost), (narrow.bestSpeed, narrow.bestSpeedUpKaisu, narrow.totalBalance));
            Assert.AreEqual((220, 1, -quote.Sections[1].Cost), (ordinary.bestSpeed, ordinary.bestSpeedUpKaisu, ordinary.totalBalance));
            Assert.AreEqual((300, 0, 6), (capped.bestSpeed, capped.bestSpeedUpKaisu, usedUp.bestSpeedUpKaisu));
            Assert.AreEqual((3, 2, held), (keito.runningPerDay, keito.useCompositionNum, train.HeldUnits));
            Assert.AreSame(train, keito.useComposition);
        }

        [TestMethod]
        public void ShortFundsAndChangedEligibilityRejectTheWholeBatch()
        {
            var game = Game();
            var first = Line(game);
            var second = Line(game);
            var keito = Through(game, first, second);
            var quote = keito.PreviewSpeedUpgrade(game);
            Assert.IsTrue(quote.Cost > 0);
            game.Money = quote.Cost - 1;

            Assert.ThrowsException<MoneyShortException>(() => keito.IncreaseSpeed(game, quote));
            Assert.AreEqual((60, 60, 0L, 0L, quote.Cost - 1),
                (first.bestSpeed, second.bestSpeed, first.totalBalance, second.totalBalance, game.Money));

            second.bestSpeedUpKaisu = 5;
            var expired = Assert.ThrowsException<LineEquipmentRejectedException>(() => keito.IncreaseSpeed(game, quote));
            Assert.AreEqual(LineEquipmentRejectionReason.KeitoSpeedUpgradeUnavailable, expired.Failure.Reason);
            Assert.AreEqual((60, 60, 0, 5, quote.Cost - 1),
                (first.bestSpeed, second.bestSpeed, first.bestSpeedUpKaisu, second.bestSpeedUpKaisu, game.Money));
            first.IsExist = false;
            Assert.IsNull(keito.PreviewSpeedUpgrade(game));
        }
    }
}
