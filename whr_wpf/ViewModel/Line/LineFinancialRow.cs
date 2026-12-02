using whr_wpf.Model;
using whr_wpf.ViewModel.Component;

namespace whr_wpf.ViewModel
{
    internal sealed class LineFinancialRow
    {
        private readonly LineSelectionItem selection;

        public LineFinancialRow(Line line)
        {
            selection = new LineSelectionItem(line);
            Status = line.IsSuspended ? "休止中" : "営業中";

            // モデルの金額は10万円単位。一覧では符号を付けて万円単位で比較する。
            WeeklyBalance = ((decimal)line.incomeLastWeek - line.outlayLastWeek) * 10;
            TotalBalance = line.totalBalance * 10m;
            WeeklyBalancePerKilometer = line.Distance > 0 ? WeeklyBalance / line.Distance : null;
            TotalBalancePerKilometer = line.Distance > 0 ? TotalBalance / line.Distance : null;
            WeeklyIncomeToExpense = line.outlayLastWeek == 0 ? null : line.incomeLastWeek * 100m / line.outlayLastWeek;
            WeeklyPassengers = line.passengersLastWeek * 100L;
            Occupancy = line.Josharitsu;
        }

        public Line Line => selection.Line;
        public string Caption => selection.Caption;
        public string Status { get; }
        public decimal WeeklyBalance { get; }
        public decimal? WeeklyBalancePerKilometer { get; }
        public decimal? WeeklyIncomeToExpense { get; }
        public long WeeklyPassengers { get; }
        public int Occupancy { get; }
        public decimal TotalBalance { get; }
        public decimal? TotalBalancePerKilometer { get; }
    }
}
