using whr_wpf.Model;

namespace whr_web.Game;

public sealed record ServiceRelease(object Target, string Title, IComposition? Composition, int Units, int Trips)
{
    public static ServiceRelease[] For(Line route)
    {
        var affected = new List<ServiceRelease>();
        if (route.useComposition is not null || route.runningPerDay > 0)
            affected.Add(new(route, $"直接・{route.Name}", route.useComposition, route.useCompositionNum, route.runningPerDay));
        foreach (var through in route.belongingKeitoDiagrams)
        {
            if (through.useComposition is not null || through.runningPerDay > 0)
                affected.Add(new(through, $"系統・{through.Name}（{through.start.Name}〜{through.end.Name}）",
                    through.useComposition, through.useCompositionNum, through.runningPerDay));
        }
        return affected.ToArray();
    }
}
