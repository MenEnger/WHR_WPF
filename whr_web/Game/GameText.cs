using System.Globalization;
using whr_wpf.Model;

namespace whr_web.Game;

internal static class GameText
{
    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");

    public static string Date(GameInfo game) => $"{game.Year}年{game.Month}月・第{game.Week}週";

    public static string Yen(long units)
    {
        var man = Math.Abs((decimal)units) * 10;
        var oku = Math.Truncate(man / 10_000);
        var remainder = man % 10_000;
        var sign = units < 0 ? "−" : "";
        return oku switch
        {
            0 when remainder == 0 => "0円",
            0 => $"{sign}{remainder.ToString("N0", Japanese)}万円",
            _ when remainder == 0 => $"{sign}{oku.ToString("N0", Japanese)}億円",
            _ => $"{sign}{oku.ToString("N0", Japanese)}億{remainder.ToString("N0", Japanese)}万円"
        };
    }

    public static string Route(Line line) => $"{line.Name} {line.Start.Name}〜{line.End.Name}";

    public static string NetworkStatus(Line line) => line.IsExist ? "敷設済み" : line.IsSuspended ? "休止中" : "未敷設";

    public static string EndMessage(GameOverFailure failure, bool freeMode) => freeMode
        ? $"フリーモードの最終年（{failure.DeadlineYear}年）が終了しました。"
        : $"{failure.DeadlineYear}年末までに目標を達成できなかったため、ゲームを終了しました。";

    public static string? Event(GameEvent gameEvent) => gameEvent switch
    {
        GoalsAchievedEvent => "目標達成。フリーモードで経営を続けられます。",
        SteamAvailabilityEndedEvent item => $"{item.Year}年に蒸気機関の利用制限が始まりました。",
        WarStartedEvent item => $"{item.StartYear}年に戦時体制へ移行しました。",
        WarEndedEvent => "戦時体制が終了しました。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.Available } => "新しい動力技術が利用可能になりました。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.SpeedImproved } item => $"動力技術が進み、速度上限が {item.CurrentLevel} km/h になりました。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.CostReduced } => "動力技術が進み、車両の開発費が下がりました。",
        SpecialTechnologyDevelopedEvent => "新企画の技術開発が完了しました。",
        _ => null
    };
}
