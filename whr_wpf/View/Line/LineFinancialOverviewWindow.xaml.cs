using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using whr_wpf.ViewModel;
using Rail = whr_wpf.Model.Line;

namespace whr_wpf.View.Line
{
    public partial class LineFinancialOverviewWindow : Window
    {
        private readonly IEnumerable<Rail> lines;
        private readonly Action<Rail> openLine;
        private readonly ObservableCollection<LineFinancialRow> rows = new();

        public LineFinancialOverviewWindow(IEnumerable<Rail> lines, Action<Rail> openLine)
        {
            InitializeComponent();
            this.lines = lines;
            this.openLine = openLine;
            Routes.ItemsSource = rows;
            RefreshRows();
        }

        private void OpenLine_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { DataContext: LineFinancialRow row })
            {
                openLine(row.Line);
                // 路線詳細で変更された値を取り直す。同じコレクションで並べ替えを保持する。
                RefreshRows();
            }
        }

        private void RefreshRows()
        {
            rows.Clear();
            foreach (var line in lines)
            {
                if (line.IsExist || line.IsSuspended) rows.Add(new LineFinancialRow(line));
            }
        }
    }
}
