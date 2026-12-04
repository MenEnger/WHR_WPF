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
}
