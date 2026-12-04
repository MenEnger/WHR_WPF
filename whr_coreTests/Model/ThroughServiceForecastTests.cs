using System.Collections.Immutable;
using static whr_wpf.Model.Tests.CurrentBehaviorFixture;

namespace whr_wpf.Model.Tests;

[TestClass]
public sealed class ThroughServiceForecastTests
{
    [TestMethod]
    public void PredictionReadsOtherServicesAndNeverChangesTheSelectedThroughService()
    {
        var game = Game();
        var line = Line(game);
        var active = Stock(game, 8);
        var candidate = Stock(game, 6);
        var target = Through(game, line, line);
        var other = Through(game, line);
        line.passengersLastWeek = 2_100;
        line.SettingComposition(active, 4, DiagramType.Parallel, game);
        other.SettingComposition(active, 2, game);
        target.useComposition = active;
        target.useCompositionNum = 1;
        target.runningPerDay = 1;
        var before = (game.Money, line.Josharitsu, active.HeldUnits, candidate.HeldUnits, target.runningPerDay, target.useCompositionNum);
        var first = target.PredicateJosharitsu(candidate, 3);
        Assert.AreEqual(1, first.Count);
        Assert.AreEqual(first[line], target.PredicateJosharitsu(candidate, 3)[line]);
        Assert.AreEqual(before, (game.Money, line.Josharitsu, active.HeldUnits, candidate.HeldUnits, target.runningPerDay, target.useCompositionNum));
        Assert.AreSame(active, target.useComposition);
        Assert.IsFalse(target.JudgeDiagramForRunningPerDay(3, game).isAcceptableFreq);

        target.useComposition = candidate;
        target.runningPerDay = 3;
        Assert.AreEqual(line.Josharitsu, first[line]);
    }

    [TestMethod]
    public void RequiredUnitsRoundTheExactCandidateDurationAndDetectOverflow()
    {
        var game = Game();
        var line = Line(game);
        line.bestSpeed = 80;
        var train = Stock(game);
        train.BestSpeed = 80;
        var through = Through(game, line);
        var candidates = ImmutableDictionary<Line, DiagramType>.Empty.Add(line, DiagramType.Regular);
        line.Distance = 539;
        Assert.AreEqual(1, through.CalcUseCompositionNum(train, 1, candidates));
        line.Distance = 540;
        Assert.AreEqual(1, through.CalcUseCompositionNum(train, 1, candidates));
        Assert.AreEqual(int.MaxValue, through.CalcUseCompositionNum(train, int.MaxValue, candidates));
        line.Distance = 541;
        Assert.AreEqual(2, through.CalcUseCompositionNum(train, 1, candidates));
        Assert.ThrowsException<OverflowException>(() => through.CalcUseCompositionNum(train, int.MaxValue, candidates));
        Assert.AreEqual(0, through.CalcUseCompositionNum(train, 0, candidates));
        Assert.AreEqual(0, through.CalcUseCompositionNum(null, 1, candidates));
    }
}
