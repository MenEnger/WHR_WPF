using System.Windows;

namespace whr_wpf.View.Line
{
    internal partial class KeitoSpeedConfirmationWindow : Window
    {
        internal KeitoSpeedConfirmationWindow(Window owner, string summary)
        {
            InitializeComponent();
            Owner = owner;
            Summary.Text = summary;
        }

        private void Approve_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}
