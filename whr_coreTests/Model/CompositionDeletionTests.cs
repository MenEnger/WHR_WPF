namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class CompositionDeletionTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SellsTheExactDefinitionAndNotifiesOnlyAfterBothChanges(bool initial)
        {
            var game = new GameInfo();
            IComposition selected = initial
                ? new DefautltComposition { Name = "同名", Price = 19 }
                : new Composition { Name = "同名", Vehicles = new() { [new Car { money = 19 }] = 1 } };
            var other = new DefautltComposition { Name = "同名", Price = 19 };
            var last = new DefautltComposition();
            selected.Release(2);
            other.Release(5);
            game.compositions.AddRange([other, selected, last]);
            long initialFunds = game.Money;
            int notifications = 0;
            game.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName != nameof(GameInfo.Money)) return;
                notifications++;
                Assert.AreEqual(0, selected.HeldUnits);
                CollectionAssert.AreEqual(new IComposition[] { other, last }, game.compositions);
                Assert.AreEqual(initialFunds + 3, game.Money);
            };

            Assert.AreEqual(CompositionDeletionStatus.Allowed, game.CheckCompositionDeletion(selected, out var quote));
            Assert.AreEqual(new CompositionSaleQuote(2, 3), quote);
            Assert.AreEqual(CompositionDeletionStatus.Allowed, game.SellAndDeleteComposition(selected, quote));
            Assert.AreEqual(5, other.HeldUnits);
            Assert.AreEqual(1, notifications);
        }

        [TestMethod]
        public void UnstockedDefinitionDoesNotEvaluateItsPrice()
        {
            var game = new GameInfo();
            var selected = new Composition();
            game.compositions.Add(selected);
            long funds = game.Money;

            Assert.AreEqual(CompositionDeletionStatus.Allowed, game.SellAndDeleteComposition(selected, default));
            Assert.AreEqual(0, game.compositions.Count);
            Assert.AreEqual(funds, game.Money);
        }

        [DataTestMethod]
        [DataRow(0)]
        [DataRow(1)]
        [DataRow(2)]
        public void RejectsAReferenceAddedAfterConfirmationEvenWithNoService(int allocation)
        {
            var game = new GameInfo();
            var selected = new DefautltComposition { Price = 19 };
            selected.Release(2);
            game.compositions.Add(selected);
            Assert.AreEqual(CompositionDeletionStatus.Allowed, game.CheckCompositionDeletion(selected, out var quote));
            long funds = game.Money;

            if (allocation == 0) game.lines.Add(new Line { useComposition = selected });
            if (allocation == 1) game.diagrams.Add(new KeitoDiagram { useComposition = selected });
            if (allocation == 2) game.lines.Add(new Line
            {
                belongingKeitoDiagrams = [new KeitoDiagram { useComposition = selected }],
            });

            Assert.AreEqual(CompositionDeletionStatus.InUse, game.SellAndDeleteComposition(selected, quote));
            Assert.AreSame(selected, game.compositions.Single());
            Assert.AreEqual(2, selected.HeldUnits);
            Assert.AreEqual(funds, game.Money);
        }

        [TestMethod]
        public void RejectsChangedQuotesDuplicateRegistrationsAndOverflowBeforeSelling()
        {
            var game = new GameInfo();
            long funds = game.Money;
            var selected = new DefautltComposition { Price = 19 };
            selected.Release(2);
            game.compositions.Add(selected);
            Assert.AreEqual(CompositionDeletionStatus.Allowed, game.CheckCompositionDeletion(selected, out var quote));

            selected.Price = 29;
            Assert.AreEqual(CompositionDeletionStatus.QuoteChanged, game.SellAndDeleteComposition(selected, quote));
            selected.Price = 19;
            selected.Release(1);
            Assert.AreEqual(CompositionDeletionStatus.QuoteChanged, game.SellAndDeleteComposition(selected, quote));
            game.compositions.Add(selected);
            Assert.AreEqual(CompositionDeletionStatus.DuplicateRegistration, game.SellAndDeleteComposition(selected, quote));
            game.compositions.RemoveAt(1);
            Assert.AreEqual(CompositionDeletionStatus.NotRegistered,
                game.SellAndDeleteComposition(new DefautltComposition(), quote));
            Assert.AreEqual(funds, game.Money);
            game.Money = long.MaxValue;
            Assert.AreEqual(CompositionDeletionStatus.InvalidSale, game.SellAndDeleteComposition(selected, quote));
            Assert.AreSame(selected, game.compositions.Single());
            Assert.AreEqual(3, selected.HeldUnits);
            Assert.AreEqual(long.MaxValue, game.Money);
        }

        [TestMethod]
        public void RejectsAnOverflowingVehiclePriceEvenWhenItWrapsToPositive()
        {
            var game = new GameInfo();
            var selected = new Composition { Vehicles = new() { [new Car { money = int.MaxValue }] = 3 } };
            selected.Release(1);
            game.compositions.Add(selected);
            Assert.AreEqual(CompositionDeletionStatus.InvalidSale, game.CheckCompositionDeletion(selected, out _));
            Assert.AreEqual(1, selected.HeldUnits);
        }
    }
}
