using whr_wpf.Model;

namespace whr_web.Game;

public sealed class WeeklyHistory
{
    public const int Limit = 48;
    private readonly Queue<Week> weeks = new();

    public sealed record Observation(string Date, decimal? Balance, long? Passengers, int? Economy = null);
    private sealed record Week(Observation Total, Dictionary<Line, Observation> Lines);

    public Observation[] ForNetwork() => weeks.Select(week => week.Total).ToArray();

    public Observation[] ForLine(Line line) => weeks.Select(week =>
        week.Lines.TryGetValue(line, out var observation) ? observation : new Observation(week.Total.Date, null, null)).ToArray();

    internal void Record(GameInfo game, string date, int economy)
    {
        var routes = game.lines.Where(line => line.IsExist).ToDictionary(line => line, line =>
            new Observation(date, (decimal)line.incomeLastWeek - line.outlayLastWeek, line.passengersLastWeek * 100L));
        var total = new Observation(date, (decimal)game.income - game.outlay,
            routes.Values.Sum(observation => observation.Passengers.GetValueOrDefault()), economy);
        weeks.Enqueue(new Week(total, routes));
        if (weeks.Count > Limit) weeks.Dequeue();
    }

    internal void Clear() => weeks.Clear();
}
