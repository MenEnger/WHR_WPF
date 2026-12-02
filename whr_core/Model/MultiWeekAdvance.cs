using System;
using System.Collections.Generic;
using System.Linq;

namespace whr_wpf.Model
{
    public sealed record WeekAdvanceOptions(int? WeekLimit, long? TargetFunds, bool AtNewYear, bool AtTechnologyDevelopment);

    public enum WeekAdvanceStopReason
    {
        TargetFunds, WeekLimit, NewYear, TechnologyDevelopment, Cancelled, GameOver,
    }

    /// <summary>1回ずつ既存の週次処理を実行し、条件を満たした週の終わりで止める。</summary>
    public sealed class MultiWeekAdvance
    {
        public const int MaximumWeekLimit = 999;

        private readonly GameInfo game;
        private readonly WeekAdvanceOptions options;
        private readonly List<GameEvent> events = new();

        public MultiWeekAdvance(GameInfo game, WeekAdvanceOptions options)
        {
            ArgumentNullException.ThrowIfNull(game);
            ArgumentNullException.ThrowIfNull(options);
            if (options.WeekLimit is < 1 or > MaximumWeekLimit)
                throw new ArgumentOutOfRangeException(nameof(options), "週数は1〜999週で指定してください。");
            if (options.TargetFunds is < 0)
                throw new ArgumentOutOfRangeException(nameof(options), "資金目標は0以上を指定してください。");
            if (!options.WeekLimit.HasValue && !options.TargetFunds.HasValue && !options.AtNewYear && !options.AtTechnologyDevelopment)
                throw new ArgumentException("停止条件を1つ以上指定してください。", nameof(options));

            this.game = game;
            this.options = options;
            Events = events.AsReadOnly();
            if (HasReachedTargetFunds()) StopReason = WeekAdvanceStopReason.TargetFunds;
        }

        public WeekAdvanceStopReason? StopReason { get; private set; }
        public int CompletedWeeks { get; private set; }
        public IReadOnlyList<GameEvent> Events { get; }
        public GameOverFailure Failure { get; private set; }

        public void Cancel() => StopReason ??= WeekAdvanceStopReason.Cancelled;

        public void AdvanceOneWeek()
        {
            if (StopReason.HasValue) return;

            List<GameEvent> weekEvents;
            try
            {
                weekEvents = game.NextWeek();
            }
            catch (GameOverException exception)
            {
                // 失敗した週の部分状態は NextWeek の契約に従う。完了週と返却済み通知だけを数える。
                Failure = exception.Failure;
                StopReason = WeekAdvanceStopReason.GameOver;
                return;
            }

            CompletedWeeks++;
            events.AddRange(weekEvents);

            if (HasReachedTargetFunds()) StopReason = WeekAdvanceStopReason.TargetFunds;
            else if (CompletedWeeks == options.WeekLimit) StopReason = WeekAdvanceStopReason.WeekLimit;
            else if (options.AtNewYear && game.Month == 1 && game.Week == 1) StopReason = WeekAdvanceStopReason.NewYear;
            else if (options.AtTechnologyDevelopment && weekEvents.Any(IsTechnologyDevelopment))
                StopReason = WeekAdvanceStopReason.TechnologyDevelopment;
        }

        private bool HasReachedTargetFunds() => options.TargetFunds.HasValue && game.Money >= options.TargetFunds.Value;

        private static bool IsTechnologyDevelopment(GameEvent gameEvent) =>
            gameEvent is EngineDevelopedEvent or SpecialTechnologyDevelopedEvent;
    }
}
