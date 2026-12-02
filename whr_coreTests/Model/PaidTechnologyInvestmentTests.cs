using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class PaidTechnologyInvestmentTests
    {
        [TestMethod]
        public void CountsOnlyChargesAndKeepsTheExistingProgressBaseline()
        {
            var game = GameWithAllDepartmentsAvailable();
            var progress = game.AccumulatedInvest;
            long funds = game.Money;
            game.SetSteamInvestment(InvestmentAmountEnum.MN2000);
            game.SetElectricInvestment(InvestmentAmountEnum.MN5000);
            game.SetDieselInvestment(InvestmentAmountEnum.OK1);
            game.SetLinearInvestment(InvestmentAmountLinearEnum.OK10);
            game.SetNewPlanInvestment(InvestmentAmountEnum.OK5);

            Assert.AreEqual(default(InvestmentAmountAccumulated), game.PaidTechnologyInvestment);
            Assert.AreEqual(funds, game.Money);
            long[] perWeek = [200, 500, 1000, 10000, 5000];
            for (int week = 1; week <= 2; week++)
            {
                game.NextWeek();

                CollectionAssert.AreEqual(perWeek.Select(amount => amount * week).ToArray(),
                    DepartmentAmounts(game.PaidTechnologyInvestment));
                CollectionAssert.AreEqual(DepartmentAmounts(progress).Select((amount, i) => amount + perWeek[i] * week).ToArray(),
                    DepartmentAmounts(game.AccumulatedInvest));
                Assert.AreEqual(funds - perWeek.Sum() * week, game.Money);
                Assert.AreEqual(perWeek.Sum(), (long)game.outlay);
            }
        }

        [TestMethod]
        public void MidChargeFailureRetainsOnlyPaymentsAlreadyPostedToTheAccounts()
        {
            var game = GameWithAllDepartmentsAvailable();
            var progress = game.AccumulatedInvest;
            long funds = game.Money;
            game.SetSteamInvestment(InvestmentAmountEnum.MN2000);
            game.SetElectricInvestment(InvestmentAmountEnum.MN5000);
            game.SetDieselInvestment(InvestmentAmountEnum.OK1);
            var failure = new InvalidOperationException("電気部門の所持金通知で中断");
            game.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(GameInfo.Money) && game.Money == funds - 700) throw failure;
            };

            Assert.AreSame(failure, Assert.ThrowsException<InvalidOperationException>(() => game.NextWeek()));

            // 電気部門の所持金は変更済みだが、支出と開発進捗の計上には未到達。
            Assert.AreEqual(funds - 700, game.Money);
            Assert.AreEqual(200, game.outlay);
            CollectionAssert.AreEqual(new long[] { 200, 0, 0, 0, 0 }, DepartmentAmounts(game.PaidTechnologyInvestment));
            Assert.AreEqual(progress.steam + 200, game.AccumulatedInvest.steam);
            Assert.AreEqual(progress.electricMotor, game.AccumulatedInvest.electricMotor);
            Assert.AreEqual(progress.diesel, game.AccumulatedInvest.diesel);
            Assert.AreEqual(1, game.Week);
        }

        private static GameInfo GameWithAllDepartmentsAvailable()
        {
            var game = UnstartedGame();
            var mode = game.Modes.Single();
            mode.genkaiJoki = 100;
            mode.genkaiDenki = mode.genkaiKidosha = 200;
            mode.genkaiLinear = 300;
            mode.isDevelopedBlockingSignal = true;
            game.StartMode(mode);
            return game;
        }

        private static long[] DepartmentAmounts(InvestmentAmountAccumulated amount)
            => [amount.steam, amount.electricMotor, amount.diesel, amount.linearMotor, amount.newPlan];
    }
}
