using whr_wpf.Util;

namespace whr_wpf.Model.Tests
{
    internal static class ScenarioOperationRunner
    {
        // 週番号は開始から1始まり。同じ週の操作を入力順に適用してから週を送る。
        internal static (GameInfo Game, IReadOnlyList<IReadOnlyList<GameEvent>> WeeklyEvents) Run(
            string scenarioPath, int modeIndex, DifficultyLevelEnum difficulty, Random random, int weeks,
            IReadOnlyList<(int Week, Action<GameInfo> Apply)> operations)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(weeks);
            var operationsByWeek = operations.ToLookup(operation => operation.Week, operation => operation.Apply);
            if (operationsByWeek.Any(group => group.Key < 1 || group.Key > weeks))
            {
                throw new ArgumentOutOfRangeException(nameof(operations), "操作の週番号は実行する期間内で指定してください。");
            }

            var game = ScenerioLoadUtil.LoadFile(scenarioPath, null!, random);
            game.Difficulty = difficulty;
            game.StartMode(game.Modes[modeIndex]);
            var events = new List<IReadOnlyList<GameEvent>>();
            for (int i = 0; i < weeks; i++)
            {
                foreach (var operation in operationsByWeek[i + 1]) { operation(game); }
                events.Add(game.NextWeek());
            }
            return (game, events);
        }
    }
}
