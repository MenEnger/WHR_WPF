using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class CompositionPurchaseLimitTests
    {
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
