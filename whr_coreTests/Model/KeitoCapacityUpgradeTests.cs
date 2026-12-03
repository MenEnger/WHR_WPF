using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests
{
    [TestClass]
    public class KeitoCapacityUpgradeTests
    {
        [TestMethod]
        public void SelectsTheMinimumEquipmentLimitAndAccountsForOtherServicesOnly()
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var doubleTrack = Line(game);
            doubleTrack.taihisen = TaihisenEnum.None;
            var singleTrack = Line(game);
            singleTrack.LaneNum = 1;
            singleTrack.taihisen = TaihisenEnum.Every5km;
            var train = Stock(game, 100);
            doubleTrack.SettingComposition(train, 15, DiagramType.LimittedExpressPrior, game);
            var other = Through(game, doubleTrack);
            other.SettingComposition(train, 20, game);
            var target = Through(game, doubleTrack, singleTrack);
            target.SettingComposition(train, 17, game);
            singleTrack.kamotsuNumLastWeek = 900;
            var prior = (target.runningPerDay, target.useCompositionNum, other.runningPerDay, other.useCompositionNum,
                doubleTrack.runningPerDay, doubleTrack.useCompositionNum, train.HeldUnits);
            long money = game.Money;
            long balance = singleTrack.totalBalance;

            // 原作の既定ダイヤ同士では複線が最小だが、実際に設定可能な最大本数では単線が制約になる。
            Assert.IsTrue(doubleTrack.CalcGenkaiHonsuu(DiagramType.LimittedExpressPrior, 0) - 35
                < singleTrack.CalcGenkaiHonsuu(DiagramType.LimittedExpressPrior, 0));
            Assert.IsNull(singleTrack.PreviewCapacityUpgrade(game));
            var quote = target.PreviewCapacityUpgrade(game);
            Assert.AreSame(singleTrack, quote.Line);
            Assert.AreEqual((110, 275), (quote.Before, quote.After));
            target.IncreaseCapacity(game, quote);

            Assert.AreEqual((2, quote.After), (singleTrack.LaneNum, target.GetEquipmentServiceLimit(game)));
            Assert.AreEqual((money - quote.Work.Cost, balance - quote.Work.Cost), (game.Money, singleTrack.totalBalance));
            Assert.AreEqual(prior, (target.runningPerDay, target.useCompositionNum, other.runningPerDay, other.useCompositionNum,
                doubleTrack.runningPerDay, doubleTrack.useCompositionNum, train.HeldUnits));
            Assert.AreSame(train, target.useComposition);
            Assert.AreSame(train, other.useComposition);
            Assert.IsTrue(target.JudgeDiagramForRunningPerDay(quote.After, game).isAcceptableFreq);
            Assert.IsFalse(target.JudgeDiagramForRunningPerDay(quote.After + 1, game).isAcceptableFreq);
        }

        [TestMethod]
        public void TiedBottlenecksUseRouteOrderAndObsoleteQuotesAreRejected()
        {
            var game = Game();
            game.genkaikyoyo = 0;
            var first = Line(game);
            var second = Line(game);
            first.LaneNum = second.LaneNum = 1;
            first.taihisen = second.taihisen = TaihisenEnum.None;
            var target = Through(game, first, second);
            var quote = target.PreviewCapacityUpgrade(game);
            Assert.AreSame(first, quote.Line);
            Assert.AreEqual((10, 10), (quote.Before, quote.After));

            second.LaneNum = 2;
            long money = game.Money;
            var stale = Assert.ThrowsException<LineEquipmentRejectedException>(() => target.IncreaseCapacity(game, quote));
            Assert.AreEqual(LineEquipmentRejectionReason.CapacityUpgradeUnavailable, stale.Failure.Reason);
            Assert.AreEqual((money, TaihisenEnum.None), (game.Money, first.taihisen));

            second.LaneNum = 1;
            target.IncreaseCapacity(game, quote);
            Assert.AreEqual((TaihisenEnum.Every5km, TaihisenEnum.None), (first.taihisen, second.taihisen));
            Assert.AreSame(second, target.PreviewCapacityUpgrade(game).Line);
        }

        [TestMethod]
        public void EmptyAndUnbuiltRoutesAreUnavailableAndShortagePreservesEquipment()
        {
            var game = Game();
            var line = Line(game);
            var target = Through(game, line);
            var empty = new KeitoDiagram { route = [] };
            Assert.AreEqual(0, empty.GetEquipmentServiceLimit(game));
            Assert.IsNull(empty.PreviewCapacityUpgrade(game));
            line.IsExist = false;
            Assert.AreEqual(0, target.GetEquipmentServiceLimit(game));
            Assert.IsNull(target.PreviewCapacityUpgrade(game));

            line.IsExist = true;
            game.Money = 0;
            Assert.ThrowsException<MoneyShortException>(() => target.IncreaseCapacity(game, target.PreviewCapacityUpgrade(game)));
            Assert.AreEqual((2, TaihisenEnum.Every20km, 0L, 0L), (line.LaneNum, line.taihisen, game.Money, line.totalBalance));
        }
    }
}
