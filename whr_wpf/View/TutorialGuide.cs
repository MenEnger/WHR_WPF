using System.IO;
using System.Linq;
using whr_wpf.Model;
using RailwayLine = whr_wpf.Model.Line;

namespace whr_wpf.View
{
    internal sealed class TutorialGuide
    {
        private readonly GameInfo game;
        private readonly RailwayLine line;
        private readonly IComposition train;
        private readonly long initialUnits;
        private (int Year, int Month, int Week) assignmentDate;

        internal int Step { get; private set; }
        internal bool IsComplete => Step == 4;

        private TutorialGuide(GameInfo game, RailwayLine line, IComposition train)
        {
            this.game = game;
            this.line = line;
            this.train = train;
            initialUnits = train.HeldUnits;
        }

        internal static TutorialGuide Start(GameInfo game)
        {
            var modes = game.Modes.Where(mode => mode.Year == 1880 && mode.MYear > mode.Year
                && mode.goalLineMake == null && mode.goalTechDevelop.Count == 0
                && mode.goalLineBestSpeed.Item1 == null && mode.goalLineManage == null && mode.goalMoney == null)
                .Take(2).ToArray();
            var routes = game.lines.Where(route =>
                (route.Start.Name == "京都" && route.End.Name == "大阪")
                || (route.Start.Name == "大阪" && route.End.Name == "京都")).Take(2).ToArray();
            if (modes.Length != 1 || routes.Length != 1) return InvalidScenario();

            game.Difficulty = DifficultyLevelEnum.VeryEasy;
            game.StartMode(modes[0]);
            var line = routes[0];
            var trains = game.compositions.Where(candidate => candidate.Power == PowerEnum.Steam
                && candidate.Gauge == CarGaugeEnum.Narrow && candidate.PassengerCapacity > 0
                && candidate.HeldUnits > 0).Take(2).ToArray();
            if (line.IsExist || line.IsSuspended || trains.Length != 1
                || !line.CanConstruct(120, RailTypeEnum.Iron, false, RailGaugeEnum.Narrow, 1)
                || game.Money < line.CalcConstructCost(120, 1, RailTypeEnum.Iron, RailGaugeEnum.Narrow,
                    false, TaihisenEnum.Every20km, game) + trains[0].Price)
            {
                return InvalidScenario();
            }

            return new TutorialGuide(game, line, trains[0]);
        }

        private static TutorialGuide InvalidScenario()
            => throw new InvalidDataException("標準シナリオに、練習に必要な開始設定、京都〜大阪間の路線、または蒸気機関車の編成がありません。");

        internal string Instructions => Step switch
        {
            0 => "「路線コマンド」で京都〜大阪を選び、単線・非電化狭軌で敷設します。最高速度は初期値のままで進められます。敷設すると地図に路線が表示されます。",
            1 => $"「車両」→「編成情報/売買」で「{train.Name}」を1編成買います。使える編成が増え、資金が減ります。",
            2 => $"地図の京都〜大阪を開き、「路線ダイヤ設定」で「{train.Name}」を選んで運行本数を1に設定します。配備後、週を送る前に下のボタンを押してください。",
            3 => "「次週」を押し、日付が進んだことと、京都〜大阪の路線情報に乗客が表示されることを確かめます。",
            _ => "敷設から運行開始、週次の結果確認まで完了しました。「終了」でタイトルに戻り、通常のゲームを始められます。",
        };

        private bool IsRouteBuilt => line.IsExist && line.Type == RailTypeEnum.Iron
            && line.gauge == RailGaugeEnum.Narrow && line.IsElectrified == false && line.LaneNum == 1;

        private bool IsAssigned => IsRouteBuilt && ReferenceEquals(line.useComposition, train) && line.runningPerDay == 1;

        internal bool ConfirmStep()
        {
            bool ready = Step switch
            {
                0 => IsRouteBuilt,
                1 => (long)train.HeldUnits + (ReferenceEquals(line.useComposition, train) ? line.useCompositionNum : 0) > initialUnits,
                2 => IsAssigned,
                3 => IsAssigned && (game.Year, game.Month, game.Week) != assignmentDate && line.passengersLastWeek > 0,
                _ => false,
            };
            if (!ready) return false;
            if (Step == 2) assignmentDate = (game.Year, game.Month, game.Week);
            Step++;
            return true;
        }
    }
}
