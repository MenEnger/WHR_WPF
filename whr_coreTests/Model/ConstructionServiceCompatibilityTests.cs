using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class ConstructionServiceCompatibilityTests
    {
        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReconstructionOnlySuspendsServicesIncompatibleWithNewEquipment(bool changeToLinear)
        {
            var game = Game();
            var line = Line(game);
            line.IsElectrified = true;
            var through = Through(game, line);
            var electric = Stock(game);
            electric.Power = PowerEnum.Electricity;
            var diesel = Stock(game);
            diesel.Power = PowerEnum.Diesel;
            line.ApplyServiceSetting(line.PreviewServiceSetting(electric, 2, game), game);
            through.ApplyServiceSetting(through.PreviewServiceSetting(diesel, 2, game), game);
            int electricAfterReturn = electric.HeldUnits + line.useCompositionNum;
            int dieselHeld = diesel.HeldUnits;
            int dieselUnits = through.useCompositionNum;
            var type = changeToLinear ? RailTypeEnum.LinearMotor : RailTypeEnum.Iron;
            var notice = line.ConstructWithServiceSuspensions(60, type, changeToLinear ? null : false,
                changeToLinear ? null : RailGaugeEnum.Narrow, 2, line.taihisen, game);

            Assert.IsTrue(notice.DirectSuspended);
            Assert.AreEqual(electricAfterReturn, electric.HeldUnits);
            Assert.AreEqual((null, 0, 0), (line.useComposition, line.runningPerDay, line.useCompositionNum));
            if (changeToLinear)
            {
                CollectionAssert.AreEqual(new[] { through.Name }, notice.SuspendedThroughNames.ToArray());
                Assert.AreEqual((null, 0, 0), (through.useComposition, through.runningPerDay, through.useCompositionNum));
                Assert.AreEqual(dieselHeld + dieselUnits, diesel.HeldUnits);
            }
            else
            {
                Assert.AreEqual(0, notice.SuspendedThroughNames.Length);
                Assert.AreEqual((diesel, 2, dieselUnits, dieselHeld),
                    (through.useComposition, through.runningPerDay, through.useCompositionNum, diesel.HeldUnits));
            }
        }

        [TestMethod]
        public void FailedConstructionDoesNotSpendOrReturnSharedStockAndSuccessNotifiesAfterSuspension()
        {
            var game = Game();
            var line = Line(game);
            var through = Through(game, line);
            var stock = Stock(game);
            line.ApplyServiceSetting(line.PreviewServiceSetting(stock, 1, game), game);
            through.ApplyServiceSetting(through.PreviewServiceSetting(stock, 1, game), game);
            int held = stock.HeldUnits;
            long money = game.Money;
            long lineBalance = line.totalBalance;
            int notifications = 0;
            line.PropertyChanged += (_, _) =>
            {
                notifications++;
                Assert.AreEqual(RailGaugeEnum.Regular, line.gauge);
                Assert.AreEqual(0, line.runningPerDay + through.runningPerDay);
            };
            void Construct() => line.Construct(60, RailTypeEnum.Iron, true, RailGaugeEnum.Regular, 2, line.taihisen, game);

            game.Money = 0;
            Assert.ThrowsException<MoneyShortException>(Construct);
            Assert.AreEqual((held, lineBalance, 0, RailGaugeEnum.Narrow, 1, 1),
                (stock.HeldUnits, line.totalBalance, notifications, line.gauge, line.runningPerDay, through.runningPerDay));

            stock.Release(int.MaxValue - 1 - held);
            game.Money = money;
            Assert.ThrowsException<InvalidOperationException>(Construct);
            Assert.AreEqual((int.MaxValue - 1, money, lineBalance, 0, RailGaugeEnum.Narrow, 1, 1),
                (stock.HeldUnits, game.Money, line.totalBalance, notifications, line.gauge, line.runningPerDay, through.runningPerDay));
            stock.Use(1);
            Construct();
            Assert.AreEqual(int.MaxValue, stock.HeldUnits);
            Assert.AreEqual(2, notifications);
        }
    }
}
