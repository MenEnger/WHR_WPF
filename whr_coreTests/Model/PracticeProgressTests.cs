namespace whr_wpf.Model.Tests;

[TestClass]
public sealed class PracticeProgressTests
{
    [TestMethod]
    public void ProgressRequiresTheTargetTrainAndAWeekWithPassengersAfterItsAssignmentWasConfirmed()
    {
        var game = new GameInfo { Year = 1880, Month = 1, Week = 1 };
        var target = new Line { Name = "対象線", LaneNum = 1, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = true };
        var other = new Line { IsExist = true, LaneNum = 1, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = false };
        var train = new DefautltComposition { Name = "同名編成" };
        var otherTrain = new DefautltComposition { Name = "同名編成" };
        train.Release(1);
        var progress = new PracticeProgress(game, target, train);
        game.lines.AddRange([target, other]);

        Assert.IsFalse(progress.ConfirmStep());
        target.IsExist = true;
        Assert.IsFalse(progress.ConfirmStep());
        target.IsElectrified = false;
        Assert.IsTrue(progress.ConfirmStep());
        otherTrain.Release(2);
        Assert.IsFalse(progress.ConfirmStep());

        train.Release(1);
        train.Use(1);
        target.useComposition = train;
        target.useCompositionNum = 1;
        target.runningPerDay = 1;
        Assert.IsTrue(progress.ConfirmStep());

        game.Week = 2;
        target.passengersLastWeek = 10;
        target.useComposition = otherTrain;
        Assert.IsFalse(progress.ConfirmStep());
        target.useComposition = train;
        Assert.IsTrue(progress.ConfirmStep());
        Assert.IsFalse(progress.ConfirmStep());

        game.Week = 3;
        target.passengersLastWeek = 0;
        Assert.IsFalse(progress.ConfirmStep());
        target.runningPerDay = 0;
        target.passengersLastWeek = 10;
        Assert.IsFalse(progress.ConfirmStep());
        target.runningPerDay = 1;
        Assert.IsTrue(progress.ConfirmStep());
        Assert.IsTrue(progress.IsComplete);
        Assert.IsFalse(progress.ConfirmStep());
    }

    [TestMethod]
    public void PurchaseStepCountsUnitsUsedByOtherLinesAndDiagrams()
    {
        // 明治モードの練習は、開業済みの東京～横浜が同じ編成で運行している状態から始まる（#187）。
        var game = new GameInfo { Year = 1872, Month = 1, Week = 1 };
        var target = new Line { Name = "対象線", IsExist = true, LaneNum = 1, Type = RailTypeEnum.Iron, gauge = RailGaugeEnum.Narrow, IsElectrified = false };
        var other = new Line { Name = "開業済みの線", IsExist = true };
        var train = new DefautltComposition { Name = "練習編成" };
        var diagram = new KeitoDiagram();
        train.Release(5);
        train.Use(3);
        other.useComposition = train;
        other.useCompositionNum = 2;
        diagram.useComposition = train;
        diagram.useCompositionNum = 1;
        game.lines.AddRange([target, other]);
        game.diagrams.Add(diagram);
        var progress = new PracticeProgress(game, target, train);
        Assert.IsTrue(progress.ConfirmStep());

        // 別の区間の本数を減らす・運休する、系統の投入を外すだけでは、購入したことにならない。
        other.useCompositionNum = 1;
        train.Release(1);
        Assert.IsFalse(progress.ConfirmStep());
        other.useComposition = null;
        other.useCompositionNum = 0;
        train.Release(1);
        Assert.IsFalse(progress.ConfirmStep());
        diagram.useComposition = null;
        diagram.useCompositionNum = 0;
        train.Release(1);
        Assert.IsFalse(progress.ConfirmStep());

        // 別の区間へ投入し直しても進まず、購入すると進む。
        train.Use(2);
        other.useComposition = train;
        other.useCompositionNum = 2;
        Assert.IsFalse(progress.ConfirmStep());
        train.Release(1);
        Assert.IsTrue(progress.ConfirmStep());
        Assert.AreEqual(2, progress.Step);
    }
}
