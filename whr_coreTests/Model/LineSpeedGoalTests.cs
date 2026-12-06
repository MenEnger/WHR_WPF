using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests;

// 評価速度の内訳と、区間ごとの速度目標の状態（#184）。
[TestClass]
public sealed class LineSpeedGoalTests
{
    [TestMethod]
    public void ComponentsListDirectThenThroughServicesAndMatchEvaluationSpeed()
    {
        var game = Game();
        var line = Line(game);
        Direct(line, Stock(game));
        CollectionAssert.AreEqual(new[] { new EvaluationSpeedComponent(null, 54) }, line.EvaluationSpeedComponents().ToArray());
        Assert.AreEqual(54, line.CalcHyokaSpeed());

        var slow = Stock(game);
        slow.BestSpeed = 50;
        var through = Through(game, line);
        through.useComposition = slow;
        through.useCompositionNum = 1;
        var idle = Through(game, line);
        idle.Name = "未投入";
        idle.useComposition = slow;

        CollectionAssert.AreEqual(
            new[] { new EvaluationSpeedComponent(null, 54), new EvaluationSpeedComponent("試験系統", 45) },
            line.EvaluationSpeedComponents().ToArray());
        Assert.AreEqual(49, line.CalcHyokaSpeed(), "本数で重み付けせず、端数は切り捨てる");
    }

    [TestMethod]
    public void ComponentsAreEmptyWhenNotOperatingOrWithoutDiagram()
    {
        var game = Game();
        var line = Line(game);
        Direct(line, Stock(game));
        line.diagram = DiagramType.None;
        Assert.AreEqual(0, line.EvaluationSpeedComponents().Count);
        Assert.AreEqual(0, line.CalcHyokaSpeed());

        line.diagram = DiagramType.LimittedExpressPrior;
        line.IsExist = false;
        Assert.AreEqual(0, line.EvaluationSpeedComponents().Count);
        Assert.AreEqual(0, line.CalcHyokaSpeed());

        var empty = Line(game);
        Assert.AreEqual(0, empty.EvaluationSpeedComponents().Count);
    }

    [TestMethod]
    public void StatusIsNullWithoutGoalOrForLinesOutsideTheTarget()
    {
        var game = Game();
        var line = Line(game);
        Assert.IsNull(game.EvaluateLineSpeedGoal(line));
        Assert.AreEqual(0, game.UnmetLineSpeedGoalLines().Count);

        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
        Assert.IsNull(game.EvaluateLineSpeedGoal(line), "幹線は最重要幹線の目標の対象外");
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportantAndMain, 54);
        Assert.IsNotNull(game.EvaluateLineSpeedGoal(line));
        line.grade = LineGrade.Local;
        Assert.IsNull(game.EvaluateLineSpeedGoal(line));
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.All, 54);
        Assert.IsNotNull(game.EvaluateLineSpeedGoal(line));
    }

    [TestMethod]
    public void StatusExplainsWhyTheGoalIsNotMet()
    {
        var game = Game();
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
        var line = Line(game, exists: false);
        line.grade = LineGrade.MostImportant;
        Assert.AreEqual(new LineSpeedGoalStatus(54, 0, LineSpeedGoalState.NotOperating), game.EvaluateLineSpeedGoal(line));

        line.IsExist = true;
        Assert.AreEqual(new LineSpeedGoalStatus(54, 0, LineSpeedGoalState.NoService), game.EvaluateLineSpeedGoal(line));

        var stock = Stock(game);
        Direct(line, stock);
        line.diagram = DiagramType.None;
        Assert.AreEqual(new LineSpeedGoalStatus(54, 0, LineSpeedGoalState.TooSlow), game.EvaluateLineSpeedGoal(line), "本数があっても速度0なら遅い扱い");

        line.diagram = DiagramType.LimittedExpressPrior;
        Assert.AreEqual(new LineSpeedGoalStatus(54, 54, LineSpeedGoalState.Met), game.EvaluateLineSpeedGoal(line), "目標ちょうどで満たす");
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 55);
        Assert.AreEqual(new LineSpeedGoalStatus(55, 54, LineSpeedGoalState.TooSlow), game.EvaluateLineSpeedGoal(line));
    }

    [TestMethod]
    public void SuspendedLineIsNotOperating()
    {
        var game = Game();
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
        var line = Line(game);
        line.grade = LineGrade.MostImportant;
        line.LaneNum = 1;
        Direct(line, Stock(game));
        Assert.AreEqual(LineSpeedGoalState.Met, game.EvaluateLineSpeedGoal(line)!.State);

        line.ReduceOrRemoveLane(game);
        Assert.IsTrue(line.IsSuspended);
        Assert.AreEqual(new LineSpeedGoalStatus(54, 0, LineSpeedGoalState.NotOperating), game.EvaluateLineSpeedGoal(line));
        CollectionAssert.AreEqual(new[] { line }, game.UnmetLineSpeedGoalLines().ToArray());
    }

    [TestMethod]
    public void UnmetLinesFollowRegistrationOrderAndClearWithTheGoals()
    {
        var game = Game();
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.All, 54);
        var first = Line(game, exists: false);
        var met = Line(game);
        Direct(met, Stock(game));
        var last = Line(game);
        CollectionAssert.AreEqual(new[] { first, last }, game.UnmetLineSpeedGoalLines().ToArray());

        game.SelectedMode.ClearGoals();
        Assert.AreEqual(0, game.UnmetLineSpeedGoalLines().Count);
        Assert.IsNull(game.EvaluateLineSpeedGoal(first));
    }

    [TestMethod]
    public void WeeklyAchievementUsesTheSameCondition()
    {
        var game = Game();
        var line = Line(game);
        line.grade = LineGrade.MostImportant;
        Direct(line, Stock(game));
        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 55);
        Assert.AreEqual(1, game.UnmetLineSpeedGoalLines().Count);
        Assert.IsFalse(game.NextWeek().Any(message => message is GoalsAchievedEvent));

        game.SelectedMode.goalLineBestSpeed = (LineGoalTargetEnum.MostImportant, 54);
        Assert.AreEqual(0, game.UnmetLineSpeedGoalLines().Count);
        Assert.IsTrue(game.NextWeek().Any(message => message is GoalsAchievedEvent));
    }

    private static void Direct(Line line, IComposition stock)
    {
        line.useComposition = stock;
        line.useCompositionNum = 1;
        line.runningPerDay = 1;
    }
}
