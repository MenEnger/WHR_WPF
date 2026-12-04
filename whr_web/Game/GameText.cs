using System.Globalization;
using whr_wpf.Model;
using whr_wpf.Util;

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

    public static string Goals(Mode mode, int deadline)
    {
        var goals = new List<string>();
        if (mode.goalMoney is { } funds) goals.Add($"所持金{Yen(funds)}");
        if (mode.goalLineMake is { } construction) goals.Add($"{TargetName(construction)}の敷設");
        if (mode.goalLineManage is { } management) goals.Add($"{TargetName(management)}の黒字化");
        if (mode.goalLineBestSpeed.Item1 is { } routeSpeed)
            goals.Add($"{TargetName(routeSpeed)}の評価速度 {mode.goalLineBestSpeed.Item2} km/h");
        goals.AddRange(mode.goalTechDevelop.Select(item => item.Value > 0
            ? $"{PowerName(item.Key)} {item.Value} km/h" : $"{PowerName(item.Key)}の開発"));
        var deadlineText = deadline > 0 ? $"{deadline}年末までに" : "";
        return goals.Count > 0 ? $"目標：{deadlineText}{string.Join("、", goals)}" : deadline > 0 ? $"期限：{deadline}年末" : "期限なし";
    }

    public static string ReadError(ScenarioReadException error)
    {
        var detail = error.Error switch
        {
            ScenarioReadError.FileNotFound => "ファイルが見つかりません。",
            ScenarioReadError.MissingValue or ScenarioReadError.MissingField => "必要な値がありません。",
            ScenarioReadError.InvalidNumber or ScenarioReadError.NumberOutOfRange => "数値が無効です。",
            ScenarioReadError.InvalidReference => "参照先が無効です。",
            _ => "ファイルの内容を読み取れません。"
        };
        var line = error.LineNumber is { } number ? $" {number}行目" : "";
        var property = error.PropertyName is { } name ? $"（{name}）" : "";
        return $"{Path.GetFileName(error.FilePath)}{line}{property}：{detail}";
    }

    private static string TargetName(LineGoalTargetEnum target) => target switch
    {
        LineGoalTargetEnum.MostImportant => "最重要幹線",
        LineGoalTargetEnum.MostImportantAndMain => "最重要幹線と幹線",
        LineGoalTargetEnum.All => "全路線",
        _ => "対象路線"
    };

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
