namespace whr_wpf.Model
{
    /// <summary>練習の各段階が、ゲーム内で達成済みかを確認する。</summary>
    public sealed class PracticeProgress(GameInfo game, Line route, IComposition train)
    {
        // 購入段階は保有総数で判定する。他の区間・系統の投入数を増減しても、購入せずには進まない（#187）。
        private readonly long initialUnits = game.GetCompositionOwnedUnits(train);
        private (int Year, int Month, int Week) assignmentDate;

        public Line Route => route;
        public IComposition Train => train;
        public int Step { get; private set; }
        public bool IsComplete => Step == 4;

        private bool IsRouteBuilt => route.IsExist && route.Type == RailTypeEnum.Iron
            && route.gauge == RailGaugeEnum.Narrow && route.IsElectrified == false && route.LaneNum == 1;

        private bool IsAssigned => IsRouteBuilt && ReferenceEquals(route.useComposition, train) && route.runningPerDay == 1;

        public bool ConfirmStep()
        {
            bool ready = Step switch
            {
                0 => IsRouteBuilt,
                1 => game.GetCompositionOwnedUnits(train) > initialUnits,
                2 => IsAssigned,
                3 => IsAssigned && (game.Year, game.Month, game.Week) != assignmentDate && route.passengersLastWeek > 0,
                _ => false,
            };
            if (!ready) return false;
            if (Step == 2) assignmentDate = (game.Year, game.Month, game.Week);
            Step++;
            return true;
        }
    }
}
