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

    public static string Event(GameEvent gameEvent) => gameEvent switch
    {
        GoalsAchievedEvent => "目標達成。フリーモードで経営を続けられます。",
        SteamAvailabilityEndedEvent item => $"{item.Year}年から蒸気機関車を新たに運行設定できなくなりました。設定済みの運行は継続できます。",
        WarStartedEvent item => $"{item.StartYear}年から戦時体制に入り、貨物取扱指数が{item.FreightIndex}になりました。貨物輸送を削減できません。",
        WarEndedEvent item => $"{item.EndYear}年に戦時体制が終了しました。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.Available } item => $"{PowerName(item.Power)}が完成しました。対応する車両を作成できます。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.SpeedImproved } item => $"{PowerName(item.Power)}の開発可能速度が {item.CurrentLevel} km/h になりました。",
        EngineDevelopedEvent { Kind: EngineDevelopmentKind.CostReduced } item => $"{PowerName(item.Power)}の車両作成費用が下がりました。",
        SpecialTechnologyDevelopedEvent item => $"{TechnologyName(item.Technology)}が完成しました。",
        _ => "ゲームの状態に変化がありました。"
    };

    public static string StopMessage(WeekAdvanceStopReason reason) => reason switch
    {
        WeekAdvanceStopReason.TargetFunds => "目標資金に達しました。",
        WeekAdvanceStopReason.WeekLimit => "指定週数に達しました。",
        WeekAdvanceStopReason.NewYear => "年を越しました。",
        WeekAdvanceStopReason.TechnologyDevelopment => "技術開発・改良が完了しました。",
        WeekAdvanceStopReason.Cancelled => "週送りを中断しました。",
        WeekAdvanceStopReason.GameOver => "ゲームの終了条件に達しました。",
        _ => throw new ArgumentOutOfRangeException(nameof(reason))
    };

    private static string PowerName(PowerEnum power) => power switch
    {
        PowerEnum.Steam => "蒸気機関",
        PowerEnum.Electricity => "電気モーター",
        PowerEnum.Diesel => "ディーゼル機関",
        PowerEnum.LinearMotor => "リニアモーター",
        _ => throw new ArgumentOutOfRangeException(nameof(power))
    };

    private static string TechnologyName(SpecialTechnology technology) => technology switch
    {
        SpecialTechnology.BlockingSignal => "閉塞信号",
        SpecialTechnology.ConvertibleCross => "転換クロスシート",
        SpecialTechnology.AutoGate => "自動改札機",
        SpecialTechnology.CarTiltPendulum => "振り子式車体傾斜装置",
        SpecialTechnology.RichCross => "豪華クロスシート",
        SpecialTechnology.RetructableLong => "収納式ロングシート",
        SpecialTechnology.DualSeat => "デュアルシート",
        SpecialTechnology.MachineTilt => "機械式車体傾斜装置",
        SpecialTechnology.FreeGauge => "フリーゲージトレイン",
        SpecialTechnology.DynamicSignal => "移動閉塞信号",
        _ => throw new ArgumentOutOfRangeException(nameof(technology))
    };
}
