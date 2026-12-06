using System.Globalization;
using whr_wpf.Model;
using whr_wpf.Util;

namespace whr_web.Game;

internal static class GameText
{
    public const string RepeatedThroughService = "同じ路線を複数回通る系統は個別にダイヤを設定できません。";
    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");

    public static string Date(GameInfo game) => $"{game.Year}年{game.Month}月・第{game.Week}週";

    public static string Yen(long units) => Yen((decimal)units);

    public static string Yen(decimal units)
    {
        var man = Math.Abs(units) * 10;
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

    public static string DifficultyName(DifficultyLevelEnum? difficulty) => difficulty switch
    {
        DifficultyLevelEnum.VeryEasy => "とてもやさしい",
        DifficultyLevelEnum.Easy => "やさしい",
        DifficultyLevelEnum.Normal => "標準",
        DifficultyLevelEnum.Hard => "むずかしい",
        DifficultyLevelEnum.VeryHard => "とてもむずかしい",
        _ => "なし"
    };

    public static string TrackCount(int count) => count switch { 1 => "単線", 2 => "複線", 4 => "複々線", _ => $"{count}線" };

    public static string PassingLoops(TaihisenEnum value) => value switch
    {
        TaihisenEnum.None => "なし",
        TaihisenEnum.Every100km => "100 kmごと",
        TaihisenEnum.Every50km => "50 kmごと",
        TaihisenEnum.Every20km => "20 kmごと",
        TaihisenEnum.Every10km => "10 kmごと",
        TaihisenEnum.Every5km => "5 kmごと",
        TaihisenEnum.Every2km => "2 kmごと",
        _ => "不明"
    };

    public static string TrackStandard(Line line) => line.Type == RailTypeEnum.LinearMotor ? "リニア軌道"
        : $"{(line.IsElectrified switch { true => "電化", false => "非電化", null => "電化状態未設定・" })}{(line.gauge == RailGaugeEnum.Regular ? "標準軌" : "狭軌")}";

    public static string LineGradeName(LineGrade grade) => grade switch
    {
        LineGrade.MostImportant => "最重要幹線", LineGrade.Main => "幹線", LineGrade.Local => "地方線", _ => "不明"
    };

    public static string LinePropertyName(LinePropertyType property) => property switch
    {
        LinePropertyType.JapaneseInterCity => "日本都市間線",
        LinePropertyType.Surburb => "郊外線",
        LinePropertyType.Outskirts => "近郊線",
        LinePropertyType.Plain => "平野線",
        LinePropertyType.Mountain => "山地線",
        LinePropertyType.Alpine => "山脈線",
        LinePropertyType.Sea => "海線",
        LinePropertyType.RussianPlain => "ロシア平野線",
        LinePropertyType.Underground => "地下線",
        _ => "不明"
    };

    public static string DiagramName(DiagramType diagram) => diagram switch
    {
        DiagramType.Regular => "普通ダイヤ",
        DiagramType.LimittedExpressPrior => "特急優先ダイヤ",
        DiagramType.OverCrowded => "過密ダイヤ",
        DiagramType.Parallel => "並行ダイヤ",
        _ => "設定なし"
    };

    /// <summary>
    /// 選択中のモードの目標と期限。評価速度の目標に未達の区間があれば、その数を添える。
    /// </summary>
    public static string Goals(GameInfo game)
    {
        var mode = game.SelectedMode;
        int deadline = game.MYear;
        var goals = new List<string>();
        if (mode.goalMoney is { } funds) goals.Add($"所持金{Yen(funds)}");
        if (mode.goalLineMake is { } construction) goals.Add($"{TargetName(construction)}の敷設");
        if (mode.goalLineManage is { } management) goals.Add($"{TargetName(management)}の黒字化");
        if (mode.goalLineBestSpeed.Item1 is { } routeSpeed)
        {
            int unmet = game.UnmetLineSpeedGoalLines().Count;
            goals.Add($"{TargetName(routeSpeed)}の評価速度 {mode.goalLineBestSpeed.Item2} km/h{(unmet > 0 ? $"（未達{unmet}区間）" : "")}");
        }
        goals.AddRange(mode.goalTechDevelop.Select(item => item.Value > 0
            ? $"{PowerName(item.Key)} {item.Value} km/h" : $"{PowerName(item.Key)}の開発"));
        var deadlineText = deadline > 0 ? $"{deadline}年末までに" : "";
        return goals.Count > 0 ? $"目標：{deadlineText}{string.Join("、", goals)}" : deadline > 0 ? $"期限：{deadline}年末" : "期限なし";
    }

    /// <summary>区間の評価速度。旅客列車がなければ「運行なし」。</summary>
    public static string EvaluationSpeed(Line line)
        => line.TotalNumberTrips(false) == 0 ? "運行なし" : $"{line.CalcHyokaSpeed()} km/h";

    /// <summary>
    /// 評価速度の内訳。旅客列車がなければ null。ダイヤ設定なしで0のときは理由を示す。
    /// </summary>
    public static string? EvaluationSpeedBreakdown(Line line)
    {
        if (line.TotalNumberTrips(false) == 0) return null;
        if (line.diagram == DiagramType.None) return "ダイヤ設定なしのため0";
        var components = line.EvaluationSpeedComponents();
        if (components.Count == 0) return null;
        var parts = components.Select(component => $"{component.ThroughName ?? "直接"} {component.Speed} km/h");
        return $"{string.Join("、", parts)}（本数で重み付けしない平均）";
    }

    /// <summary>評価速度の目標に対する区間の状態。</summary>
    public static string SpeedGoalStatus(LineSpeedGoalStatus status) => status.State switch
    {
        LineSpeedGoalState.Met => $"目標 {status.GoalSpeed} km/h 以上（条件を満たす）",
        LineSpeedGoalState.NotOperating => $"目標 {status.GoalSpeed} km/h：未営業",
        LineSpeedGoalState.NoService => $"目標 {status.GoalSpeed} km/h：運行なし",
        LineSpeedGoalState.TooSlow => $"目標 {status.GoalSpeed} km/h：あと {status.GoalSpeed - status.EvaluationSpeed} km/h",
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    /// <summary>
    /// 評価速度の目標の進み具合。目標がなければ null。未達の区間は登録順に最大3区間まで並べる。
    /// </summary>
    public static string? SpeedGoalProgress(GameInfo game)
    {
        if (game.SelectedMode.goalLineBestSpeed.Item1 is null) return null;
        var unmet = game.UnmetLineSpeedGoalLines();
        if (unmet.Count == 0) return "評価速度の目標：すべての対象区間が条件を満たしています（週の終わりに判定）";
        const int shown = 3;
        var names = unmet.Take(shown).Select(line => $"{line.Start.Name}〜{line.End.Name}");
        var rest = unmet.Count > shown ? $"、ほか{unmet.Count - shown}区間" : "";
        return $"評価速度の目標：未達{unmet.Count}区間（{string.Join("、", names)}{rest}）";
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

    public static string PowerName(PowerEnum power) => power switch
    {
        PowerEnum.Steam => "蒸気機関",
        PowerEnum.Electricity => "電気モーター",
        PowerEnum.Diesel => "ディーゼル機関",
        PowerEnum.LinearMotor => "リニアモーター",
        _ => $"未定義の動力（{(int)power}）"
    };

    public static string VehicleGauge(CarGaugeEnum gauge) => gauge switch
    {
        CarGaugeEnum.Narrow => "狭軌",
        CarGaugeEnum.Regular => "標準軌",
        CarGaugeEnum.FreeGauge => "可変軌間",
        _ => "不明な軌間"
    };

    public static string VehicleSeat(SeatEnum seat) => seat switch
    {
        SeatEnum.None => "座席なし",
        SeatEnum.RetructableLong => "収納式ロングシート",
        SeatEnum.Long => "ロングシート",
        SeatEnum.Dual => "デュアルシート",
        SeatEnum.Semi => "セミクロスシート",
        SeatEnum.Convertible => "転換クロスシート",
        SeatEnum.Rotatable => "回転クロスシート",
        SeatEnum.Rich => "豪華クロスシート",
        SeatEnum.DoubleDeckerRotatable => "二階建て回転クロス",
        SeatEnum.DoubleDeckerRich => "二階建て豪華クロス",
        _ => "不明な座席"
    };

    public static string VehicleTilt(CarTiltEnum tilt) => tilt switch
    {
        CarTiltEnum.None => "傾斜装置なし",
        CarTiltEnum.Pendulum => "振り子式",
        CarTiltEnum.SimpleMecha => "簡易機械式",
        CarTiltEnum.HighMecha => "高性能機械式",
        _ => "不明な傾斜装置"
    };

    public static string VehicleError(VehicleCreationCheck check) => check.Reason switch
    {
        VehicleCreationReason.MissingName => "車両名を入力してください。",
        VehicleCreationReason.NegativeSpeed => "最高速度は0以上で入力してください。",
        VehicleCreationReason.EngineUnavailable => $"{PowerName(check.Power)}は未開発です。",
        VehicleCreationReason.SpeedExceeded => $"{PowerName(check.Power)}の最高速度は{check.SpeedLimit} km/hまでです。",
        VehicleCreationReason.SteamExpired => $"{check.SteamEndYear}年以降は蒸気機関車を開発できません。",
        VehicleCreationReason.FreeGaugeUnavailable => "可変軌間の技術は未開発です。",
        VehicleCreationReason.SeatUnavailable => $"{VehicleSeat(check.Seat)}は未開発です。",
        VehicleCreationReason.TiltUnavailable => $"{VehicleTilt(check.Tilt)}は未開発です。",
        _ => "選んだ車両の仕様では開発できません。"
    };

    public static long CompositionPrice(IComposition composition) => composition is Composition custom
        ? custom.Vehicles.Sum(vehicle => (long)vehicle.Key.money * vehicle.Value)
        : composition.Price;

    public static string CompositionError(CompositionCreationCheck check) => check.Reason switch
    {
        CompositionCreationReason.MissingName => "編成名を入力してください。",
        CompositionCreationReason.NoVehicles => "編成に使う車両を1両以上指定してください。",
        CompositionCreationReason.NegativeQuantity => $"{check.CarName}の両数は0以上にしてください。",
        CompositionCreationReason.QuantityExceeded => $"{check.CarName}は1車種{check.QuantityLimit}両までです。",
        CompositionCreationReason.SpeedTooLow => $"編成の最高速度は{check.MinimumSpeed} km/h以上にしてください。",
        CompositionCreationReason.GaugeMismatch => "軌間の合わない車両は組み合わせられません。",
        CompositionCreationReason.TrackTypeMismatch => "鉄道車両とリニア車両は組み合わせられません。",
        CompositionCreationReason.PowerMismatch => "動力の異なる車両は組み合わせられません。",
        CompositionCreationReason.TiltMismatch => "傾斜装置の異なる車両は組み合わせられません。",
        CompositionCreationReason.UnregisteredVehicle => $"{check.CarName}は登録済みの車両ではありません。",
        _ => "選んだ車両の仕様で編成を作成できません。"
    };

    public static string DeletionError(CompositionDeletionStatus status) => status switch
    {
        CompositionDeletionStatus.InUse => "運行に使われている編成は削除できません。",
        CompositionDeletionStatus.QuoteChanged => "売却する余剰編成や価格が変わりました。もう一度確認してください。",
        CompositionDeletionStatus.InvalidSale => "余剰編成の売却数量または金額が有効範囲を超えています。",
        _ => "削除する編成の登録を確認できません。"
    };

    public static string TechnologyName(SpecialTechnology technology) => technology switch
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

    public static string ServicePlanFailure(Exception failure) => failure switch
    {
        MoneyShortException => "追加編成を購入する資金が不足しています。",
        ServiceSettingRejectedException { Failure: var detail } => detail.Reason switch
        {
            ServiceSettingRejectionReason.NoCompatibleComposition => $"{detail.TargetName}で運行できる編成がありません。",
            ServiceSettingRejectionReason.FrequencyExceeded => $"{detail.TargetName}で運行できる本数を超えています。",
            _ => $"{detail.TargetName}の運行を設定できません。"
        },
        CompositionNotAppliedException { Failure: var detail } => $"{detail.LineName}の設備と編成が適合しません。",
        OverflowException => "費用または編成数が計算できる範囲を超えています。",
        _ => "運行条件を確認し、見積もりをやり直してください。"
    };

    public static string ServiceSettingFailure(InvalidOperationException error) => error switch
    {
        MoneyShortException => "編成を購入する資金が不足しています。",
        CompositionNotAppliedException incompatible => incompatible.Failure.Reason switch
        {
            CompositionCompatibilityReason.RequiresLinearVehicle => "リニア軌道にはリニア車両が必要です。",
            CompositionCompatibilityReason.RequiresLinearTrack => "リニア車両にはリニア軌道が必要です。",
            CompositionCompatibilityReason.GaugeMismatch => "路線と編成の軌間が一致しません。",
            CompositionCompatibilityReason.RequiresElectrification => "この編成を運行するには路線の電化が必要です。",
            CompositionCompatibilityReason.SteamExpired => "この年には蒸気機関を運行できません。",
            _ => "この編成は路線で運行できません。"
        },
        ServiceSettingRejectedException rejected => rejected.Failure.Reason switch
        {
            ServiceSettingRejectionReason.FrequencyExceeded => "この区間で運行できる本数を超えています。",
            ServiceSettingRejectionReason.Unavailable => "この区間では運行を設定できません。",
            _ => "編成を確保できません。"
        },
        _ => "運行条件が変わりました。見積もりをやり直してください。"
    };
}
